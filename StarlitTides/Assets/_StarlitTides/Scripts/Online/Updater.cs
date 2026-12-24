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
// Like RunReporter it makes its own object and outlives scene reloads. If anything fails, the game
// carries on as it is and tries again later. What each system does to install is in Updater.Install.cs.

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
        const float FirstCheck = 4f, CheckEvery = 3600f;
        const int MaxTries = 2;              // installs of one version that didn't take, before it is left to the player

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
        UnityWebRequest download;
        bool allowMobileData, restart;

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

        void OnDestroy() { Application.quitting -= HandleQuit; }

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(FirstCheck);
            while (true)
            {
                if (step == Step.Idle) yield return Look();
                yield return new WaitForSecondsRealtime(CheckEvery);
            }
        }

        // ------------------------------------------------------------------ look, download, check

        IEnumerator Look()
        {
            Latest latest = null;
            using (UnityWebRequest www = UnityWebRequest.Get(CheckUrl()))
            {
                www.timeout = 20;
                yield return www.SendWebRequest();
                if (www.result == UnityWebRequest.Result.Success) latest = Read(www.downloadHandler.text);
                else Log("couldn't look for a new version: " + www.error);
            }
            if (latest == null) yield break;

            Package found = PackageFor(latest);
            if (!IsNewer(latest.version) || found == null || string.IsNullOrEmpty(found.url)) { Clear(); yield break; }
            if (!AddressAllowed(found.url)) { Log("the download is at an unexpected address"); yield break; }
            version = latest.version;
            package = found;
            Log("version " + version + " is out (this is " + Application.version + ")");

            if (PlayerPrefs.GetString(TriedKey) == version && PlayerPrefs.GetInt(TriesKey) >= MaxTries) byHandNote = "Click to download it";
            else byHandNote = WhyByHand();
            if (byHandNote != null) { step = Step.ByHand; yield break; }

            yield return Fetch();
        }

        IEnumerator Fetch()
        {
            string file = PackageFile;
            // A download from an earlier session that is still good is used as it is.
            Task<bool> check = Task.Run(() => Matches(file, package.sha256));
            while (!check.IsCompleted) yield return null;
            if (!check.Result)
            {
                if (Application.internetReachability == NetworkReachability.ReachableViaCarrierDataNetwork && !allowMobileData) { step = Step.AskFirst; yield break; }
                Clear();
                step = Step.Downloading;
                string part = file + ".part";
                using (download = new UnityWebRequest(package.url, UnityWebRequest.kHttpVerbGET))
                {
                    download.downloadHandler = new DownloadHandlerFile(part) { removeFileOnAbort = true };
                    yield return download.SendWebRequest();
                    bool ok = download.result == UnityWebRequest.Result.Success;
                    if (!ok) { Log("the download stopped: " + download.error); step = Step.Idle; }
                }
                download = null;
                if (step == Step.Idle) yield break;

                check = Task.Run(() => Matches(part, package.sha256));
                while (!check.IsCompleted) yield return null;
                if (!check.Result) { Log("the download is damaged, or not ours: thrown away"); Clear(); step = Step.Idle; yield break; }
                File.Move(part, file);
            }

            Task<string> unpack = PrepareTask();
            while (!unpack.IsCompleted) yield return null;
            string problem = unpack.IsFaulted ? unpack.Exception.GetBaseException().Message : unpack.Result;
            if (problem != null) { Log("couldn't unpack it: " + problem); Clear(); step = Step.Idle; yield break; }
            step = Step.Ready;
            Log("version " + version + " is ready to install");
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
            catch (IOException) { return false; }
        }

        static bool IsNewer(string other)
        {
            return Version.TryParse(other, out Version theirs) && Version.TryParse(Application.version, out Version ours) && theirs > ours;
        }

        // Leftovers of an update that is done, or of a download that went wrong.
        static void Clear()
        {
            try
            {
                if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
                Directory.CreateDirectory(Folder);
            }
            catch (Exception e) { Log("couldn't clear the update folder: " + e.Message); }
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
            float done = download != null ? download.downloadProgress : 0f;
            switch (step)
            {
                case Step.AskFirst: Say("UPDATE " + version, "Tap to download (" + package.size / 1000000 + " MB)"); break;
                case Step.Downloading: Say("GETTING UPDATE " + version, Mathf.RoundToInt(Mathf.Clamp01(done) * 100f) + "%"); break;
                case Step.Ready: Say("UPDATE " + version + " READY", phone ? "Tap to install, then reopen the game" : "Restart now (U), or it installs when you quit"); break;
                case Step.Installing: Say("INSTALLING " + version, phone ? "Reopen the game when it closes" : "Restarting"); break;
                case Step.ByHand: Say("UPDATE " + version, byHandNote); break;
            }
            bool active = step != Step.Downloading && step != Step.Installing;
            edge.color = UiKit.Alpha(UiKit.Gold, active ? 0.55f + 0.2f * Mathf.Sin(Time.unscaledTime * 2.2f) : 0.25f);
            bar.rectTransform.sizeDelta = new Vector2(300f * Mathf.Clamp01(done), 3f);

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
            if (step == Step.AskFirst) { allowMobileData = true; step = Step.Downloading; StartCoroutine(Fetch()); }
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
