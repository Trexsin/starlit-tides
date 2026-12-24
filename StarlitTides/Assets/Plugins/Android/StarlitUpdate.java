// StarlitUpdate: installs a downloaded .apk over the running game (called by Updater.Install.cs).
//
// The first time, Android asks the player to allow installs from the game. After that, Android 12 and
// newer let an app replace itself without asking again; older ones show their usual "Update?" box.
// Android refuses any .apk signed with another key, and closes the game once the new one is in.

package com.starlittidesteam.update;

import android.app.Activity;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.content.pm.PackageInstaller;
import android.os.Build;
import java.io.File;
import java.io.FileInputStream;
import java.io.InputStream;
import java.io.OutputStream;

public final class StarlitUpdate {
    private static final String ACTION = "com.starlittidesteam.update.STATUS";
    private static volatile String answer = "";
    private static volatile int current = -1;   // the session that counts: a dropped one still reports in, late
    private static BroadcastReceiver receiver;

    /** Empty while the install is under way, otherwise why it didn't happen. */
    public static String answer() { return answer; }

    public static void install(final Activity activity, final String path) {
        answer = "";
        current = -1;
        listen(activity.getApplicationContext());
        // (copying the file takes a second or two: not on the game's thread)
        new Thread(() -> {
            try { send(activity, new File(path)); }
            catch (Exception e) { answer = e.toString(); }
        }, "Starlit Update").start();
    }

    private static void send(Activity activity, File apk) throws Exception {
        PackageInstaller installer = activity.getPackageManager().getPackageInstaller();
        // Earlier tries nobody answered still hold a copy of the whole game each.
        for (PackageInstaller.SessionInfo earlier : installer.getMySessions()) {
            try { installer.abandonSession(earlier.getSessionId()); } catch (Exception ignored) { }
        }
        PackageInstaller.SessionParams params = new PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL);
        params.setAppPackageName(activity.getPackageName());
        params.setSize(apk.length());
        if (Build.VERSION.SDK_INT >= 31) params.setRequireUserAction(PackageInstaller.SessionParams.USER_ACTION_NOT_REQUIRED);
        int id = installer.createSession(params);
        current = id;
        try (PackageInstaller.Session session = installer.openSession(id)) {
            try (InputStream in = new FileInputStream(apk); OutputStream out = session.openWrite("game", 0, apk.length())) {
                byte[] buffer = new byte[1 << 16];
                for (int n; (n = in.read(buffer)) > 0; ) out.write(buffer, 0, n);
                session.fsync(out);
            }
            // The system fills in the result, so this one has to be changeable.
            int flags = PendingIntent.FLAG_UPDATE_CURRENT | (Build.VERSION.SDK_INT >= 31 ? PendingIntent.FLAG_MUTABLE : 0);
            Intent status = new Intent(ACTION).setPackage(activity.getPackageName());
            session.commit(PendingIntent.getBroadcast(activity, id, status, flags).getIntentSender());
        } catch (Exception e) {
            try { installer.abandonSession(id); } catch (Exception ignored) { }
            throw e;
        }
    }

    @SuppressWarnings("deprecation")
    private static synchronized void listen(final Context app) {
        if (receiver != null) return;
        receiver = new BroadcastReceiver() {
            @Override public void onReceive(Context context, Intent intent) {
                if (intent.getIntExtra(PackageInstaller.EXTRA_SESSION_ID, -1) != current) return;
                int status = intent.getIntExtra(PackageInstaller.EXTRA_STATUS, PackageInstaller.STATUS_FAILURE);
                if (status == PackageInstaller.STATUS_PENDING_USER_ACTION) {
                    Intent ask = intent.getParcelableExtra(Intent.EXTRA_INTENT);
                    try { app.startActivity(ask.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)); }
                    catch (Exception e) { answer = e.toString(); }
                }
                else if (status == PackageInstaller.STATUS_FAILURE_ABORTED) answer = "cancelled";
                else if (status != PackageInstaller.STATUS_SUCCESS)
                    answer = "status " + status + " " + intent.getStringExtra(PackageInstaller.EXTRA_STATUS_MESSAGE);
            }
        };
        IntentFilter filter = new IntentFilter(ACTION);
        // Only this app and the system may send it.
        if (Build.VERSION.SDK_INT >= 33) app.registerReceiver(receiver, filter, Context.RECEIVER_NOT_EXPORTED);
        else app.registerReceiver(receiver, filter);
    }
}
