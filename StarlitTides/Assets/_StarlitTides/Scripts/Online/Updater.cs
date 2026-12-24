// Updater: keeps an installed game up to date by itself (Mac, Windows and Android).
//
// tools/release.sh puts every new version on the GitHub releases page together with latest.json,
// a small signed note saying what the newest version is. A few seconds after launch, and once an
// hour after that, the game reads the note. If it names a newer version, the game downloads it in
// the background, checks it, and shows a small plate on the main menu:
//
// - Mac, Windows: the new version is put in place when the game is closed, so the next launch is
//   already the new one. The plate (or U) restarts straight into it.
// - Android: the plate opens Android's own install step. Without Wi-Fi it asks before downloading.
// - iPhone: apps can't replace themselves there. TestFlight or the App Store does it, so none of
//   this is compiled in.
//
// Nothing is installed unless latest.json carries a signature made with the private key on the
// developer's own computer (~/.starlit-tides/update_key.pem) and the download matches the SHA-256
// in it. Someone who got into the releases page still couldn't send players a changed game.
//
// Like RunReporter it makes its own object and outlives scene reloads. What each system does to
// install is in Updater.Install.cs. When something goes wrong the game carries on as it is:
//
// - No connection, or it drops or stalls: tried again after a minute, then after longer and longer.
//   What was already downloaded is kept, also when the game is closed, and the rest is added to it.
// - A bad download or no room to unpack it: after two of those the plate offers the download page
//   instead, so a slow or metered line isn't used up on it. The same after three failed installs.
// - The install was cut short (Windows, where files are copied one by one): the next launch notices
//   and does it again.

#if UNITY_STANDALONE_OSX || UNITY_STANDALONE_WIN || UNITY_ANDROID
using System;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace StarlitTides
{
    public partial class Updater : MonoBehaviour
    {
        const string LatestUrl = "https://github.com/Trexsin/starlit-tides/releases/latest/download/latest.json";
        const string PageUrl = "https://github.com/Trexsin/starlit-tides/releases/latest";
        const string DownloadStart = "https://github.com/Trexsin/starlit-tides/releases/download/";
        const string TriedKey = "ST_UpdateTried", TriesKey = "ST_UpdateTries";
        const float FirstCheck = 4f, CheckEvery = 3600f, RetryAfter = 60f;   // (the wait after trouble doubles up to CheckEvery)
        const float StallSeconds = 45f;      // a download that gets nothing for this long is dropped and picked up again
        const int MaxTries = 3;              // installs of one version that failed, before it is left to the player
        const int MaxBad = 2;                // damaged downloads or failed unpackings in one session, the same

        // The public half of the signing key (RSA, exponent 65537).
        const string PublicKey = "vR9vHYU6B8J4ZR5KzhZgME8YewWhc64Sq7vR3pZrJXK6hUoQscpE3yVq5l4K2GrGadGpdq6sfxH2niVfl5n9wGOIKz+jAvIbofFmHt7ERBdyVHS64SrGu52ASkNqtQ8WBkDQi3vgZZQj4imEsbEtjSpeH0b2h5K6jW146KDINvE22UHNQ5c66LfVEED1NYXMiHCTGR0jvGqJiCR5kPOLsAI1hR114VR+g/j/TJqXo0v0FyalFTJK5mb0tJoau238b9x7DYt2FFykWayzL9+o/i4T+hq4KhSukKsR4ICjRP/0ck6vWB3V8uCipxQgu+sEeICzUY+hUOdKFb2Cf4bHmsZLzqhKjXOyS+OiCnWEkMXs3Y4+B2F40RDwKKqXtUPZXskCiCDj+umppFVfD0ABJV8D3cu7aJQ6F7ubCR+SQDIGDfvYKg813sFgqZWPV3ylc/VaBg5UJdRB4sD5OHYIKH3TQbf6xGY9wI4Vb8Ht2/kfOLwzczOKcXV5l/BZjJCH";

        [Serializable] class Signed { public string data, sig; }
        [Serializable] class Package { public string url, sha256; public long size; }
        [Serializable] class Latest { public string version; public Package mac, windows, android; }

        enum Step { Idle, AskFirst, Downloading, Ready, Installing, ByHand }

        static Updater instance;

        Step step;
        string version, byHandNote;
        Package package;
        float downloaded;                    // 0..1
        bool allowMobileData, restart;
        bool trouble, wake;                  // the last look failed, look again now
        int bad;
        string interrupted;                  // the version whose install was cut short, or null
        bool mine;                           // this copy of the game looks after the update (LockFolder)

        static string Folder { get { return Path.Combine(Application.persistentDataPath, "update"); } }
        string PackageFile { get { return Path.Combine(Folder, version + PackageExtension); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null || Application.isEditor || Application.isBatchMode) return;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-starlitDiag") >= 0) return;
            var go = new GameObject("Updater");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<Updater>();
        }

        void Awake() { Application.quitting += HandleQuit; }

        void OnDestroy()
        {
            Application.quitting -= HandleQuit;
            UnlockFolder();
        }

        IEnumerator Start()
        {
            LastInstall();
            yield return new WaitForSecondsRealtime(FirstCheck);
            float retry = RetryAfter;
            while (true)
            {
                trouble = wake = false;
                yield return Safely(Look());
                float wait = trouble ? retry : CheckEvery;
                retry = trouble ? Mathf.Min(retry * 2f, CheckEvery) : RetryAfter;
                float until = Time.realtimeSinceStartup + wait;
                // Ready, or left to the player: nothing more to look for until the next launch.
                while (!wake && (step != Step.Idle && step != Step.AskFirst || Time.realtimeSinceStartup < until && !(step == Step.AskFirst && !OnMobileData))) yield return null;
            }
        }

        static bool OnMobileData { get { return Application.internetReachability == NetworkReachability.ReachableViaCarrierDataNetwork; } }

        // Runs a coroutine to its end. An exception in it only ends this look, not the updater.
        IEnumerator Safely(IEnumerator work)
        {
            while (true)
            {
                object current;
                try
                {
                    if (!work.MoveNext()) yield break;
                    current = work.Current;
                }
                catch (Exception e)
                {
                    Trouble(e.GetBaseException().Message);
                    yield break;
                }
                IEnumerator inner = current as IEnumerator;
                yield return inner != null && !(current is CustomYieldInstruction) ? Safely(inner) : current;
            }
        }

        void Trouble(string what)
        {
            Log(what);
            trouble = true;
            step = Step.Idle;
        }

        // A bad download or unpacking: once more from the start, then it is left to the player.
        void Bad(string what)
        {
            Trouble(what);
            if (++bad < MaxBad) return;
            byHandNote = DownloadNote;
            step = Step.ByHand;
        }

        static string DownloadNote { get { return Application.isMobilePlatform ? "Tap to download it" : "Click to download it"; } }

        // What the last install left behind (see Updater.Install.cs).
        void LastInstall()
        {
            try
            {
                string result = Path.Combine(Folder, "result.txt");
                if (!File.Exists(result)) return;
                string[] words = File.ReadAllText(result).Split(new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                File.Delete(result);
                if (words.Length < 2) return;
                Log("the last install of " + words[0] + ": " + words[1]);
                if (words[1] != "ok") CountFailure(words[0]);
            }
            catch (Exception e) { Log("couldn't read the last result: " + e.Message); }
        }

        static void CountFailure(string which)
        {
            int tries = PlayerPrefs.GetString(TriedKey) == which ? PlayerPrefs.GetInt(TriesKey) : 0;
            PlayerPrefs.SetString(TriedKey, which);
            PlayerPrefs.SetInt(TriesKey, tries + 1);
            PlayerPrefs.Save();
        }

        // One game at a time looks after the update folder, and never while an install is at work in it.
        bool Mine()
        {
            Directory.CreateDirectory(Folder);
            if (!mine) mine = LockFolder(Path.Combine(Application.persistentDataPath, "update.lock"));
            if (!mine) { Trouble("another copy of the game is looking after the update"); return false; }
            if (InstallerBusy()) { Trouble("the last update is still being put in place"); return false; }
            return true;
        }

        // ------------------------------------------------------------------ look, download, check

        IEnumerator Look()
        {
            if (!Mine()) yield break;
            interrupted = CutShort();

            Latest latest = null;
            using (UnityWebRequest www = UnityWebRequest.Get(CheckUrl()))
            {
                www.timeout = 20;
                yield return www.SendWebRequest();
                if (www.result == UnityWebRequest.Result.Success) latest = Read(www.downloadHandler.text);
                else Log("couldn't look for a new version: " + www.error);
            }
            if (latest == null) { trouble = true; step = Step.Idle; yield break; }

            Package found = PackageFor(latest);
            bool again = interrupted != null && interrupted == latest.version && latest.version == Application.version;
            if (!(IsNewer(latest.version) || again) || found == null || string.IsNullOrEmpty(found.url)) { step = Step.Idle; yield return Tidied(); yield break; }
            if (!AddressAllowed(found.url)) { Trouble("the download is at an unexpected address"); yield break; }
            version = latest.version;
            package = found;
            Log(again ? "the install of " + version + " was cut short: once more" : "version " + version + " is out (this is " + Application.version + ")");

            byHandNote = PlayerPrefs.GetString(TriedKey) == version && PlayerPrefs.GetInt(TriesKey) >= MaxTries ? DownloadNote : WhyByHand();
            if (byHandNote != null) { step = Step.ByHand; yield break; }

            string file = PackageFile, part = file + ".part";
            yield return Tidied(file, part, CutShortFile);

            // A download from an earlier session that is still good is used as it is.
            Task<bool> check = Task.Run(() => Matches(file, package.sha256));
            while (!check.IsCompleted) yield return null;
            if (!check.Result)
            {
                if (OnMobileData && !allowMobileData) { step = Step.AskFirst; yield break; }
                step = Step.Downloading;
                yield return Download(part);
                if (step != Step.Downloading) yield break;

                check = Task.Run(() => Matches(part, package.sha256));
                while (!check.IsCompleted) yield return null;
                if (!check.Result) { File.Delete(part); Bad("the download is damaged, or not ours: thrown away"); yield break; }
                if (File.Exists(file)) File.Delete(file);
                File.Move(part, file);
            }

            Task<string> unpack = PrepareTask();
            while (!unpack.IsCompleted) yield return null;
            string problem = unpack.IsFaulted ? unpack.Exception.GetBaseException().Message : unpack.Result;
            if (problem != null) { Bad("couldn't unpack it: " + problem); yield break; }   // (the download is kept)
            step = Step.Ready;
            Log("version " + version + " is ready to install");
        }

        // Fetches the package, or what is still missing of it.
        IEnumerator Download(string part)
        {
            long have = File.Exists(part) ? new FileInfo(part).Length : 0;
            if (have > package.size) { File.Delete(part); have = 0; }
            downloaded = have / (float)Math.Max(1L, package.size);
            if (have == package.size) yield break;
            if (have > 0) Log("carrying on from " + have / 1000000 + " of " + package.size / 1000000 + " MB");

            string error = null;
            long code;
            bool answered;                   // the server refused: what it sent isn't part of the package
            using (var www = new UnityWebRequest(package.url, UnityWebRequest.kHttpVerbGET))
            {
                if (have > 0) www.SetRequestHeader("Range", "bytes=" + have + "-");
                www.downloadHandler = new DownloadHandlerFile(part, have > 0);
                www.SendWebRequest();
                ulong last = 0;
                float still = 0f;
                while (!www.isDone && !(have > 0 && www.responseCode == 200))   // (200: not the rest, but all of it again)
                {
                    downloaded = Mathf.Min(0.99f, (have + (long)www.downloadedBytes) / (float)package.size);
                    // (counted in frames: a game that was paused or in the background hasn't stalled)
                    still = www.downloadedBytes != last ? 0f : still + Mathf.Min(Time.unscaledDeltaTime, 0.5f);
                    last = www.downloadedBytes;
                    if (still > StallSeconds) { error = "nothing came for a while"; break; }   // (leaving "using" ends it)
                    yield return null;
                }
                code = www.responseCode;
                answered = www.result == UnityWebRequest.Result.ProtocolError;
                if (error == null && www.result != UnityWebRequest.Result.Success) error = www.error;
            }
            downloaded = error == null && !answered ? 1f : 0f;

            if (answered) Shorten(part, have);
            else if (have > 0 && code == 200) { File.Delete(part); error = "the server started over"; }   // the whole package, added to a part of it
            if (error != null) Trouble("the download stopped: " + error);
        }

        static void Shorten(string file, long length)
        {
            if (!File.Exists(file)) return;
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Write)) if (stream.Length > length) stream.SetLength(length);
        }

        // The note, or null unless it was signed with our key.
        static Latest Read(string text)
        {
            try
            {
                Signed signed = JsonUtility.FromJson<Signed>(text);
                byte[] data = Convert.FromBase64String(signed.data);
                using (var rsa = new RSACryptoServiceProvider())
                using (var sha = new SHA256Managed())
                {
                    rsa.PersistKeyInCsp = false;
                    rsa.ImportParameters(new RSAParameters { Modulus = Convert.FromBase64String(PublicKey), Exponent = new byte[] { 1, 0, 1 } });
                    if (!rsa.VerifyHash(sha.ComputeHash(data), "2.16.840.1.101.3.4.2.1", Convert.FromBase64String(signed.sig)))   // (SHA-256's own number)
                    {
                        Log("latest.json isn't signed by us: ignored");
                        return null;
                    }
                }
                return JsonUtility.FromJson<Latest>(Encoding.UTF8.GetString(data));
            }
            catch (Exception e) { Log("couldn't read latest.json: " + e.Message); return null; }
        }

        static bool Matches(string file, string sha256)
        {
            try
            {
                if (!File.Exists(file)) return false;
                using (var sha = new SHA256Managed())
                using (FileStream stream = File.OpenRead(file))
                    return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").Equals(sha256, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception e) { Log("couldn't check " + Path.GetFileName(file) + ": " + e.Message); return false; }
        }

        static bool IsNewer(string other)
        {
            return Version.TryParse(other, out Version theirs) && Version.TryParse(Application.version, out Version ours) && theirs > ours;
        }

        // Empties the update folder, except for these files. (a few hundred MB can be in it: not on the game's thread)
        static IEnumerator Tidied(params string[] keep)
        {
            Task work = Task.Run(() => Tidy(keep));
            while (!work.IsCompleted) yield return null;
        }

        static void Tidy(string[] keep)
        {
            try
            {
                foreach (string path in Directory.GetFileSystemEntries(Folder))
                {
                    if (Array.Exists(keep, k => Path.GetFileName(k) == Path.GetFileName(path))) continue;
                    if (Directory.Exists(path)) Remove(path);
                    else File.Delete(path);
                }
            }
            catch (Exception e) { Log("couldn't tidy the update folder: " + e.Message); }
        }

        // A virus scan or the search index can hold a file for a moment: a few more tries before giving up.
        static void Remove(string folder)
        {
            for (int left = 5; Directory.Exists(folder); left--)
            {
                try { Directory.Delete(folder, true); }
                catch (DirectoryNotFoundException) { return; }
                catch (Exception) when (left > 0) { System.Threading.Thread.Sleep(400); }
            }
        }

        static void Log(string message) { Debug.Log("[Starlit Update] " + message); }

        // Test builds (-diagnostics) can read a note from this computer instead: -starlitUpdate file:///...
        static string CheckUrl()
        {
#if STARLIT_DIAG
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-starlitUpdate");
            if (i >= 0 && i + 1 < args.Length) return args[i + 1];
#endif
            return LatestUrl;
        }

        static bool AddressAllowed(string url)
        {
#if STARLIT_DIAG
            if (url.StartsWith("file://", StringComparison.Ordinal)) return true;
#endif
            return url.StartsWith(DownloadStart, StringComparison.Ordinal);
        }

        // ------------------------------------------------------------------ the plate on the menu

        Canvas canvas;
        RectTransform plate;
        TextMeshProUGUI title, line;
        Image edge, bar;
        UIManager ui;

        void Update()
        {
            if (step == Step.Idle) { if (canvas != null) canvas.enabled = false; return; }
            if (ui == null) ui = FindAnyObjectByType<UIManager>();
            bool show = ui != null && ui.Current == UIManager.Screen.Menu && (HarbourView.Instance == null || !HarbourView.Instance.IsOpen);
            if (canvas == null) { if (!show) return; Build(); }
            if (canvas.enabled != show) canvas.enabled = show;
            if (!show) return;

            if (step == Step.Installing) CheckInstall();
            bool phone = Application.isMobilePlatform;
            float done = step == Step.Downloading ? downloaded : 0f;
            switch (step)
            {
                case Step.AskFirst: Say("UPDATE " + version, "Tap to download (" + package.size / 1000000 + " MB)"); break;
                case Step.Downloading: Say("GETTING UPDATE " + version, done < 1f ? Mathf.FloorToInt(done * 100f) + "%" : "Checking it"); break;
                case Step.Ready: Say("UPDATE " + version + " READY", phone ? "Tap to install, then reopen the game" : "Restart now (U), or it installs when you quit"); break;
                case Step.Installing: Say("INSTALLING " + version, phone ? "Reopen the game when it closes" : "Restarting"); break;
                case Step.ByHand: Say("UPDATE " + version, byHandNote); break;
            }
            bool active = step != Step.Downloading && step != Step.Installing;
            edge.color = UiKit.Alpha(UiKit.Gold, active ? 0.55f + 0.2f * Mathf.Sin(Time.unscaledTime * 2.2f) : 0.25f);
            bar.rectTransform.sizeDelta = new Vector2(300f * done, 3f);

            Keyboard k = Keyboard.current;
            if (active && k != null && k.uKey.wasPressedThisFrame) Press();
        }

        void Say(string head, string text)
        {
            if (title.text != head) title.text = head;
            if (line.text != text) line.text = text;
        }

        void Press()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(AudioManager.Ui.Click);
            if (step == Step.AskFirst) { allowMobileData = wake = true; step = Step.Downloading; }   // (Start looks again, and may use mobile data now)
            else if (step == Step.ByHand) Application.OpenURL(PageUrl);
            else if (step == Step.Ready)
            {
                step = Step.Installing;
                restart = true;
                InstallNow();
            }
        }

        void Build()
        {
            GameObject go = new GameObject("Update Canvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 48;   // under the harbour (50)
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            TouchControls.Fit(scaler);

            // Right under the harbour button, the same width.
            Vector2 middle = new Vector2(0.5f, 0.5f);
            plate = UiKit.Rect("Update", go.transform, new Vector2(1f, 1f), new Vector2(-40, -168), new Vector2(340, 76));
            Image back = UiKit.Image("Back", plate, UiKit.Rounded, new Color(0.02f, 0.03f, 0.08f, 0.8f), middle, Vector2.zero, new Vector2(340, 76), true);
            back.raycastTarget = true;
            edge = UiKit.Image("Edge", plate, UiKit.OutlineThin, UiKit.Alpha(UiKit.Gold, 0.5f), middle, Vector2.zero, new Vector2(340, 76), true);
            title = UiKit.Text("Title", plate, "", true, 20, UiKit.Gold, TextAlignmentOptions.Center, middle, new Vector2(0, 13), new Vector2(316, 28));
            line = UiKit.Text("Line", plate, "", false, 15, UiKit.Ink, TextAlignmentOptions.Center, middle, new Vector2(0, -15), new Vector2(316, 22));
            bar = UiKit.Image("Bar", plate, UiKit.Pill, UiKit.Gold, middle, new Vector2(0, -33), new Vector2(0, 3));
            Button button = plate.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => { if (step != Step.Downloading && step != Step.Installing) Press(); });
        }
    }
}
#endif
