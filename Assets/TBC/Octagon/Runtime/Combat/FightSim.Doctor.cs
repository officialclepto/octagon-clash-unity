using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 014: the ringside doctor. Only a deep cut (worst over an eye, with the blood running into it) or an eye swollen shut brings
    /// the doctor in, a few times in a hundred fights. The referee waits for a break in the action (both fighters on their feet and
    /// apart, nobody throwing), calls time and the clock stops; the doctor looks, and then it is "FIGHT ON" or "THE DOCTOR HAS SEEN
    /// ENOUGH" - a TKO by doctor stoppage. The doctor also looks at a bad cut in the corner between rounds, before the cutman works on it
    /// (that stoppage comes at the end of the round just fought). A fighter is looked at again only when it has got worse.
    /// The verdict has dice of its own, so a fight without a check rolls as it did before the doctor came in.
    /// </summary>
    public sealed partial class FightSim
    {
        /// <summary>How bad a face has to be for the referee to call the doctor (<see cref="DoctorSeverity"/>).</summary>
        /// <summary>No check in the last seconds of a round (the doctor looks in the corner at the bell).</summary>
        public const float DoctorLastSeconds = 5f;
        public const float DoctorCall = .74f;
        /// <summary>A check during a round: seconds from "TIME" to the restart, and when the verdict comes.</summary>
        public const float DoctorSeconds = 7.2f, DoctorVerdictAt = 5.4f;
        /// <summary>From here the doctor is at the fighter's face (the camera goes in close).</summary>
        public const float DoctorLookFrom = 2.0f, DoctorLookTo = 6.0f;
        /// <summary>A check in the corner between rounds: when its verdict comes (the break is <see cref="CombatData.Rules.breakSeconds"/>).</summary>
        public const float DoctorBreakVerdictAt = 3.8f;
        /// <summary>A break with the doctor in the corner is this much longer (the round's stats still get their few seconds after him).</summary>
        public const float DoctorBreakExtra = 3f;
        /// <summary>A check in the corner waits for the fighter to be in his corner, turned to the middle; no longer than this.</summary>
        public const float DoctorWaitLongest = 5f;

        /// <summary>Whose face the doctor is looking at (-1: no check on).</summary>
        public int doctorFor = -1;
        /// <summary>The cut (<see cref="FaceDamage"/> spot), or -1 for an eye swollen shut (its side in <see cref="doctorEyeSide"/>).</summary>
        public int doctorSpot = -1, doctorEyeSide;
        /// <summary>Seconds into the check.</summary>
        public float doctorTimer;
        /// <summary>The check is in the corner between rounds.</summary>
        public bool doctorBetween;
        /// <summary>A check in the corner that waits for the fighter to get there and turn round (the doctor, his close-up and the
        /// verdict come after; Build 014's first pictures caught the back of the fighter's head on his walk to the corner).</summary>
        public bool doctorWaiting;
        float doctorWaited;
        /// <summary>The verdict, rolled when the check starts and given at <see cref="DoctorVerdictAt"/>; given yet?</summary>
        public bool doctorStops, doctorSaid;
        /// <summary>Checks in this fight, and how many of them were in the corner between rounds.</summary>
        public int doctorChecks, doctorChecksBetween;
        readonly float[] doctorSeen = new float[2];
        System.Random doctorRng;
        float DoctorRand => (float)(doctorRng ??= new System.Random(unchecked(config.seed * 131 + 17))).NextDouble();

        /// <summary>Tests: no doctor at all; and how much likelier the stoppage is than the game's own odds.</summary>
        public static bool DebugNoDoctor;
        public static float DebugDoctorOdds = 1f;

        /// <summary>How badly a face needs the doctor, 0..1.25: the worst of a cut over an eye (more with the blood in the eye), on the
        /// nose, under an eye, and an eye swollen shut. spot: the cut, or -1 for the eye (side -1 left, +1 right).</summary>
        public static float DoctorSeverity(FaceDamage face, out int spot, out int side)
        {
            spot = -1; side = 0;
            if (face == null) return 0f;
            float worst = 0f;
            for (int k = 0; k < FaceDamage.Spots; k++)
            {
                float c = face.cut[k];
                if (c <= 0f) continue;
                float sev = k == FaceDamage.BrowL || k == FaceDamage.BrowR ? c * (1f + .25f * face.blood[k]) : k == FaceDamage.Bridge ? c * .8f : c * .7f;
                if (sev > worst) { worst = sev; spot = k; }
            }
            for (int sd = -1; sd <= 1; sd += 2)
            {
                float shut = face.Shut(sd) * .98f;
                if (shut > worst) { worst = shut; spot = -1; side = sd; }
            }
            if (spot >= 0) side = spot == FaceDamage.BrowL || spot == FaceDamage.UnderL ? -1 : spot == FaceDamage.Bridge ? 0 : 1;
            return worst;
        }

        /// <summary>The chance that the doctor stops it at this severity.</summary>
        public static float DoctorOdds(float severity) => Mathf.Clamp((severity - .70f) * 1.7f, .08f, .85f) * DebugDoctorOdds;

        /// <summary>What the doctor is looking at, for the screen ("CUT OVER THE LEFT EYE", "THE RIGHT EYE IS SWOLLEN SHUT").</summary>
        public string DoctorWhat => doctorSpot >= 0 ? (doctorSpot == FaceDamage.Bridge ? "CUT ON THE BRIDGE OF THE NOSE" : "CUT " + FaceDamage.SpotName(doctorSpot))
            : (doctorEyeSide < 0 ? "THE LEFT EYE IS SWOLLEN SHUT" : "THE RIGHT EYE IS SWOLLEN SHUT");

        /// <summary>Every tick of a round: is a check due, and is there a break in the action for it?</summary>
        void DoctorWatch()
        {
            if (Training || DebugNoDoctor || phase != FightPhase.Fighting || doctorFor >= 0) return;
            if (clinch != null || ground != null || hold != null) return; // the referee waits for the fighters to be up and apart
            if (clock < DoctorLastSeconds) return; // with seconds to go he lets the round end: the doctor looks in the corner at the bell
            for (int i = 0; i < 2; i++) if (f[i].mode != FighterMode.Neutral || !f[i].Alive) return;
            int who = -1, spot = -1, side = 0; float worst = 0f;
            for (int i = 0; i < 2; i++)
            {
                float sev = DoctorSeverity(f[i].face, out int sp, out int sd);
                if (sev < DoctorCall || sev < doctorSeen[i] + .15f || sev <= worst) continue;
                who = i; spot = sp; side = sd; worst = sev;
            }
            if (who >= 0) StartDoctor(who, spot, side, worst, false);
        }

        void StartDoctor(int who, int spot, int side, float severity, bool between)
        {
            doctorFor = who; doctorSpot = spot; doctorEyeSide = side; doctorTimer = 0f; doctorBetween = between; doctorSaid = false;
            doctorWaiting = between; doctorWaited = 0f;
            doctorSeen[who] = severity;
            doctorChecks++;
            if (between) doctorChecksBetween++;
            doctorStops = DoctorRand < DoctorOdds(severity);
            if (between) { if (phase == FightPhase.RoundBreak) phaseTimer += DoctorBreakExtra; }
            else
            {
                phase = FightPhase.Doctor; phaseTimer = DoctorSeconds;
                for (int i = 0; i < 2; i++) { var s = f[i]; s.vel = Vector3.zero; s.buffer = ActionRequest.None; s.guard = GuardLevel.None; }
            }
            Emit(FightEventType.DoctorCheck, 1 - who, who, point: CombatGeometry.HeadCenter(f[who]),
                text: between ? "THE DOCTOR IS IN THE CORNER" : "TIME! THE DOCTOR IS CALLED IN");
        }

        /// <summary>A check during a round: the clock is stopped, the other fighter waits a few steps away; the verdict, then the restart.</summary>
        void DoctorTick()
        {
            phaseTimer -= Dt; doctorTimer += Dt;
            var s = f[doctorFor]; var o = f[1 - doctorFor];
            for (int i = 0; i < 2; i++) f[i].modeTime += Dt;
            // the one being looked at comes a step or two off the fence (room for the doctor, and for the camera), the other one waits
            // a few steps away; they walk there (the legs step), they are not slid
            Vector3 home = CombatGeometry.Flat(s.pos);
            float fromMiddle = home.magnitude;
            Integrate(s, fromMiddle > 2.1f && doctorTimer < 2.6f ? -home / fromMiddle * .75f : Vector3.zero, Dt);
            Vector3 away = CombatGeometry.Flat(o.pos - s.pos);
            float gap = away.magnitude;
            Integrate(o, gap < 2.5f ? (gap > .05f ? away / gap : -s.Forward) * .9f : Vector3.zero, Dt);
            ClampToCage(s); ClampToCage(o);
            FaceOpponent(s, 240f); FaceOpponent(o, 240f);
            if (!doctorSaid && doctorTimer >= DoctorVerdictAt) DoctorVerdict();
            if (phase != FightPhase.Doctor) return;
            if (phaseTimer <= 0f)
            {
                phase = FightPhase.Fighting; doctorFor = -1;
                Emit(FightEventType.Bell); Emit(FightEventType.Callout, text: "FIGHT!");
            }
        }

        /// <summary>A check in the corner: its verdict partway through the break (the cutman works on after a "FIGHT ON").</summary>
        void DoctorBreakTick()
        {
            if (doctorFor < 0 || !doctorBetween) return;
            if (doctorWaiting)
            {
                doctorWaited += Dt;
                var s = f[doctorFor];
                Vector3 corner = CornerSpot(doctorFor);
                bool home = CombatGeometry.Flat(corner - s.pos).magnitude < .3f && Vector3.Dot(s.Forward, -corner.normalized) > .85f;
                if (!home && doctorWaited < DoctorWaitLongest) return;
                doctorWaiting = false;
            }
            doctorTimer += Dt;
            if (!doctorSaid && doctorTimer >= DoctorBreakVerdictAt) DoctorVerdict();
        }

        void DoctorVerdict()
        {
            doctorSaid = true;
            int who = doctorFor;
            Emit(FightEventType.DoctorVerdict, 1 - who, who, point: CombatGeometry.HeadCenter(f[who]),
                text: doctorStops ? "THE DOCTOR HAS SEEN ENOUGH!" : "FIGHT ON!");
            if (!doctorStops) return;
            result ??= new FightResult();
            result.doctor = true; result.finish = "DOCTOR STOPPAGE";
            Finish(1 - who, FightMethod.TKO, "TKO · DOCTOR STOPPAGE");
        }

        /// <summary>At the bell: a bad cut is looked at in the corner, before the cutman closes it.</summary>
        void DoctorAtTheBell()
        {
            if (Training || DebugNoDoctor) return;
            int who = -1, spot = -1, side = 0; float worst = 0f;
            for (int i = 0; i < 2; i++)
            {
                float sev = DoctorSeverity(f[i].face, out int sp, out int sd);
                if (sev < DoctorCall - .04f || sev < doctorSeen[i] + .1f || sev <= worst) continue;
                who = i; spot = sp; side = sd; worst = sev;
            }
            if (who >= 0) StartDoctor(who, spot, side, worst, true);
        }

        /// <summary>The next round waits for a check in the corner: for its verdict and a moment after it.</summary>
        bool DoctorHoldsBreak => doctorFor >= 0 && doctorBetween && !doctorStops && (doctorWaiting || doctorTimer < DoctorBreakVerdictAt + 1.4f);

        /// <summary>Tests: a check on fighter i now, whatever the face (the verdict as given, or rolled when null).</summary>
        public void DebugCallDoctor(int i, bool? stops = null, bool between = false)
        {
            float sev = DoctorSeverity(f[i].face, out int sp, out int sd);
            StartDoctor(i, sp, sd, Mathf.Max(sev, DoctorCall), between);
            if (stops.HasValue) doctorStops = stops.Value;
        }
    }
}
