// Updater, part two: putting a downloaded version in place, which every system does its own way.
//
// A running game can't replace its own files, so on Mac and Windows it leaves a small script behind
// when it closes. The script waits until the game is really gone, swaps the files and, if the player
// asked for a restart, opens the game again. It writes update/log.txt next to the save.
//
// - Mac: the whole app is swapped in one move. If that fails the old one is put back.
// - Windows: the new files are copied over the old ones. Nothing else in the folder is touched.
// - Android: the system installs the .apk (Plugins/Android/StarlitUpdate.java).

#if UNITY_STANDALONE_OSX || UNITY_STANDALONE_WIN || UNITY_ANDROID
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;

namespace StarlitTides
{
    public partial class Updater
    {
        static string Unpacked { get { return Path.Combine(Folder, "new"); } }

        // Closing the game with a version waiting: this is the moment to put it in place.
        void HandleQuit()
        {
#if !UNITY_ANDROID
            if (step != Step.Ready && !(step == Step.Installing && restart)) return;
            CountTry();
            LeaveScript(restart);
#endif
        }

        void CountTry()
        {
            int tries = PlayerPrefs.GetString(TriedKey) == version ? PlayerPrefs.GetInt(TriesKey) : 0;
            PlayerPrefs.SetString(TriedKey, version);
            PlayerPrefs.SetInt(TriesKey, tries + 1);
            PlayerPrefs.Save();
        }

#if UNITY_STANDALONE_OSX
        // ------------------------------------------------------------------ Mac

        const string PackageExtension = ".zip";
        const string NewApp = "StarlitTides.app";

        [DllImport("libc")] static extern int system(string command);
        [DllImport("libc")] static extern int access(string path, int mode);
        [DllImport("libc")] static extern int getpid();

        static Package PackageFor(Latest latest) { return latest.mac; }

        static string AppPath { get { return Path.GetDirectoryName(Application.dataPath); } }   // (dataPath is Contents)

        static string WhyByHand()
        {
            // A downloaded app that was never moved runs from a hidden read-only copy, and can't tell where it really is.
            if (AppPath.Contains("/AppTranslocation/")) return "Move the game to Applications first";
            const int canWrite = 2;
            return access(AppPath, canWrite) != 0 || access(Path.GetDirectoryName(AppPath), canWrite) != 0 ? "Click to download it" : null;
        }

        Task<string> PrepareTask()
        {
            string zip = PackageFile, to = Unpacked;
            return Task.Run(() =>
            {
                if (Directory.Exists(to)) Directory.Delete(to, true);
                int code = system("/usr/bin/ditto -x -k " + Quote(zip) + " " + Quote(to));
                if (code != 0) return "ditto returned " + code;
                return Directory.Exists(Path.Combine(to, NewApp, "Contents")) ? null : "there is no " + NewApp + " in it";
            });
        }

        void InstallNow() { Application.Quit(); }   // (HandleQuit does the rest)

        void CheckInstall() { }

        static string Quote(string s) { return "'" + s.Replace("'", "'\\''") + "'"; }

        static void LeaveScript(bool open)
        {
            string script = Path.Combine(Folder, "install.sh");
            File.WriteAllText(script, string.Join("\n",
                "#!/bin/sh",
                "game=$1 app=$2 new=$3 old=$4 open=$5",
                "n=0",
                "while kill -0 \"$game\" 2>/dev/null; do n=$((n+1)); [ $n -gt 300 ] && echo 'the game never closed' && exit 1; sleep 0.2; done",
                "rm -rf \"$old\"",
                "if mv \"$app\" \"$old\"; then",
                "  if mv \"$new\" \"$app\"; then rm -rf \"$old\"; echo installed",
                "  else rm -rf \"$app\"; mv \"$old\" \"$app\"; echo 'put the old version back'; fi",
                "fi",
                "[ \"$open\" = 1 ] && /usr/bin/open \"$app\"",
                ""));
            system("/usr/bin/nohup /bin/sh " + Quote(script) + " " + getpid() + " " + Quote(AppPath) + " " + Quote(Path.Combine(Unpacked, NewApp)) + " " +
                   Quote(Path.Combine(Folder, "previous.app")) + " " + (open ? "1" : "0") + " >" + Quote(Path.Combine(Folder, "log.txt")) + " 2>&1 </dev/null &");
        }

#elif UNITY_STANDALONE_WIN
        // ------------------------------------------------------------------ Windows

        const string PackageExtension = ".zip";
        const string Exe = "StarlitTides.exe";

        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern System.IntPtr ShellExecuteW(System.IntPtr window, string verb, string file, string parameters, string folder, int show);

        string unpackedGame;                 // the folder in the .zip that holds the .exe

        static Package PackageFor(Latest latest) { return latest.windows; }

        static string GameFolder { get { return Path.GetDirectoryName(Path.GetFullPath(Application.dataPath)); } }

        static string WhyByHand()
        {
            const string byHand = "Click to download it";
            if (!File.Exists(Path.Combine(GameFolder, Exe))) return byHand;   // (renamed: the new files would land beside it)
            try
            {
                string probe = Path.Combine(GameFolder, "update-test.tmp");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return null;
            }
            catch (System.Exception) { return byHand; }   // (a protected folder such as Program Files)
        }

        Task<string> PrepareTask()
        {
            string zip = PackageFile, to = Unpacked;
            return Task.Run(() =>
            {
                if (Directory.Exists(to)) Directory.Delete(to, true);
                System.IO.Compression.ZipFile.ExtractToDirectory(zip, to);
                string[] found = Directory.GetFiles(to, Exe, SearchOption.AllDirectories);
                if (found.Length != 1) return "there is no " + Exe + " in it";
                unpackedGame = Path.GetDirectoryName(found[0]);
                return null;
            });
        }

        void InstallNow() { Application.Quit(); }   // (HandleQuit does the rest)

        void CheckInstall() { }

        // The folders are handed over as arguments, never written into the script: cmd would misread
        // a % or a letter like é in them. (1: the game's folder, 2: the new files, 3: the running game's
        // process, 4: whether to open the game again)
        void LeaveScript(bool open)
        {
            string script = Path.Combine(Path.GetFullPath(Folder), "install.cmd");
            File.WriteAllText(script, string.Join("\r\n",
                "@echo off",
                "set PATH=%SystemRoot%\\System32;%PATH%",
                "set N=0",
                ":wait",
                "tasklist /FI \"PID eq %3\" /NH 2>nul | find.exe \" %3 \" >nul",
                "if errorlevel 1 goto closed",
                "set /a N+=1 >nul",
                "if %N% geq 60 exit /b 1",
                "ping -n 2 127.0.0.1 >nul",
                "goto wait",
                ":closed",
                "pushd \"%~2\" || goto failed",
                "set N=0",
                ":copy",
                "xcopy . \"%~1\" /E /Y /I /H /R /Q >\"%~dp0log.txt\" 2>&1",
                "if not errorlevel 1 goto copied",
                "rem something holds a file (a virus scan, or the game opened again already): keep trying for an hour,",
                "rem so the folder never stays half old, half new",
                "set /a N+=1 >nul",
                "if %N% geq 720 goto failed",
                "ping -n 6 127.0.0.1 >nul",
                "goto copy",
                ":failed",
                "echo not installed>>\"%~dp0log.txt\"",
                "goto open",
                ":copied",
                "echo installed>>\"%~dp0log.txt\"",
                ":open",
                "if \"%4\"==\"1\" start \"\" \"%~1\\" + Exe + "\"",
                ""));
            // cmd strips the outer pair of quotes, so paths with spaces keep their own. 0 = no window.
            string parameters = "/d /c \"\"" + script + "\" \"" + GameFolder + "\" \"" + Path.GetFullPath(unpackedGame) + "\" " + GetCurrentProcessId() + " " + (open ? "1" : "0") + "\"";
            ShellExecuteW(System.IntPtr.Zero, "open", "cmd.exe", parameters, Path.GetDirectoryName(script), 0);
        }

#elif UNITY_ANDROID
        // ------------------------------------------------------------------ Android

        const string PackageExtension = ".apk";
        const string JavaClass = "com.starlittidesteam.update.StarlitUpdate";

        static Package PackageFor(Latest latest) { return latest.android; }

        static string WhyByHand() { return null; }

        Task<string> PrepareTask() { return Task.FromResult<string>(null); }

        void InstallNow()
        {
            CountTry();
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var installer = new AndroidJavaClass(JavaClass))
                installer.CallStatic("install", activity, PackageFile);
        }

        // Android closes the game when the install goes through, so any answer means it didn't.
        void CheckInstall()
        {
            using (var installer = new AndroidJavaClass(JavaClass))
            {
                string answer = installer.CallStatic<string>("answer");
                if (string.IsNullOrEmpty(answer)) return;
                Log("not installed: " + answer);
                restart = false;
                if (answer == "cancelled" && PlayerPrefs.GetInt(TriesKey) < MaxTries) step = Step.Ready;
                else { byHandNote = "Tap to download it"; step = Step.ByHand; }
            }
        }
#endif
    }
}
#endif
