using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 014: "and the winner…". Before the results panel covers the cage, a few seconds on the referee raising the winner's hand:
    /// the camera close on the two of them from the broadcast side, the winner's lower third, how and when it was won, and the
    /// announcer's winner line (a recording when there is one). A tap or SKIP goes on to the results. Not in training, not for a draw.
    /// (Until now the referee raised the hand behind the results panel, where nobody saw it.)
    /// </summary>
    public sealed partial class OctagonFightDirector
    {
        public const float VerdictSeconds = 3.6f;
        /// <summary>When the referee lifts the arm, seconds into the verdict (the line is said first).</summary>
        public const float VerdictRaiseAt = .7f;
        float verdictT = -1f;
        bool raiseSnap;
        /// <summary>Tests: straight to the results panel.</summary>
        public static bool DebugNoVerdict;
        public bool DebugInVerdict => verdictT >= 0f;
        public float DebugVerdictTime => verdictT;

        /// <summary>Starts the verdict if this result has one (the results panel is filled already and comes after it).</summary>
        bool BeginVerdict()
        {
            var r = Sim?.result;
            verdictT = -1f;
            if (DebugNoVerdict || r == null || r.winner < 0 || Sim.config.training || views[r.winner] == null) return false;
            verdictT = 0f;
            raiseSnap = true; // the referee is at the winner's side when the picture cuts to them
            hud.ShowScreen("tale");
            hud.ClearCallouts();
            hud.UpdateVerdict(0f, VerdictSeconds, r.winner, VerdictLine(r));
            VerdictVoice(r);
            arena.crowd?.Excite(.9f);
            return true;
        }

        void UpdateVerdict(float dt)
        {
            verdictT += dt;
            var touch = hud.Touch;
            bool skip = verdictT > .5f && (input.ConfirmPressed || input.Any || input.PausePressed || input.BackPressed || touch.tap || touch.skipAll);
            if (skip || verdictT >= VerdictSeconds) { EndVerdict(); return; }
            hud.UpdateVerdict(verdictT, VerdictSeconds, Sim.result.winner, VerdictLine(Sim.result));
        }

        void EndVerdict()
        {
            verdictT = -1f;
            hud.ShowScreen("results");
        }

        /// <summary>"WINNER BY KNOCKOUT · CROSS · ROUND 2 · 1:34".</summary>
        static string VerdictLine(FightResult r)
        {
            if (r == null) return "";
            string how = r.detail ?? "";
            int dot = how.IndexOf(" · ", System.StringComparison.Ordinal);
            string what = dot >= 0 ? how.Substring(dot + 3) : "";
            string method = r.doctor ? "DOCTOR STOPPAGE"
                : r.method == FightMethod.KO ? "KNOCKOUT"
                : r.method == FightMethod.TKO ? "TKO"
                : r.method == FightMethod.Submission ? "SUBMISSION"
                : how;
            if (r.doctor) what = "";
            int secs = Mathf.CeilToInt(r.time);
            string clock = (secs / 60) + ":" + (secs % 60).ToString("00");
            return "WINNER BY " + method + (what.Length > 0 ? "  ·  " + what : "") + "  ·  ROUND " + r.round + "  ·  " + clock;
        }

        /// <summary>The announcer: how it was won, "and new" / "and still" in a title fight, the winner's name.</summary>
        void VerdictVoice(FightResult r)
        {
            if (voice == null || r == null || r.winner < 0) return; // (a draw is called at the final bell: OctagonFightDirector.Voice)
            string line = r.doctor ? Announcer.WinnerDoctor
                : r.method == FightMethod.KO ? Announcer.WinnerKO
                : r.method == FightMethod.TKO ? Announcer.WinnerTKO
                : r.method == FightMethod.Submission ? Announcer.WinnerSub
                : (r.detail ?? "").Contains("SPLIT") ? Announcer.WinnerSplit
                : (r.detail ?? "").Contains("MAJORITY") ? Announcer.WinnerMajority
                : Announcer.WinnerUnanimous;
            var def = Sim.f[r.winner].def;
            string name = Announcer.Name(def);
            voice.Stop();
            if (titleFight) voice.Say(line, verdictChampion ? Announcer.AndStill : Announcer.AndNew, name);
            else voice.Say(line, name);
        }

        /// <summary>Was the winner the champion before the fight (said before the career moves the belt).</summary>
        bool verdictChampion;

        /// <summary>Where the verdict's camera looks: between the winner's chest and the referee's.</summary>
        void AimVerdictShot()
        {
            var r = Sim?.result;
            if (r == null || r.winner < 0) return;
            // the referee is put beside the winner for the cut before the camera frames them (not a frame later)
            if (raiseSnap && referee != null) PlaceForRaise(r.winner, cam.transform.position);
            Vector3 w = view[r.winner].pos;
            Vector3 rf = referee != null && referee.Shown && refSpot.placed ? refSpot.at : CombatGeometry.Flat(w);
            fcam.verdictAt = Vector3.Lerp(CombatGeometry.Flat(w), rf, .3f) + Vector3.up * (1.42f * view[r.winner].Scale);
        }
    }
}
