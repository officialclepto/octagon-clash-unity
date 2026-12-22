using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 011: SHARE after a knockout, a TKO or a submission, on iPhone. The screen is recorded with ReplayKit (Plugins/iOS/OctagonShare.mm)
    /// while the game replays the finish without its HUD; then the share sheet opens with the clip (save it to Photos, send it, post it).
    /// iOS asks the player the first time. Android comes later; in the editor the tests give it a recorder of their own (<see cref="Test"/>).
    /// The phone answers through UnitySendMessage to the object this makes (named KoShare).
    /// </summary>
    public sealed class KoShare : MonoBehaviour
    {
        public enum Phase
        {
            Idle,
            /// <summary>Waiting for the recording to start (iOS may be asking the player).</summary>
            Asking,
            Recording,
            /// <summary>The clip is being written; the share sheet comes next.</summary>
            Saving,
            /// <summary>The share sheet is open.</summary>
            Sheet,
            /// <summary>It didn't work (see <see cref="Error"/>); the game shows why and goes back to <see cref="Phase.Idle"/>.</summary>
            Failed,
        }

        /// <summary>Something that records the screen and offers the clip to share.</summary>
        public interface IRecorder
        {
            bool Available { get; }
            /// <summary>Starts recording, then answers <c>OnShareRecording</c> (or <c>OnShareFailed</c>) to the object of that name.</summary>
            void Start(string answerTo);
            /// <summary>Stops, writes the clip and opens the share sheet: answers <c>OnShareSheet</c>, then <c>OnShareClosed</c>.</summary>
            void Stop();
            /// <summary>Stops without keeping anything.</summary>
            void Cancel();
        }

        /// <summary>Tests: a recorder of their own (they answer with <see cref="Answer"/>). Null: the phone's own, if it has one.</summary>
        public static IRecorder Test;
        public static Phase State { get; private set; }
        public static string Error { get; private set; } = "";
        /// <summary>The last clip was shared or saved (not just looked at).</summary>
        public static bool Shared { get; private set; }

        static KoShare instance;
        static IRecorder Recorder => Test ?? Native;

        /// <summary>This device can record and share a clip.</summary>
        public static bool Supported
        {
            get { var r = Recorder; try { return r != null && r.Available; } catch (Exception) { return false; } }
        }

        /// <summary>Starts recording (the replay of the finish starts once <see cref="State"/> is Recording).</summary>
        public static void Begin()
        {
            if (Recorder == null) { Fail("no screen recorder"); return; }
            if (instance == null)
            {
                var go = new GameObject("KoShare");
                if (Application.isPlaying) DontDestroyOnLoad(go); // (the editor's tests run without Play)
                instance = go.AddComponent<KoShare>();
            }
            State = Phase.Asking; Error = ""; Shared = false;
            try { Recorder.Start(instance.name); }
            catch (Exception e) { Fail(e.Message); }
        }

        /// <summary>The finish has been replayed: keep the clip and offer it.</summary>
        public static void Keep()
        {
            if (State != Phase.Recording) return;
            State = Phase.Saving;
            try { Recorder.Stop(); }
            catch (Exception e) { Fail(e.Message); }
        }

        public static void Abort()
        {
            if (State == Phase.Asking || State == Phase.Recording) { try { Recorder?.Cancel(); } catch (Exception) { } }
            State = Phase.Idle;
        }

        /// <summary>The game has shown why it failed.</summary>
        public static void Acknowledge() { if (State == Phase.Failed) State = Phase.Idle; }

        static void Fail(string why) { Error = why ?? ""; State = Phase.Failed; }

        /// <summary>An answer from the recorder (the phone's through UnitySendMessage, or a test's).</summary>
        public static void Answer(string method, string message)
        {
            switch (method)
            {
                case "OnShareRecording":
                    if (State == Phase.Asking) State = Phase.Recording;
                    else { try { Recorder?.Cancel(); } catch (Exception) { } } // the player gave up before iOS was answered
                    break;
                case "OnShareFailed": if (State != Phase.Idle) Fail(message); break;
                case "OnShareSheet": if (State == Phase.Saving) State = Phase.Sheet; break;
                case "OnShareClosed": Shared = message == "shared"; State = Phase.Idle; break;
            }
        }

        void OnShareRecording(string message) => Answer("OnShareRecording", message);
        void OnShareFailed(string message) => Answer("OnShareFailed", message);
        void OnShareSheet(string message) => Answer("OnShareSheet", message);
        void OnShareClosed(string message) => Answer("OnShareClosed", message);

#if UNITY_IOS && !UNITY_EDITOR
        sealed class Phone : IRecorder
        {
            [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.I1)] static extern bool OctagonShare_Available();
            [DllImport("__Internal")] static extern void OctagonShare_Start(string objectName);
            [DllImport("__Internal")] static extern void OctagonShare_Stop();
            [DllImport("__Internal")] static extern void OctagonShare_Cancel();
            public bool Available => OctagonShare_Available();
            public void Start(string answerTo) => OctagonShare_Start(answerTo);
            public void Stop() => OctagonShare_Stop();
            public void Cancel() => OctagonShare_Cancel();
        }
        static readonly IRecorder Native = new Phone();
#else
        static readonly IRecorder Native = null;
#endif
    }
}
