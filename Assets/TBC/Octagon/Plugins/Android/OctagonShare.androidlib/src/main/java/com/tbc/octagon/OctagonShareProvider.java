package com.tbc.octagon;

import android.content.ContentProvider;
import android.content.ContentValues;
import android.content.Context;
import android.database.Cursor;
import android.database.MatrixCursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import android.provider.OpenableColumns;

import java.io.File;
import java.io.FileNotFoundException;
import java.io.IOException;
import java.util.Locale;

/**
 * Octagon Clash (Build 014): hands the clip and the poster of a finish to the app the player shares them with. Read-only, not exported:
 * an app can open a file only with the permission the share sheet grants it, and only a file in the game's Share folder of its cache
 * (inside: "i", the app's own cache; "e", its cache on the shared storage, where Unity may keep temporaryCachePath).
 */
public final class OctagonShareProvider extends ContentProvider {
    static final String FOLDER = "Share";

    static String authority(Context c) {
        return c.getPackageName() + ".octagonshare";
    }

    /** The content address of a file in a Share folder (null if it is anywhere else). */
    static Uri uriFor(Context c, File f) throws IOException {
        String root = rootOf(c, f.getCanonicalFile().getParentFile());
        if (root == null) return null;
        return new Uri.Builder().scheme("content").authority(authority(c)).appendPath(root).appendPath(f.getName()).build();
    }

    static String typeOf(String name) {
        String n = name == null ? "" : name.toLowerCase(Locale.ROOT);
        if (n.endsWith(".mp4")) return "video/mp4";
        if (n.endsWith(".png")) return "image/png";
        if (n.endsWith(".jpg") || n.endsWith(".jpeg")) return "image/jpeg";
        return "application/octet-stream";
    }

    private static String rootOf(Context c, File folder) throws IOException {
        if (folder == null) return null;
        File inside = new File(c.getCacheDir(), FOLDER).getCanonicalFile();
        if (folder.equals(inside)) return "i";
        File external = c.getExternalCacheDir();
        if (external != null && folder.equals(new File(external, FOLDER).getCanonicalFile())) return "e";
        return null;
    }

    private File fileFor(Uri uri) throws FileNotFoundException {
        Context c = getContext();
        java.util.List<String> parts = uri.getPathSegments();
        if (c == null || parts == null || parts.size() != 2) throw new FileNotFoundException(String.valueOf(uri));
        String root = parts.get(0), name = parts.get(1);
        if (name.isEmpty() || name.contains("/") || name.contains("\\") || name.startsWith(".")) throw new FileNotFoundException(name);
        File base = root.equals("i") ? c.getCacheDir() : root.equals("e") ? c.getExternalCacheDir() : null;
        if (base == null) throw new FileNotFoundException(String.valueOf(uri));
        File f = new File(new File(base, FOLDER), name);
        if (!f.isFile()) throw new FileNotFoundException(name);
        return f;
    }

    @Override
    public boolean onCreate() {
        return true;
    }

    @Override
    public String getType(Uri uri) {
        return typeOf(uri.getLastPathSegment());
    }

    @Override
    public ParcelFileDescriptor openFile(Uri uri, String mode) throws FileNotFoundException {
        if (mode != null && !mode.equals("r")) throw new SecurityException("These files are read-only.");
        return ParcelFileDescriptor.open(fileFor(uri), ParcelFileDescriptor.MODE_READ_ONLY);
    }

    @Override
    public Cursor query(Uri uri, String[] projection, String selection, String[] selectionArgs, String sortOrder) {
        File f;
        try {
            f = fileFor(uri);
        } catch (FileNotFoundException e) {
            return null;
        }
        String[] asked = projection != null ? projection : new String[] { OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE };
        // only the columns this knows, as Android's own FileProvider does
        int n = 0;
        String[] cols = new String[asked.length];
        Object[] values = new Object[asked.length];
        for (String col : asked) {
            if (OpenableColumns.DISPLAY_NAME.equals(col)) {
                cols[n] = col;
                values[n++] = f.getName();
            } else if (OpenableColumns.SIZE.equals(col)) {
                cols[n] = col;
                values[n++] = f.length();
            }
        }
        String[] keptCols = new String[n];
        Object[] keptValues = new Object[n];
        System.arraycopy(cols, 0, keptCols, 0, n);
        System.arraycopy(values, 0, keptValues, 0, n);
        MatrixCursor cursor = new MatrixCursor(keptCols, 1);
        cursor.addRow(keptValues);
        return cursor;
    }

    @Override
    public Uri insert(Uri uri, ContentValues values) {
        throw new UnsupportedOperationException("These files are read-only.");
    }

    @Override
    public int update(Uri uri, ContentValues values, String selection, String[] selectionArgs) {
        throw new UnsupportedOperationException("These files are read-only.");
    }

    @Override
    public int delete(Uri uri, String selection, String[] selectionArgs) {
        throw new UnsupportedOperationException("These files are read-only.");
    }
}
