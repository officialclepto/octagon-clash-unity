package com.tbc.octagon;

import android.app.Activity;
import android.content.ClipData;
import android.content.Intent;
import android.net.Uri;

import com.unity3d.player.UnityPlayer;

import java.io.File;
import java.util.ArrayList;

/**
 * Octagon Clash (Build 014): the share sheet for the clip and the poster of a finish (save, Messages, Instagram, TikTok...). Called from
 * Runtime/Presentation/KoClip.cs; answers the game through UnitySendMessage: OnClipShared("opened") once the sheet is up (Android does
 * not say whether the player sent it), or OnClipFailed(why).
 */
public final class OctagonShare {
    private OctagonShare() {
    }

    /** paths: the files, one to a line. */
    public static void share(final String paths, final String title, final String answerTo) {
        final Activity activity = UnityPlayer.currentActivity;
        if (activity == null) {
            answer(answerTo, "OnClipFailed", "No screen to share from.");
            return;
        }
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    ArrayList<Uri> uris = new ArrayList<>();
                    String type = null;
                    for (String p : paths.split("\n")) {
                        if (p.isEmpty()) continue;
                        File f = new File(p);
                        if (!f.isFile()) continue;
                        Uri uri = OctagonShareProvider.uriFor(activity, f);
                        if (uri == null) continue;
                        uris.add(uri);
                        String t = OctagonShareProvider.typeOf(f.getName());
                        type = type == null || type.equals(t) ? t : "*/*";
                    }
                    if (uris.isEmpty()) {
                        answer(answerTo, "OnClipFailed", "Nothing to share.");
                        return;
                    }
                    Intent send;
                    if (uris.size() == 1) {
                        send = new Intent(Intent.ACTION_SEND);
                        send.putExtra(Intent.EXTRA_STREAM, uris.get(0));
                    } else {
                        send = new Intent(Intent.ACTION_SEND_MULTIPLE);
                        send.putParcelableArrayListExtra(Intent.EXTRA_STREAM, uris);
                    }
                    send.setType(type);
                    // the read permission goes with the files to whichever app is picked
                    ClipData clip = ClipData.newRawUri(title, uris.get(0));
                    for (int i = 1; i < uris.size(); i++) clip.addItem(new ClipData.Item(uris.get(i)));
                    send.setClipData(clip);
                    send.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
                    Intent chooser = Intent.createChooser(send, title);
                    chooser.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
                    activity.startActivity(chooser);
                    answer(answerTo, "OnClipShared", "opened");
                } catch (Exception e) {
                    String m = e.getMessage();
                    answer(answerTo, "OnClipFailed", m != null ? m : e.getClass().getSimpleName());
                }
            }
        });
    }

    private static void answer(String to, String method, String message) {
        UnityPlayer.UnitySendMessage(to, method, message == null ? "" : message);
    }
}
