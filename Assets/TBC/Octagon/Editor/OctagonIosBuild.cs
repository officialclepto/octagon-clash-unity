using System.IO;
using System.Security;
using UnityEditor;
using UnityEditor.Callbacks;

namespace TBC.Octagon.Editor
{
    /// <summary>
    /// Build 011: the iPhone build's Info.plist says why the game may add to Photos: the share sheet of a finish's clip offers Save Video,
    /// and iOS closes an app that saves there without this line. The plist is edited as text (it is XML), so this compiles and is tested
    /// on every build target, not only when the Editor is set to iOS.
    /// </summary>
    public static class OctagonIosBuild
    {
        public const string PhotosKey = "NSPhotoLibraryAddUsageDescription";
        public const string PhotosWhy = "Octagon Clash saves the clips and posters of your finishes to Photos when you choose to save them."; // Build 014: the poster too

        [PostProcessBuild(100)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string plistPath = Path.Combine(path, "Info.plist");
            if (!File.Exists(plistPath)) { UnityEngine.Debug.LogWarning("Octagon: no Info.plist at " + plistPath); return; }
            string text = File.ReadAllText(plistPath);
            string done = AddString(text, PhotosKey, PhotosWhy);
            if (done == null) { UnityEngine.Debug.LogWarning("Octagon: Info.plist has no top-level <dict>; " + PhotosKey + " not added"); return; }
            if (done != text) File.WriteAllText(plistPath, done);
        }

        /// <summary>The plist with a string entry added to its top-level dictionary (unchanged if the key is there already), or null if
        /// the text has no top-level dictionary.</summary>
        public static string AddString(string plist, string key, string value)
        {
            if (plist.Contains("<key>" + key + "</key>")) return plist;
            int root = plist.IndexOf("<plist", System.StringComparison.Ordinal);
            int dict = root >= 0 ? plist.IndexOf("<dict>", root, System.StringComparison.Ordinal) : -1;
            if (dict < 0) return null;
            int at = dict + "<dict>".Length;
            string nl = plist.Contains("\r\n") ? "\r\n" : "\n";
            string entry = nl + "\t<key>" + SecurityElement.Escape(key) + "</key>" + nl + "\t<string>" + SecurityElement.Escape(value) + "</string>";
            return plist.Substring(0, at) + entry + plist.Substring(at);
        }
    }
}
