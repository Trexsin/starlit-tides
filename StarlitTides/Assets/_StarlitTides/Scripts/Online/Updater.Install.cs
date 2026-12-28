// Updater, part two: putting a downloaded version in place, which every system does its own way.
//
// A running game can't replace its own files, so on Mac and Windows it leaves a small script behind
// when it closes. The script waits until the game is really gone, swaps the files and, if the player
// asked for a restart, opens the game again. If the game was opened again before that, the script
// does nothing: that game has the update ready again in a moment. Files in the update folder:
//
//   busy         held (Windows) or signed with its process (Mac) by a script at work: hands off
//   copying      Windows: the version whose files are being copied. Left behind = cut short
//   result.txt   "0.3.1 ok" or "0.3.1 failed", read and removed at the next launch
//   log.txt      what the script had to say
//
// - Mac: the new app is put next to the old one first, then they change places by name, so there is
//   never half an app. If that fails the old one is put back.
// - Windows: the new files are copied over the old ones. Nothing else in the folder is touched.
// - Android: the system installs the .apk (Plugins/Android/StarlitUpdate.java).

#if UNITY_STANDALONE_OSX || UNITY_STANDALONE_WIN || UNITY_ANDROID
using System;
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
            try { LeaveScript(restart); }
            catch (Exception e) { Log("couldn't start the install: " + e.Message); }
#endif
        }

        static string CutShortFile { get { return Path.Combine(Folder, "copying"); } }

        static string CutShort() { return File.Exists(CutShortFile) ? File.ReadAllText(CutShortFile).Trim() : null; }

#if UNITY_STANDALONE_OSX
        // ------------------------------------------------------------------ Mac

        const string PackageExtension = ".zip";
        const string NewApp = "StarlitTides.app";

        [DllImport("libc")] static extern int system(string command);
        [DllImport("libc")] static extern int access(string path, int mode);
        [DllImport("libc")] static extern int getpid();
        [DllImport("libc")] static extern int kill(int process, int signal);
        [DllImport("libc")] static extern int open(string path, int flags);
        [DllImport("libc")] static extern int flock(int file, int operation);
        [DllImport("libc")] static extern int close(int file);

        int held = -1;

        // .NET's own file sharing means nothing to another process here, so this asks the system.
        // The lock goes when the game ends, however it ends.
        bool LockFolder(string file)
        {
            const int readWrite = 2, notForChildren = 0x1000000, only = 2, dontWait = 4;
            if (!File.Exists(file)) File.WriteAllText(file, "");
            held = open(file, readWrite | notForChildren);
            if (held < 0) return false;
            if (flock(held, only | dontWait) == 0) return true;
            UnlockFolder();
            return false;
        }

        void UnlockFolder()
        {
            if (held >= 0) close(held);
            held = -1;
        }

        static Package PackageFor(Latest latest) { return latest.mac; }

        static string AppPath { get { return Path.GetDirectoryName(Application.dataPath); } }   // (dataPath is Contents)

        static string WhyByHand()
        {
            // A downloaded app that was never moved runs from a hidden read-only copy, and can't tell where it really is.
            if (AppPath.Contains("/AppTranslocation/")) return "Move the game to Applications first";
            const int canWrite = 2;
            return access(AppPath, canWrite) != 0 || access(Path.GetDirectoryName(AppPath), canWrite) != 0 ? DownloadNote : null;
        }

        Task<string> PrepareTask()
        {
            string zip = PackageFile, to = Unpacked;
            return Task.Run(() =>
            {
                Remove(to);
                int code = system("/usr/bin/ditto -x -k " + Quote(zip) + " " + Quote(to));
                if (code != 0) return "ditto returned " + code;
                return Directory.Exists(Path.Combine(to, NewApp, "Contents")) ? null : "there is no " + NewApp + " in it";
            });
        }

        void InstallNow() { Application.Quit(); }   // (HandleQuit does the rest)

        void CheckInstall() { }

        static string Quote(string s) { return "'" + s.Replace("'", "'\\''") + "'"; }

        static bool InstallerBusy()
        {
            string busy = Path.Combine(Folder, "busy");
            // (an hour: after a restart of the Mac the number could belong to anything)
            return File.Exists(busy) && DateTime.UtcNow - File.GetLastWriteTimeUtc(busy) < TimeSpan.FromHours(1)
                   && int.TryParse(File.ReadAllText(busy).Trim(), out int process) && kill(process, 0) == 0;
        }

        void LeaveScript(bool open)
        {
            string script = Path.Combine(Folder, "install.sh");
            File.WriteAllText(script, string.Join("\n",
                "#!/bin/sh",
                "game=$1 app=$2 new=$3 version=$4 open=$5",
                "here=$(dirname \"$0\")",
                "echo $$ >\"$here/busy\"",
                "finish() { [ -n \"$1\" ] && echo \"$version $1\" >\"$here/result.txt\"; echo \"${1:-left for later}\"; rm -f \"$here/busy\"; }",
                "n=0",
                "while kill -0 \"$game\" 2>/dev/null; do n=$((n+1)); [ $n -gt 300 ] && finish && exit; sleep 0.2; done",
                // (only what runs from the file, "txt": macOS's privacy service keeps it open after the game has closed)
                "running() { [ -n \"$(/usr/sbin/lsof -a -d txt -t -- \"$1\"/Contents/MacOS/* 2>/dev/null)\" ]; }",
                "running \"$app\" && finish && exit",   // (opened again: that game does it)
                "place=$(dirname \"$app\") name=$(basename \"$app\")",
                "next=\"$place/.$name.update\" old=\"$place/.$name.previous\"",
                "swap() {",
                "  [ -d \"$app/Contents\" ] && [ -d \"$new/Contents\" ] || return 1",
                "  rm -rf \"$next\" \"$old\"",
                "  mv \"$new\" \"$next\" || { rm -rf \"$next\"; return 1; }",
                "  mv \"$app\" \"$old\" || { rm -rf \"$next\"; return 1; }",
                "  mv \"$next\" \"$app\" || { mv \"$old\" \"$app\"; rm -rf \"$next\"; return 1; }",
                "  # opened in that very moment: give that game its own files back",
                "  if running \"$old\"; then mv \"$app\" \"$next\"; mv \"$old\" \"$app\"; rm -rf \"$next\"; return 2; fi",
                "  rm -rf \"$old\"",
                "}",
                "swap",
                "case $? in 0) finish ok;; 2) finish; exit;; *) finish failed;; esac",
                "[ \"$open\" = 1 ] && /usr/bin/open \"$app\"",
                ""));
            system("/usr/bin/nohup /bin/sh " + Quote(script) + " " + getpid() + " " + Quote(AppPath) + " " + Quote(Path.Combine(Unpacked, NewApp)) + " " +
                   version + " " + (open ? "1" : "0") + " >" + Quote(Path.Combine(Folder, "log.txt")) + " 2>&1 </dev/null &");
        }

#elif UNITY_STANDALONE_WIN
        // ------------------------------------------------------------------ Windows

        const string PackageExtension = ".zip";
        const string Exe = "StarlitTides.exe";

        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr ShellExecuteW(IntPtr window, string verb, string file, string parameters, string folder, int show);

        const int LongestFolder = 150;       // xcopy stops at 254 letters, and the game's own files take up to 100

        string unpackedGame;                 // the folder in the .zip that holds the .exe

        static Package PackageFor(Latest latest) { return latest.windows; }

        static string GameFolder { get { return Path.GetDirectoryName(Path.GetFullPath(Application.dataPath)); } }

        static string WhyByHand()
        {
            string byHand = DownloadNote;
            if (!File.Exists(Path.Combine(GameFolder, Exe))) return byHand;   // (renamed: the new files would land beside it)
            if (GameFolder.EndsWith("\\") || GameFolder.Length > LongestFolder) return byHand;   // (right on a drive, or too deep for xcopy)
            try
            {
                string probe = Path.Combine(GameFolder, "update-test.tmp");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return null;
            }
            catch (Exception) { return byHand; }   // (a protected folder such as Program Files)
        }

        Task<string> PrepareTask()
        {
            string zip = PackageFile, to = Unpacked;
            return Task.Run(() =>
            {
                Remove(to);
                System.IO.Compression.ZipFile.ExtractToDirectory(zip, to);
                string[] found = Directory.GetFiles(to, Exe, SearchOption.AllDirectories);
                if (found.Length != 1) return "there is no " + Exe + " in it";
                unpackedGame = Path.GetDirectoryName(found[0]);
                return null;
            });
        }

        void InstallNow() { Application.Quit(); }   // (HandleQuit does the rest)

        void CheckInstall() { }

        FileStream held;                     // (Windows lets nobody else open it, and lets go when the game ends)

        bool LockFolder(string file)
        {
            try { held = new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); return true; }
            catch (IOException) { return false; }
        }

        void UnlockFolder() { if (held != null) held.Dispose(); }

        // The script keeps "busy" open for as long as it works, so nobody else can open it.
        static bool InstallerBusy()
        {
            string busy = Path.Combine(Folder, "busy");
            try
            {
                if (File.Exists(busy)) using (new FileStream(busy, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                return false;
            }
            catch (IOException) { return true; }
        }

        // The folders are handed over as arguments, never written into the script: cmd would misread
        // a % or a letter like é in them. (1: the game's folder, 2: the new files, 3: the running game's
        // process, 4: whether to open the game again, 5: the version)
        void LeaveScript(bool open)
        {
            string script = Path.Combine(Path.GetFullPath(Folder), "install.cmd");
            File.WriteAllText(script, string.Join("\r\n",
                "@echo off",
                "set \"PATH=%SystemRoot%\\System32;%PATH%\"",
                "set \"HERE=%~dp0\"",
                "set \"GAME=%~1\"",
                "set \"NEW=%~2\"",
                "set \"ID=%3\"",
                "set \"OPEN=%4\"",
                "set \"VERSION=%5\"",
                "call :work 9>\"%HERE%busy\"",
                "rem (outside :work, or the opened game would hold \"busy\" too; and in its own folder, not in the update's)",
                "if \"%OPEN%\"==\"1\" start \"\" /D \"%GAME%\" \"%GAME%\\" + Exe + "\"",
                "exit /b",
                "",
                ":work",
                "set N=0",
                ":wait",
                "tasklist /FI \"PID eq %ID%\" /NH 2>nul | find.exe \" %ID% \" >nul",
                "if errorlevel 1 goto closed",
                "set /a N+=1 >nul",
                "if %N% geq 60 goto later",
                "ping -n 2 127.0.0.1 >nul",
                "goto wait",
                ":closed",
                "call :running",
                "if \"%RUNNING%\"==\"1\" goto later",
                "pushd \"%NEW%\" || goto failed",
                ">\"%HERE%copying\" echo %VERSION%",
                "set N=0",
                ":copy",
                "xcopy . \"%GAME%\" /E /Y /I /H /R /Q >\"%HERE%log.txt\" 2>&1",
                "if not errorlevel 1 goto copied",
                "rem Something holds a file. The game, opened again meanwhile: wait for it to close, so the folder doesn't",
                "rem stay half old, half new. Anything else (a virus scan): two minutes.",
                "ping -n 6 127.0.0.1 >nul",
                "call :running",
                "if \"%RUNNING%\"==\"1\" goto copy",
                "set /a N+=1 >nul",
                "if %N% lss 24 goto copy",
                "popd",
                ":failed",
                ">\"%HERE%result.txt\" echo %VERSION% failed",
                "exit /b",
                ":copied",
                "popd",
                "del \"%HERE%copying\"",
                ">\"%HERE%result.txt\" echo %VERSION% ok",
                "exit /b",
                ":later",
                "set OPEN=0",
                "exit /b",
                "",
                ":running",
                "set RUNNING=0",
                "tasklist /FI \"IMAGENAME eq " + Exe + "\" /NH 2>nul | find.exe \"" + Exe + "\" >nul",
                "if not errorlevel 1 set RUNNING=1",
                "exit /b",
                ""));
            // cmd strips the outer pair of quotes, so paths with spaces keep their own. 0 = no window.
            string parameters = "/d /c \"\"" + script + "\" \"" + GameFolder + "\" \"" + Path.GetFullPath(unpackedGame) + "\" " + GetCurrentProcessId() + " " + (open ? "1" : "0") + " " + version + "\"";
            long answer = ShellExecuteW(IntPtr.Zero, "open", "cmd.exe", parameters, Path.GetDirectoryName(script), 0).ToInt64();
            if (answer <= 32) Log("Windows wouldn't start the install (" + answer + ")");
        }

#elif UNITY_ANDROID
        // ------------------------------------------------------------------ Android

        const string PackageExtension = ".apk";
        const string JavaClass = "com.starlittidesteam.update.StarlitUpdate";

        static Package PackageFor(Latest latest) { return latest.android; }

        const float AnswerSeconds = 30f;

        float asked;                         // seconds the game has been running again since it asked Android

        static string WhyByHand() { return null; }

        static bool InstallerBusy() { return false; }

        bool LockFolder(string file) { return true; }   // (Android never runs an app twice)

        void UnlockFolder() { }

        Task<string> PrepareTask() { return Task.FromResult<string>(null); }

        void InstallNow()
        {
            asked = 0f;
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
                if (string.IsNullOrEmpty(answer))
                {
                    // Android's box can go away without an answer (the Home button). The game stands still while
                    // it is up, so this counts only once the player is back.
                    asked += Mathf.Min(Time.unscaledDeltaTime, 0.5f);
                    if (asked < AnswerSeconds) return;
                    answer = "cancelled";
                }
                Log("not installed: " + answer);
                restart = false;
                if (answer == "cancelled") { step = Step.Ready; return; }   // the player's choice, not a failure
                CountFailure(version);
                byHandNote = DownloadNote;
                step = Step.ByHand;
            }
        }
#endif
    }
}
#endif
