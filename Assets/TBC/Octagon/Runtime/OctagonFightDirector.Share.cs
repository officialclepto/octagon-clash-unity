using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 014: SHARE after a knockout, a TKO or a submission, on iPhone and Android. The replay of the finish runs again while a lens
    /// of its own films it upright (<see cref="ShareArt"/>), one frame of the clip each frame, with the titles over it; the KO poster is
    /// taken a moment after the blow lands. The phone writes the clip (<see cref="KoClip"/>), then its share sheet offers the clip and
    /// the poster over the results. (Build 011 recorded the screen with ReplayKit, on iPhone only, after iOS had asked the player.)
    /// </summary>
    public sealed partial class OctagonFightDirector
    {
        /// <summary>The poster is taken this many ticks after the blow lands (the head has turned with it).</summary>
        const int PosterAfter = 5;
        /// <summary>How long the phone may take to finish the file before the game gives up on it.</summary>
        const float ClipFinishLongest = 20f;

        bool clipOn, shareOpen, posterDone, posterMade, replayCut;
        ShareArt shareArt;
        string clipPath = "", posterPath = "";
        int clipFrames, clipTotal;
        float shareWait;
        readonly List<Vector3> sharePoints = new List<Vector3>();
        static readonly HumanBodyBones[] ShareBones =
        {
            HumanBodyBones.Head, HumanBodyBones.Hips, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, // the shoulders and elbows (from above)
        };

        /// <summary>SHARE's label after a finish the device can make a clip of (KO, TKO or submission), or null.</summary>
        string ShareLabel()
        {
            var r = Sim != null ? Sim.result : null;
            if (r == null || r.doctor || Sim.config.training || finishAt < 0 || !KoClip.Supported) return null; // a doctor stoppage has no blow to share
            return r.method == FightMethod.KO ? "SHARE KO" : r.method == FightMethod.TKO ? "SHARE TKO" : r.method == FightMethod.Submission ? "SHARE SUB" : null;
        }

        /// <summary>The replay's pace at this tick of it: slow around the blow.</summary>
        float ReplaySpeedAt(float at) => Mathf.Lerp(.24f, .72f, Mathf.SmoothStep(0, 1, (Mathf.Abs(at - replayHit) - 5f) / 20f));

        /// <summary>How many frames the replay of the finish lasts at this rate (for SHARE's progress).</summary>
        int ReplayFramesAt(int fps)
        {
            int passes = Sim.result != null && Sim.result.method != FightMethod.Submission ? 3 : 2;
            float total = replayLength * passes, cursor = 0f;
            int n = 0;
            while (n < 100000)
            {
                cursor += (1f / fps) * ReplaySpeedAt(cursor % Mathf.Max(1, replayLength)) / FightSim.Dt;
                if (cursor >= total) break;
                n++;
            }
            return n;
        }

        /// <summary>SHARE: the finish replays and is filmed for the clip.</summary>
        void BeginShare()
        {
            if (state != AppState.Results || verdictT >= 0f || ShareLabel() == null || KoClip.State != KoClip.Phase.Idle) return;
            hud.SetResultNote("");
            try
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                clipPath = KoClip.NewPath(stamp, ".mp4");
                posterPath = KoClip.NewPath(stamp, ".png");
                shareArt = new ShareArt(cam, ShareWords(), Resources.Load<Texture2D>("Octagon/UI/badge"));
            }
            catch (Exception e)
            {
                DropShareArt();
                hud.SetResultNote("COULDN'T MAKE THE CLIP" + Why(e.Message));
                return;
            }
            if (!KoClip.Begin(clipPath)) { DropShareArt(); hud.SetResultNote(FailNote()); KoClip.Acknowledge(); return; }
            clipOn = true; posterDone = posterMade = false; shareOpen = false; clipFrames = 0;
            StartReplay();
            clipTotal = Mathf.Max(1, ReplayFramesAt(KoClip.Fps));
            hud.SetReplayTag("SHARE", "MAKING YOUR CLIP");
        }

        /// <summary>UpdateReplay, once the replay has moved: this frame of the clip (and the poster, a moment after the blow).</summary>
        void ClipFrame(int pass, float tick)
        {
            if (shareArt == null) { StopClip("COULDN'T MAKE THE CLIP"); return; }
            SharePoints();
            shareArt.Aim(cam, sharePoints, replayCut || clipFrames == 0, 1f / KoClip.Fps);
            Vector3 mid = (view[0].pos + view[1].pos) * .5f;
            byte[] px;
            try
            {
                // the fence panel between the lens and the fighters goes, and the focus is the lens's own
                arena.UpdateFenceFade(shareArt.LensPosition, mid);
                look.FocusFrom(shareArt.LensPosition);
                px = shareArt.ClipFrame();
                if (!posterDone && pass == 0 && tick >= replayHit + PosterAfter) MakePoster(); // (its own spot, fence and focus)
            }
            catch (Exception e) { StopClip("COULDN'T MAKE THE CLIP" + Why(e.Message)); return; }
            finally
            {
                arena.UpdateFenceFade(cam.transform.position, mid);
                look.FocusFrom(cam.transform.position);
            }
            if (!KoClip.Frame(px)) { StopClip(FailNote()); return; }
            clipFrames++;
            hud.SetReplayTag("SHARE", "MAKING YOUR CLIP  ·  " + Mathf.Clamp(100 * clipFrames / clipTotal, 0, 99) + "%");
        }

        void MakePoster()
        {
            posterDone = true;
            Vector3 mid = (view[0].pos + view[1].pos) * .5f;
            try
            {
                var spot = shareArt.PosterSpot();
                arena.UpdateFenceFade(spot, mid);
                look.FocusFrom(spot);
                File.WriteAllBytes(posterPath, shareArt.PosterPng(spot));
                posterMade = true;
            }
            catch (Exception e) { posterMade = false; Debug.LogWarning("Octagon: no KO poster this time: " + e.Message); } // the clip goes on without it
            finally
            {
                arena.UpdateFenceFade(cam.transform.position, mid);
                look.FocusFrom(cam.transform.position);
            }
        }

        /// <summary>The replay is over: the phone finishes the file, and the share sheet comes up over the results when it has.</summary>
        void FinishClip()
        {
            clipOn = false;
            if (!posterDone && shareArt != null) MakePoster(); // (a replay too short to reach the blow)
            DropShareArt();
            shareWait = 0f;
            KoClip.Finish();
            BackToResults(KoClip.State == KoClip.Phase.Failed ? FailNote() : "FINISHING YOUR CLIP...");
            if (KoClip.State == KoClip.Phase.Failed) KoClip.Acknowledge();
        }

        /// <summary>No clip after all: the files go and the results come back with a line saying why.</summary>
        void StopClip(string note)
        {
            clipOn = false;
            KoClip.Cancel();
            try { if (File.Exists(posterPath)) File.Delete(posterPath); } catch (Exception) { }
            DropShareArt();
            BackToResults(note);
        }

        void BackToResults(string note)
        {
            state = AppState.Results;
            fcam.Snap(); // a cut back to the broadcast view behind the results (not a slow swing down from the replay's overhead pass)
            if (arena?.followSpot != null) arena.followSpot.enabled = false;
            if (belt != null) belt.SetActive(true);
            hud.ShowScreen("results");
            hud.SetReplayTag("REPLAY", "");
            hud.SetResultNote(note ?? "");
        }

        void DropShareArt()
        {
            shareArt?.Dispose();
            shareArt = null;
        }

        /// <summary>On the results: the share sheet once the clip is written, then how it went (or why there's no clip).</summary>
        void ShareNews(float dt)
        {
            switch (KoClip.State)
            {
                case KoClip.Phase.Finishing:
                    shareWait += dt;
                    if (shareWait > ClipFinishLongest) { KoClip.Cancel(); hud.SetResultNote("COULDN'T MAKE THE CLIP  ·  THE PHONE TOOK TOO LONG"); }
                    break;
                case KoClip.Phase.Written:
                    hud.SetResultNote("");
                    shareOpen = true;
                    KoClip.Share(posterMade && File.Exists(posterPath) ? new[] { clipPath, posterPath } : new[] { clipPath }, "Share your finish");
                    break;
                case KoClip.Phase.Failed:
                    hud.SetResultNote(FailNote()); KoClip.Acknowledge(); shareOpen = false;
                    break;
                case KoClip.Phase.Idle:
                    if (shareOpen) { shareOpen = false; hud.SetResultNote(KoClip.Shared ? "CLIP SHARED" : ""); }
                    break;
            }
        }

        /// <summary>A new fight: a clip still being finished for the last one is dropped (its share sheet would come up over this one).</summary>
        void ForgetShare()
        {
            if (clipOn) { clipOn = false; DropShareArt(); }
            if (KoClip.State == KoClip.Phase.Writing || KoClip.State == KoClip.Phase.Finishing || KoClip.State == KoClip.Phase.Written) KoClip.Cancel();
            else KoClip.Acknowledge();
            shareOpen = false;
        }

        static string FailNote() => "COULDN'T MAKE THE CLIP" + Why(KoClip.Error);

        static string Why(string why) => !string.IsNullOrEmpty(why) && why.Length <= 70 ? "  ·  " + why.ToUpperInvariant() : "";

        /// <summary>What the titles say: how it ended, the blow, the round and the time, who won and who lost.</summary>
        ShareArt.Words ShareWords()
        {
            var r = Sim.result;
            string method = r.method == FightMethod.KO ? (r.flash ? "FLASH KO" : "KNOCKOUT") : r.method == FightMethod.TKO ? "TKO"
                : r.method == FightMethod.Submission ? "SUBMISSION" : r.method.ToString().ToUpperInvariant();
            string blow = r.detail ?? "";
            int dot = blow.IndexOf(" · ", StringComparison.Ordinal);
            if (dot >= 0 && dot <= 12) blow = blow.Substring(dot + 3); // "KO · HEAD KICK": the method is the title already
            int secs = Mathf.CeilToInt(r.time);
            string detail = (blow.Length > 0 ? blow + "  ·  " : "") + "ROUND " + r.round + "  ·  " + secs / 60 + ":" + (secs % 60).ToString("00");
            int w = Mathf.Clamp(r.winner, 0, 1);
            return new ShareArt.Words { method = method, detail = detail, winner = Sim.f[w].def.name, loser = Sim.f[1 - w].def.name };
        }

        /// <summary>The points the lens keeps in its frame: both fighters, head to feet and hands.</summary>
        void SharePoints()
        {
            sharePoints.Clear();
            for (int i = 0; i < 2; i++)
            {
                var v = views[i];
                float sc = view[i].Scale;
                bool any = false;
                foreach (var b in ShareBones)
                {
                    var t = v != null ? v.Bone(b) : null;
                    if (t == null) continue;
                    sharePoints.Add(b == HumanBodyBones.Head ? t.position + Vector3.up * (.15f * sc) : t.position);
                    any = true;
                }
                if (!any) sharePoints.Add(view[i].pos + Vector3.up * (1.85f * sc));
                sharePoints.Add(view[i].pos);
            }
        }

        // ------------------------------------------------------------ tests
        /// <summary>CI: SHARE and the steps after it, as the frame loop runs them.</summary>
        public void DebugShare() => OnHudAction("share");
        public void DebugShareStep(float dt)
        {
            if (state == AppState.Replay) UpdateReplay(dt);
            else if (state == AppState.Results) ShareNews(dt);
        }
        public bool DebugSharing => clipOn;
        public string DebugShareLabel => ShareLabel();
        public ShareArt DebugShareArt => shareArt;
        public string DebugClipPath => clipPath;
        public string DebugPosterPath => posterPath;
        public bool DebugPosterMade => posterMade;
        public int DebugClipTotal => clipTotal;
        public IReadOnlyList<Vector3> DebugSharePoints => sharePoints;
    }
}
