using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 014: SHARE after a finish makes two things itself, without recording the screen (so iOS asks nothing): a vertical clip of
    /// the finish for stories (720 by 1280, 30 a second, H.264, no sound) and a KO poster (1080 by 1920 PNG). The game renders the
    /// replay frame by frame into a picture of that shape (<see cref="ShareArt"/>); a writer on the phone makes the video (iOS:
    /// AVAssetWriter in Plugins/iOS/OctagonShare.mm; Android: MediaCodec and MediaMuxer in Plugins/Android/OctagonShare.androidlib);
    /// then the phone's share sheet offers both (save, Messages, Instagram, TikTok...). The editor's tests give it a writer and a share
    /// sheet of their own (<see cref="TestWriter"/>, <see cref="TestSharer"/>).
    /// The phone answers through UnitySendMessage to the object named KoClip: OnClipWritten, OnClipShared("shared", "opened" or "")
    /// or OnClipFailed(why).
    /// </summary>
    public sealed class KoClip : MonoBehaviour
    {
        public const int Width = 720, Height = 1280, Fps = 30;
        public const int PosterWidth = 1080, PosterHeight = 1920;

        /// <summary>Makes a video from frames.</summary>
        public interface IWriter
        {
            bool Available { get; }
            bool Begin(string path, int width, int height, int fps);
            /// <summary>One frame: RGBA, 4 bytes a pixel, the bottom row first (as Unity reads a picture back).</summary>
            bool Frame(byte[] rgbaBottomUp);
            /// <summary>Finishes the file, then answers OnClipWritten (or OnClipFailed) to the object named answerTo.</summary>
            void Finish(string answerTo);
            /// <summary>Stops without keeping anything.</summary>
            void Cancel();
            string Error { get; }
        }

        /// <summary>The phone's share sheet for files: answers OnClipShared (or OnClipFailed) to the object named answerTo.</summary>
        public interface ISharer
        {
            bool Available { get; }
            void Share(string[] paths, string title, string answerTo);
        }

        public static IWriter TestWriter;
        public static ISharer TestSharer;
        static IWriter Writer => TestWriter ?? NativeWriter;
        static ISharer Sharer => TestSharer ?? NativeSharer;

        /// <summary>Build 016: this device has a share sheet (photo mode's pictures).</summary>
        public static bool CanShare
        {
            get
            {
                try { var s = Sharer; return s != null && s.Available; }
                catch (Exception) { return false; }
            }
        }

        /// <summary>This device can make the clip and share it.</summary>
        public static bool Supported
        {
            get
            {
                try { var w = Writer; var s = Sharer; return w != null && s != null && w.Available && s.Available; }
                catch (Exception) { return false; }
            }
        }

        public enum Phase
        {
            Idle,
            /// <summary>Taking frames.</summary>
            Writing,
            /// <summary>The file is being finished (the phone answers when it is).</summary>
            Finishing,
            /// <summary>The clip is in its file.</summary>
            Written,
            /// <summary>The share sheet is up.</summary>
            Sheet,
            /// <summary>It didn't work (see <see cref="Error"/>); the game shows why and goes back to <see cref="Phase.Idle"/>.</summary>
            Failed,
        }
        public static Phase State { get; private set; }
        public static string Error { get; private set; } = "";
        /// <summary>The last share was sent or saved (iOS says so; Android only says its sheet opened).</summary>
        public static bool Shared { get; private set; }
        /// <summary>The clip being written, or the last one written.</summary>
        public static string ClipPath { get; private set; } = "";

        static KoClip instance;
        static string AnswerTo
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("KoClip");
                    if (Application.isPlaying) DontDestroyOnLoad(go); // (the editor's tests run without Play)
                    instance = go.AddComponent<KoClip>();
                }
                return instance.name;
            }
        }

        /// <summary>Where the clip and the poster are written: the Share folder of the app's cache (old ones are cleared out).</summary>
        public static string Folder => Path.Combine(Application.temporaryCachePath, "Share");

        /// <summary>A new file in <see cref="Folder"/> (".mp4", ".png"); files from earlier shares go.</summary>
        public static string NewPath(string stamp, string ext)
        {
            Directory.CreateDirectory(Folder);
            foreach (var f in Directory.GetFiles(Folder))
            {
                try { if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddMinutes(-10)) File.Delete(f); }
                catch (Exception) { }
            }
            return Path.Combine(Folder, "OctagonClash-" + stamp + ext);
        }

        // ------------------------------------------------------------ the clip
        public static bool Begin(string path)
        {
            Error = ""; Shared = false; ClipPath = path ?? "";
            var w = Writer;
            if (w == null) { Fail("there is no video writer on this device"); return false; }
            bool ok;
            try { ok = w.Begin(path, Width, Height, Fps); }
            catch (Exception e) { Fail(e.Message); return false; }
            if (!ok) { Fail(w.Error); return false; }
            State = Phase.Writing;
            return true;
        }

        public static bool Frame(byte[] rgbaBottomUp)
        {
            if (State != Phase.Writing) return false;
            try { if (Writer.Frame(rgbaBottomUp)) return true; Fail(Writer.Error); }
            catch (Exception e) { Fail(e.Message); }
            try { Writer?.Cancel(); } catch (Exception) { }
            return false;
        }

        /// <summary>The last frame is in: the file is finished (<see cref="Phase.Written"/> when it is).</summary>
        public static void Finish()
        {
            if (State != Phase.Writing) return;
            State = Phase.Finishing;
            try { Writer.Finish(AnswerTo); }
            catch (Exception e) { Fail(e.Message); }
        }

        /// <summary>Stops whatever is under way and keeps nothing (the clip's file goes).</summary>
        public static void Cancel()
        {
            if (State == Phase.Writing || State == Phase.Finishing) { try { Writer?.Cancel(); } catch (Exception) { } }
            if (State != Phase.Sheet) State = Phase.Idle;
            try { if (!string.IsNullOrEmpty(ClipPath) && File.Exists(ClipPath)) File.Delete(ClipPath); } catch (Exception) { }
        }

        // ------------------------------------------------------------ the share sheet
        public static void Share(string[] paths, string title)
        {
            Shared = false;
            var s = Sharer;
            if (s == null) { Fail("there is no share sheet on this device"); return; }
            State = Phase.Sheet;
            try { s.Share(paths, title, AnswerTo); }
            catch (Exception e) { Fail(e.Message); }
        }

        /// <summary>The game has shown why it failed.</summary>
        public static void Acknowledge() { if (State == Phase.Failed) State = Phase.Idle; }

        static void Fail(string why) { Error = string.IsNullOrEmpty(why) ? "it could not be made" : why; State = Phase.Failed; }

        /// <summary>An answer from the phone (or a test's writer or share sheet).</summary>
        public static void Answer(string method, string message)
        {
            switch (method)
            {
                case "OnClipWritten": if (State == Phase.Finishing) State = Phase.Written; break;
                case "OnClipShared": Shared = message == "shared"; if (State == Phase.Sheet) State = Phase.Idle; break;
                // only a file being finished or a sheet being shown can fail by an answer (a clip being written fails at its frame, and a
                // late answer about a clip given up on must not fail the next one)
                case "OnClipFailed": if (State == Phase.Finishing || State == Phase.Sheet) Fail(message); break;
            }
        }

        void OnClipWritten(string message) => Answer("OnClipWritten", message);
        void OnClipShared(string message) => Answer("OnClipShared", message);
        void OnClipFailed(string message) => Answer("OnClipFailed", message);

        // ------------------------------------------------------------ pixels
        /// <summary>RGBA, bottom row first, to BGRA top row first (iOS's pixel buffers).</summary>
        public static void ToBgraTopDown(byte[] src, byte[] dst, int w, int h)
        {
            int row = w * 4;
            for (int y = 0; y < h; y++)
            {
                int s = (h - 1 - y) * row, d = y * row;
                for (int x = 0; x < row; x += 4)
                {
                    dst[d + x] = src[s + x + 2]; dst[d + x + 1] = src[s + x + 1]; dst[d + x + 2] = src[s + x]; dst[d + x + 3] = 255;
                }
            }
        }

        /// <summary>RGBA, bottom row first, to I420 top row first (Y, then U and V at half size; BT.601 video range): Android's encoder.</summary>
        public static void ToI420TopDown(byte[] src, sbyte[] dst, int w, int h)
        {
            int row = w * 4, ySize = w * h, cw = w / 2, ch = h / 2;
            for (int y = 0; y < h; y++)
            {
                int s = (h - 1 - y) * row, d = y * w;
                for (int x = 0; x < w; x++)
                {
                    int i = s + x * 4, r = src[i], g = src[i + 1], b = src[i + 2];
                    dst[d + x] = (sbyte)(byte)(((66 * r + 129 * g + 25 * b + 128) >> 8) + 16);
                }
            }
            for (int y = 0; y < ch; y++)
            {
                int s0 = (h - 1 - 2 * y) * row, s1 = (h - 2 - 2 * y) * row;
                for (int x = 0; x < cw; x++)
                {
                    int i0 = s0 + x * 8, i1 = s1 + x * 8;
                    int r = (src[i0] + src[i0 + 4] + src[i1] + src[i1 + 4]) >> 2;
                    int g = (src[i0 + 1] + src[i0 + 5] + src[i1 + 1] + src[i1 + 5]) >> 2;
                    int b = (src[i0 + 2] + src[i0 + 6] + src[i1 + 2] + src[i1 + 6]) >> 2;
                    dst[ySize + y * cw + x] = (sbyte)(byte)(((-38 * r - 74 * g + 112 * b + 128) >> 8) + 128);
                    dst[ySize + cw * ch + y * cw + x] = (sbyte)(byte)(((112 * r - 94 * g - 18 * b + 128) >> 8) + 128);
                }
            }
        }

#if UNITY_IOS && !UNITY_EDITOR
        sealed class PhoneWriter : IWriter
        {
            [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.I1)] static extern bool OctagonClip_Begin(string path, int width, int height, int fps);
            [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.I1)] static extern bool OctagonClip_Frame(byte[] bgra, int length);
            [DllImport("__Internal")] static extern void OctagonClip_Finish(string answerTo);
            [DllImport("__Internal")] static extern void OctagonClip_Cancel();
            [DllImport("__Internal")] static extern IntPtr OctagonClip_Error();
            byte[] bgra; int w, h;
            public bool Available => true;
            public bool Begin(string path, int width, int height, int fps) { w = width; h = height; bgra = new byte[w * h * 4]; return OctagonClip_Begin(path, width, height, fps); }
            public bool Frame(byte[] rgba) { ToBgraTopDown(rgba, bgra, w, h); return OctagonClip_Frame(bgra, bgra.Length); }
            public void Finish(string answerTo) => OctagonClip_Finish(answerTo);
            public void Cancel() => OctagonClip_Cancel();
            public string Error { get { var p = OctagonClip_Error(); return p == IntPtr.Zero ? "" : Marshal.PtrToStringAnsi(p); } }
        }
        sealed class PhoneSharer : ISharer
        {
            [DllImport("__Internal")] static extern void OctagonShare_Files(string paths, string title, string answerTo);
            public bool Available => true;
            public void Share(string[] paths, string title, string answerTo) => OctagonShare_Files(string.Join("\n", paths), title, answerTo);
        }
        static readonly IWriter NativeWriter = new PhoneWriter();
        static readonly ISharer NativeSharer = new PhoneSharer();
#elif UNITY_ANDROID && !UNITY_EDITOR
        sealed class PhoneWriter : IWriter
        {
            AndroidJavaObject writer;
            sbyte[] yuv; int w, h;
            string error = "";
            public bool Available => true;
            public bool Begin(string path, int width, int height, int fps)
            {
                Cancel();
                w = width; h = height; yuv = new sbyte[w * h * 3 / 2]; error = "";
                writer = new AndroidJavaObject("com.tbc.octagon.OctagonClipWriter");
                bool ok = writer.Call<bool>("begin", path, width, height, fps);
                if (!ok) error = writer.Call<string>("error");
                return ok;
            }
            public bool Frame(byte[] rgba)
            {
                if (writer == null) { error = "The video was not started."; return false; }
                ToI420TopDown(rgba, yuv, w, h);
                bool ok = writer.Call<bool>("frame", yuv);
                if (!ok) error = writer.Call<string>("error");
                return ok;
            }
            public void Finish(string answerTo)
            {
                // Android finishes the file in this call: the answer comes at once
                bool ok = writer != null && writer.Call<bool>("end");
                if (!ok) error = writer != null ? writer.Call<string>("error") : "The video was not started.";
                writer?.Dispose(); writer = null;
                Answer(ok ? "OnClipWritten" : "OnClipFailed", ok ? "" : error);
            }
            public void Cancel()
            {
                if (writer == null) return;
                try { writer.Call("cancel"); } catch (Exception) { }
                writer.Dispose(); writer = null;
            }
            public string Error => error;
        }
        sealed class PhoneSharer : ISharer
        {
            public bool Available => true;
            public void Share(string[] paths, string title, string answerTo)
            {
                using (var share = new AndroidJavaClass("com.tbc.octagon.OctagonShare"))
                    share.CallStatic("share", string.Join("\n", paths), title, answerTo);
            }
        }
        static readonly IWriter NativeWriter = new PhoneWriter();
        static readonly ISharer NativeSharer = new PhoneSharer();
#else
        static readonly IWriter NativeWriter = null;
        static readonly ISharer NativeSharer = null;
#endif
    }
}
