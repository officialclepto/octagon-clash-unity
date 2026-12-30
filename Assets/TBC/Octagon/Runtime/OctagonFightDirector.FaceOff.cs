using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 014: the face-off before every fight (not in training). After the walkout the two fighters stand nose to nose in the
    /// middle of the cage, upright and square, the referee between them with his hands out, and the broadcast cuts three times: a low
    /// two-shot that creeps in, then over each one's shoulder onto the other's face. Both lower thirds, the billing and what the
    /// referee says to them are on the screen (in the close-ups only the lower third of the one in the picture). About five seconds;
    /// a tap (or SKIP) goes to the fight. (The first version stood them in their fight stance: their lead legs met before their heads
    /// were close, and the raised gloves hid the faces in the close-ups.)
    /// </summary>
    public sealed partial class OctagonFightDirector
    {
        public const float FaceOffSeconds = 5.2f;
        /// <summary>For the last of it the referee steps in between them ("back to your corners").</summary>
        public const float FaceOffSeparate = 1.2f;
        /// <summary>The cuts: the two-shot, over the blue corner's shoulder onto the red corner, over the red corner's onto the blue.</summary>
        public const float FaceOffCut1 = 2.2f, FaceOffCut2 = 3.7f;
        /// <summary>Centre to centre, metres (for fighters of 1.8 m): their faces a hand apart. (Measured with faceprobe014 in the upright
        /// idle: at .36 their heads were .40 m apart with 13 cm between them.) Build 016: .32 left about 9 cm and looked odd on the
        /// phone; .50 leaves about a forearm, 27 cm, between the faces.</summary>
        public const float FaceOffGap = .50f;
        const string FaceOffClip = "Breathing_Idle";
        /// <summary>Tests: another clip or gap for the face-off (null / 0: the game's).</summary>
        public static string DebugFaceOffClip;
        public static float DebugFaceOffGap;
        static string FaceOffClipNow => string.IsNullOrEmpty(DebugFaceOffClip) ? FaceOffClip : DebugFaceOffClip;
        static float FaceOffGapNow => DebugFaceOffGap > 0f ? DebugFaceOffGap : FaceOffGap;
        /// <summary>The referee's instructions (Docs/Announcer-Script.md: REF_INSTRUCTIONS).</summary>
        public const string RefereeLine = "REFEREE:  “Protect yourselves at all times. Obey my commands. Touch gloves if you want, back to your corners.”";

        bool faceOff, faceOffSettle;
        float faceOffT;
        /// <summary>Tests: no face-off (straight from the walkout into the fight).</summary>
        public static bool DebugSkipFaceOff;
        public bool DebugInFaceOff => faceOff;
        public float DebugFaceOffTime => faceOffT;

        void BeginFaceOff()
        {
            if (Sim == null || Sim.config.training || DebugSkipFaceOff || views[0] == null || views[1] == null) { BeginFight(); return; }
            state = AppState.Walkout;
            faceOff = true; faceOffSettle = true; faceOffT = 0;
            rampWalk = false; walking[0] = walking[1] = false;
            for (int i = 0; i < 2; i++) { views[i].SetHidden(false); views[i].Override(FaceOffClipNow, i * .6f); }
            if (arena?.followSpot != null) arena.followSpot.enabled = false;
            hud.ShowScreen("tale");
            hud.ClearCallouts();
            fcam.faceOffBeat = 0;
            fcam.Snap(); // the red corner on the left of the picture, under the red card (the walkout's cameras leave the camera on either side)
            sfx.Boom(.45f);
            arena.crowd?.Excite(.8f);
            fightFx.Excite(.4f);
            voice?.Say(Announcer.RefInstructions);
        }

        void UpdateFaceOff(float dt)
        {
            faceOffT += dt;
            var touch = hud.Touch;
            bool skip = faceOffT > .35f && (input.ConfirmPressed || input.Any || input.PausePressed || input.BackPressed || touch.tap || touch.skipAll);
            if (skip || faceOffT >= FaceOffSeconds) { EndFaceOff(); return; }
            int beat = faceOffT < FaceOffCut1 ? 0 : faceOffT < FaceOffCut2 ? 1 : 2;
            float beatT = faceOffT - (beat == 0 ? 0f : beat == 1 ? FaceOffCut1 : FaceOffCut2);
            fcam.faceOffBeat = beat;
            for (int i = 0; i < 2; i++) views[i].Override(FaceOffClipNow, faceOffT + i * .6f);
            hud.UpdateFaceOff(faceOffT, FaceOffSeconds, RefereeLine, beat, beatT);
            hud.UpdateBroadcastOnly(dt);
            RenderWorld(dt, FightCamera.Shot.FaceOff, beatT);
        }

        void EndFaceOff()
        {
            faceOff = false;
            for (int i = 0; i < 2; i++) views[i]?.Override(null, 0);
            fightFx.CutShow();
            voice?.Stop();
            BeginFight();
        }

        /// <summary>RenderWorld hook: in the face-off the two of them stand nose to nose in the middle of the cage, on the line between
        /// their corners.</summary>
        void ApplyFaceOff()
        {
            if (!faceOff) return;
            for (int i = 0; i < 2; i++)
            {
                float x = (i == 0 ? -.5f : .5f) * FaceOffGapNow * (Sim.f[0].Scale + Sim.f[1].Scale) * .5f;
                view[i].pos = new Vector3(x, 0, 0);
                view[i].yaw = i == 0 ? Mathf.PI * .5f : -Mathf.PI * .5f;
                view[i].vel = Vector3.zero;
            }
            if (faceOffSettle)
            {
                faceOffSettle = false;
                for (int i = 0; i < 2; i++) views[i].Settle(view[i], view[1 - i], null);
            }
        }

        /// <summary>CI: the face-off at time t (one frame).</summary>
        public void DebugFaceOffAt(float t, float dt)
        {
            if (!faceOff) BeginFaceOff();
            faceOffT = Mathf.Max(0, t - dt);
            UpdateFaceOff(dt);
        }
    }
}
