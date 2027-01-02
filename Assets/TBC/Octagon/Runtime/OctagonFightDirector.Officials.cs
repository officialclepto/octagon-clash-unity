using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 014: the officials in the cage, never fighters. The referee keeps out of the way: during a round he stays on the far side
    /// of the fighters from the camera, about two metres off, and walks only when they have moved well away from his spot, so he is in
    /// the picture behind them, not in front of it (at a camera cut he takes the new far side at once, unseen). He steps in for the
    /// moments that are his: the face-off (his hands between them), the start (his hand between them, then away), a doctor's check
    /// (his arm up for the doctor), a stoppage (in between, waving it off) and, after the fight, the winner's hand raised.
    /// The ringside doctor comes in only for a check (FightSim.Doctor.cs): from the fence to the fighter's face, both hands on it,
    /// and out again after a "FIGHT ON". Neither is in the replays.
    /// </summary>
    public sealed partial class OctagonFightDirector
    {
        Official referee, doctor;
        bool officialsMade;

        /// <summary>Where an official is on the canvas and how far along his walk and his idle are.</summary>
        sealed class OfficialSpot
        {
            public Vector3 at; public float yaw, stride, rest; public bool placed, walking;
            public void Put(Vector3 p, Vector3 look) { at = CombatGeometry.Flat(p); placed = true; walking = false; var d = CombatGeometry.Flat(look - p); if (d.sqrMagnitude > 1e-4f) yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
        }
        readonly OfficialSpot refSpot = new OfficialSpot(), docSpot = new OfficialSpot();
        Vector3 refGoal;
        float refBlocked, refClear, raiseW, stopT = -1f;
        int raiseArm = -1;
        /// <summary>Build 014: the side of the winner the referee raises the hand from (flat, from the winner; fixed once chosen, so
        /// a celebration that swings the shoulders does not send him walking round them).</summary>
        Vector3 raiseSide;

        /// <summary>The doctor is looking at a cut in the corner (a round break), until a moment after his verdict.</summary>
        bool DoctorInCorner => Sim != null && Sim.phase == FightPhase.RoundBreak && Sim.doctorFor >= 0 && Sim.doctorBetween
                               && Sim.doctorTimer < FightSim.DoctorBreakVerdictAt + .8f;
        int docCheck = -1; bool docGone = true;
        /// <summary>The fighter standing for the doctor with the hands down (-1: nobody): the guard hid the face from the close-up.</summary>
        int docStill = -1;
        FightCamera.Shot lastOfficialShot;

        /// <summary>Tests: the officials (null until the first fight), and none at all.</summary>
        public Official DebugReferee => referee;
        public Official DebugDoctor => doctor;
        public static bool DebugNoOfficials;
        /// <summary>Tests: how high the winner's hand is held (0..1).</summary>
        public float DebugRaise => raiseW;
        /// <summary>Tests: the winner's arm the referee holds up (0 left, 1 right, -1 none yet).</summary>
        public int DebugRaiseArm => raiseArm;

        bool OfficialsOn => Sim != null && !Sim.config.training && !DebugNoOfficials && (state != AppState.Walkout || faceOff) && state != AppState.Menu;

        void MakeOfficials()
        {
            if (officialsMade) return;
            officialsMade = true;
            referee = Official.Make(Official.Role.Referee, transform);
            doctor = Official.Make(Official.Role.Doctor, transform);
            referee?.Show(false); doctor?.Show(false);
        }

        void DropOfficials()
        {
            referee?.Destroy(); doctor?.Destroy();
            referee = doctor = null; officialsMade = false;
        }

        /// <summary>A new fight: the referee is placed when he is first needed, the doctor is out.</summary>
        void ResetOfficials()
        {
            refSpot.placed = docSpot.placed = false;
            raiseW = 0; raiseArm = -1; raiseSide = Vector3.zero; stopT = -1f; refBlocked = refClear = 0;
            docCheck = -1; docGone = true; docStill = -1;
            HideOfficials();
        }

        void HideOfficials() { referee?.Show(false); doctor?.Show(false); }

        /// <summary>RenderWorld: before the camera, the doctor's close-up is aimed at the face being looked at.</summary>
        void AimDoctorShot()
        {
            int who = Sim.doctorFor;
            if (who < 0) return;
            var head = views[who]?.Bone(HumanBodyBones.Head);
            fcam.doctorHead = head != null ? head.position + Vector3.up * (.04f * view[who].Scale) : view[who].pos + Vector3.up * (1.66f * view[who].Scale);
            fcam.doctorFacing = view[who].Forward;
            fcam.doctorSide = DoctorCutSide();
        }

        /// <summary>The side of the face the doctor looks at (the fighter's own right +1, left -1, 0 the nose).</summary>
        int DoctorCutSide() => Sim.doctorSpot >= 0
            ? (Sim.doctorSpot == FaceDamage.BrowL || Sim.doctorSpot == FaceDamage.UnderL ? -1 : Sim.doctorSpot == FaceDamage.Bridge ? 0 : 1)
            : Sim.doctorEyeSide;

        /// <summary>Does the doctor's close-up show now? (a check in a round, a check in the corner, the stoppage after it)</summary>
        bool DoctorShotOn()
        {
            if (Sim == null || Sim.doctorFor < 0) return false;
            float t = Sim.doctorTimer;
            if (Sim.phase == FightPhase.Doctor) return t >= FightSim.DoctorLookFrom && t < FightSim.DoctorLookTo;
            if (Sim.phase == FightPhase.RoundBreak && Sim.doctorBetween) return t >= 1.5f && t < FightSim.DoctorBreakVerdictAt + .7f;
            return false;
        }

        /// <summary>How far into the doctor's close-up (its push-in).</summary>
        float DoctorShotTime() => Sim.doctorTimer - (Sim.doctorBetween ? 1.5f : FightSim.DoctorLookFrom);

        /// <summary>RenderWorld, after the fighters and the camera: where the officials are and what they do this frame.</summary>
        void UpdateOfficials(float dt, FightCamera.Shot shot)
        {
            if (!OfficialsOn || shot == FightCamera.Shot.Menu || shot == FightCamera.Shot.Stage) { HideOfficials(); return; }
            MakeOfficials();
            bool cut = fcam.JustCut || shot != lastOfficialShot;
            lastOfficialShot = shot;
            if (referee != null) UpdateReferee(dt, cut);
            if (doctor != null) UpdateDoctor(dt, cut, shot);
        }

        // ------------------------------------------------------------ the referee
        void UpdateReferee(float dt, bool cut)
        {
            var o = referee;
            Vector3 a = CombatGeometry.Flat(view[0].pos), b = CombatGeometry.Flat(view[1].pos), mid = (a + b) * .5f;
            Vector3 eye = cam.transform.position;
            Vector3 away = CombatGeometry.Flat(mid - eye);
            away = away.sqrMagnitude > .01f ? away.normalized : Vector3.forward;
            float scale = Official.HeightOf(Official.Role.Referee) / 1.8f;
            bool over = Sim.phase == FightPhase.Over && Sim.result != null;
            var method = over ? Sim.result.method : FightMethod.None;
            int winner = over ? Sim.result.winner : -1;
            bool stopped = over && (method == FightMethod.KO || method == FightMethod.TKO || method == FightMethod.Submission);
            Vector3 goal, watch = mid + Vector3.up * 1.4f;
            float rate = .85f;
            bool raising = false;

            if (faceOff)
            {
                // on the far side behind the taller one's shoulder while they stare (his head showed between their faces in the two-shot),
                // then "back to your corners": he steps in, his hands out between their chests
                Vector3 axis = CombatGeometry.Flat(b - a).normalized, side = CombatGeometry.RightOf(axis);
                if (Vector3.Dot(side, away) < 0) side = -side;
                Vector3 toTall = view[1].Scale > view[0].Scale ? axis : -axis;
                bool separate = faceOffT > FaceOffSeconds - FaceOffSeparate;
                goal = separate ? mid + side * .5f : mid + side * .8f + toTall * .42f;
                if (!refSpot.placed || cut || faceOffT < .05f) refSpot.Put(goal, mid);
                Walk(o, refSpot, goal, mid, dt, rate);
                if (separate && !refSpot.walking)
                    for (int s = 0; s < 2; s++)
                    {
                        // his left hand toward the fighter on his left
                        Vector3 right = CombatGeometry.RightOf(CombatGeometry.Flat(mid - refSpot.at).normalized);
                        Vector3 toward = Vector3.Dot(axis, right) > 0 == (s == 1) ? axis : -axis;
                        Vector3 at = mid + toward * .07f + side * .02f + Vector3.up * (1.22f * scale);
                        o.Reach(s, at, at + (s == 0 ? -right : right) * .5f - side * .3f - Vector3.up * .3f, 1f, toward);
                    }
                o.Hands(separate ? HandPose.Open : HandPose.Relaxed, separate ? HandPose.Open : HandPose.Relaxed, 8f);
                o.Look(view[faceOffT < FaceOffSeconds * .5f ? 0 : 1].pos + Vector3.up * 1.65f, .7f);
            }
            else if (Sim.phase == FightPhase.Intro)
            {
                // the start: in close on the far side, his hand between them; it goes up and away as he says go
                goal = mid + away * .95f;
                if (!refSpot.placed || cut && CombatGeometry.Flat(refSpot.at - goal).magnitude > .5f) refSpot.Put(goal, mid);
                Walk(o, refSpot, goal, mid, dt, rate);
                float left = Sim.phaseTimer;
                Vector3 to = CombatGeometry.Flat(mid - refSpot.at).normalized, right = CombatGeometry.RightOf(to);
                Vector3 at = mid - to * .25f + Vector3.up * (1.3f * scale) + Vector3.up * (.45f * CombatGeometry.Smooth((.45f - left) / .3f));
                o.Reach(1, at, refSpot.at + right * .6f + Vector3.up * .8f, 1f, -Vector3.up);
                o.Hands(HandPose.Relaxed, HandPose.Open, 8f);
                o.Look(mid + Vector3.up * 1.6f, .8f);
                refGoal = goal;
            }
            else if (over && Sim.result.doctor && state != AppState.Results)
            {
                // the doctor has seen enough: he waves it off where he stands, by the fighter
                int who = Sim.doctorFor >= 0 ? Sim.doctorFor : 1 - Mathf.Max(0, winner);
                goal = refSpot.placed ? refSpot.at : CombatGeometry.Flat(view[who].pos) + away * .9f;
                if (!refSpot.placed) refSpot.Put(goal, view[who].pos);
                if (stopT < 0) stopT = 0; stopT += dt;
                Walk(o, refSpot, goal, view[who].pos, dt, rate);
                if (stopT < 2.2f) WaveOff(o, stopT, scale);
                o.Look(view[who].pos + Vector3.up * 1.6f, .8f);
            }
            else if (stopped && state != AppState.Results)
            {
                // a stoppage: in between them, by the beaten fighter, waving it off
                int loser = winner >= 0 ? 1 - winner : 1;
                if (stopT < 0) stopT = 0; stopT += dt;
                Vector3 l = CombatGeometry.Flat(view[loser].pos), w = winner >= 0 ? CombatGeometry.Flat(view[winner].pos) : l + away;
                Vector3 u = CombatGeometry.Flat(w - l); u = u.sqrMagnitude > .01f ? u.normalized : away;
                Vector3 bodyAt = l;
                if (view[loser].mode == FighterMode.KO || view[loser].IsDown) bodyAt = l + CombatGeometry.Flat(view[loser].Forward) * -.5f; // the body lies behind the feet
                goal = bodyAt + u * .7f + away * .45f;
                if (!refSpot.placed) refSpot.Put(RefWatchSpot(eye, 1.9f, a, b), mid);
                bool go = stopT > .3f; // a moment to see it, then in
                Walk(o, refSpot, go ? goal : refSpot.at, bodyAt, dt, go ? 1.35f : rate, .55f);
                if (stopT > .3f && stopT < 2.6f) WaveOff(o, stopT - .3f, scale);
                o.Look(bodyAt + Vector3.up * .5f, .7f);
            }
            else if (over || state == AppState.Results)
            {
                // after it: the winner's hand up (a draw: he stands between them)
                if (state == AppState.Results && winner >= 0) raising = RaiseHand(o, winner, eye, dt, scale);
                else
                {
                    goal = refSpot.placed ? refGoal : mid + away * 1.4f;
                    if (!refSpot.placed) { refSpot.Put(goal, mid); refGoal = goal; }
                    Walk(o, refSpot, refGoal, mid, dt, rate);
                }
            }
            else if (Sim.phase == FightPhase.Doctor || Sim.phase == FightPhase.RoundBreak && Sim.doctorFor >= 0 && Sim.doctorBetween && !Sim.doctorWaiting)
            {
                // a doctor's check: beside the fighter, on the side away from the close-up of the cut (it is on the cut's side), a little
                // behind them; his arm up for the doctor as he calls time
                int who = Sim.doctorFor;
                Vector3 s = CombatGeometry.Flat(view[who].pos), f = CombatGeometry.Flat(view[who].Forward).normalized, r = CombatGeometry.RightOf(f);
                int cutSide = DoctorCutSide();
                float lens = cutSide != 0 ? cutSide : fcam.DoctorShotSide;
                r *= -Mathf.Sign(lens);
                goal = s + r * 1.0f - f * .15f;
                if (!refSpot.placed) refSpot.Put(goal, s);
                Walk(o, refSpot, goal, s, dt, 1.1f);
                float t = Sim.doctorTimer;
                if (!Sim.doctorBetween && t < 1.6f)
                {
                    var sh = o.Bone(HumanBodyBones.RightUpperArm);
                    Vector3 fwd = Quaternion.Euler(0, refSpot.yaw, 0) * Vector3.forward;
                    Vector3 up = sh != null ? sh.position + Vector3.up * (.56f * scale) + fwd * .08f : refSpot.at + Vector3.up * 2.1f;
                    o.Reach(1, up, (sh != null ? sh.position : up) + Quaternion.Euler(0, refSpot.yaw, 0) * Vector3.right * .5f, CombatGeometry.Smooth(t / .3f) * (1f - CombatGeometry.Smooth((t - 1.25f) / .3f)), fwd);
                    o.Hands(HandPose.Relaxed, HandPose.Open, 8f);
                }
                o.Look(view[who].pos + Vector3.up * 1.65f, .8f);
                refGoal = goal;
            }
            else if (Sim.phase == FightPhase.RoundBreak)
            {
                // the break: the middle of the cage, a step to the far side
                goal = away * .6f;
                if (!refSpot.placed) refSpot.Put(goal, Vector3.zero);
                Walk(o, refSpot, goal, eye, dt, rate);
                refGoal = goal;
            }
            else
            {
                // the round: on the far side, out of the way. A cut (and a stoppage being over) puts him there at once
                float near = Sim.ground != null || view[0].IsDown || view[1].IsDown ? 1.6f : 1.95f;
                Vector3 spot = RefWatchSpot(eye, near, a, b);
                bool wrongSide = Vector3.Dot(refSpot.at - mid, away) < .2f;
                if (!refSpot.placed || cut && (wrongSide || CombatGeometry.Flat(refSpot.at - spot).magnitude > 1.2f)) { refSpot.Put(spot, mid); refGoal = spot; }
                // he moves when they have moved well away from his spot, or come too close to it
                float room = Mathf.Min(CombatGeometry.Flat(refGoal - a).magnitude, CombatGeometry.Flat(refGoal - b).magnitude);
                if (CombatGeometry.Flat(spot - refGoal).magnitude > 1.05f || room < 1.05f) refGoal = spot;
                Walk(o, refSpot, refGoal, mid + Vector3.up * 1.2f, dt, room < 1.2f ? 1.15f : rate);
                o.Look(mid + Vector3.up * 1.3f, .55f);
                o.Hands(HandPose.Relaxed, HandPose.Relaxed, 6f);
            }
            if (!raising) raiseW = Mathf.MoveTowards(raiseW, 0f, dt * 3f);
            o.Pose(dt);
            if (raiseW > 1e-3f) HoldWinnersArm(o, winner, scale);
            // never in front of the fighters: when he does stand in the way of the lens, he is not drawn until he is clear again
            // (not while he raises the hand: then he is the picture)
            bool blocks = !faceOff && !raising && (o.Blocks(eye, view[0].pos + Vector3.up * 1.3f) || o.Blocks(eye, view[1].pos + Vector3.up * 1.3f));
            if (blocks) { refBlocked += dt; refClear = 0; } else { refClear += dt; refBlocked = 0; }
            if (!o.Shown && (refClear > .5f || cut && !blocks)) o.Show(true);
            else if (o.Shown && refBlocked > .25f) o.Show(false);
        }

        /// <summary>One frame of an official's legs: to a goal and round the fighters, never through them, at the pace of his own stride
        /// (the clip's feet stay planted); there he stands and turns to what he watches.</summary>
        /// <param name="clearance">How far he keeps from a fighter who is between him and the goal.</param>
        void Walk(Official o, OfficialSpot w, Vector3 goal, Vector3 watch, float dt, float rate, float clearance = .8f)
        {
            var lib = OctagonAnimLibrary.Load();
            var walk = lib != null ? lib.Clip(AnimatedFighterRig.WalkClip) : null;
            var stand = lib != null ? lib.Clip(AnimatedFighterRig.StandClip) : null;
            goal = FightSim.ClampInside(CombatGeometry.Flat(goal), FightSim.CageApothem - .45f);
            Vector3 d = CombatGeometry.Flat(goal - w.at);
            float left = d.magnitude, pace = walk != null ? walk.groundPace * o.PaceScale : 1.3f;
            if (pace < .4f) pace = 1.3f;
            bool go = walk != null && left > (w.walking ? .1f : .38f); // he starts only for a real step, then goes all the way
            if (go)
            {
                Vector3 dir = d / left;
                for (int i = 0; i < 2; i++)
                {
                    // round a fighter who stands between him and the goal
                    Vector3 rel = CombatGeometry.Flat(view[i].pos - w.at);
                    float along = Vector3.Dot(rel, dir);
                    if (along <= 0f || along >= left + .2f) continue;
                    Vector3 lateral = rel - dir * along;
                    float lat = lateral.magnitude;
                    if (lat >= clearance) continue;
                    Vector3 aside = lat > 1e-3f ? -lateral / lat : CombatGeometry.RightOf(dir);
                    dir += aside * ((clearance - lat) / clearance * 1.6f);
                }
                dir = CombatGeometry.Flat(dir).normalized;
                float step = Mathf.Min(left, pace * rate * dt);
                w.at = FightSim.ClampInside(w.at + dir * step, FightSim.CageApothem - .4f);
                w.stride += step / pace;
                if (dt > 0) w.yaw = Mathf.MoveTowardsAngle(w.yaw, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 400f * dt);
                w.walking = true;
                o.Play(walk.clip, w.stride % Mathf.Max(.1f, walk.length), .22f);
            }
            else
            {
                w.walking = false;
                Vector3 to = CombatGeometry.Flat(watch - w.at);
                if (to.sqrMagnitude > .01f && dt > 0) w.yaw = Mathf.MoveTowardsAngle(w.yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 150f * dt);
                w.rest += dt;
                if (stand != null) o.Play(stand.clip, w.rest % Mathf.Max(.1f, stand.length), .3f);
            }
            o.Place(w.at, w.yaw);
        }

        /// <summary>The referee's place during a round: on the far side of the pair from the lens, a little to one side (so he is seen
        /// between them, not hidden behind one), inside the fence, with room to both.</summary>
        Vector3 RefWatchSpot(Vector3 eye, float near, Vector3 a, Vector3 b)
        {
            Vector3 mid = (a + b) * .5f, away = CombatGeometry.Flat(mid - eye);
            away = away.sqrMagnitude > .01f ? away.normalized : Vector3.forward;
            float dist = near + CombatGeometry.Flat(b - a).magnitude * .25f, bestScore = float.MinValue;
            Vector3 best = mid + away * dist;
            for (int k = -5; k <= 5; k++)
            {
                Vector3 p = FightSim.ClampInside(mid + Quaternion.AngleAxis(k * 16f, Vector3.up) * away * dist, FightSim.CageApothem - .5f);
                float room = Mathf.Min(CombatGeometry.Flat(p - a).magnitude, CombatGeometry.Flat(p - b).magnitude);
                float behind = Vector3.Dot(CombatGeometry.Flat(p - mid), away);
                float score = Mathf.Min(room, 1.7f) * 2f - Mathf.Abs(Mathf.Abs(k) - 1.5f) * .1f - CombatGeometry.Flat(p - refSpot.at).magnitude * .12f
                              - (behind < .6f ? (.6f - behind) * 3f : 0f);
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        /// <summary>Both arms over his head, crossing and uncrossing: it's over.</summary>
        void WaveOff(Official o, float t, float scale)
        {
            var head = o.Bone(HumanBodyBones.Head);
            if (head == null) return;
            Quaternion facing = Quaternion.Euler(0, refSpot.yaw, 0);
            Vector3 fwd = facing * Vector3.forward, right = facing * Vector3.right;
            float k = CombatGeometry.Smooth(t / .25f) * (1f - CombatGeometry.Smooth((t - 1.9f) / .35f));
            float swing = Mathf.Cos(t * Mathf.PI * 2f * 1.5f);
            for (int s = 0; s < 2; s++)
            {
                float sign = s == 0 ? -1f : 1f;
                Vector3 at = head.position + Vector3.up * (.2f * scale) + fwd * (.18f * scale) + right * (sign * -swing * .3f * scale);
                o.Reach(s, at, head.position + right * (sign * .7f) - fwd * .2f, k, fwd);
            }
            o.Hands(HandPose.Open, HandPose.Open, 10f);
        }

        /// <summary>The winner's hand: he goes to the winner's side (the one nearer him), takes the wrist and raises it. True while he is
        /// at it.</summary>
        bool RaiseHand(Official o, int winner, Vector3 eye, float dt, float scale)
        {
            var wv = views[winner];
            if (wv == null) return false;
            if (raiseArm < 0 || raiseSnap) PlaceForRaise(winner, eye);
            if (raiseArm < 0) return false;
            Vector3 goal = RaiseGoal(winner);
            Walk(o, refSpot, goal, eye, dt, .95f, .4f);
            // there: standing beside them (once the arm is up, a step of the winner's does not let it drop)
            float off = CombatGeometry.Flat(refSpot.at - goal).magnitude;
            bool there = !refSpot.walking && off < (raiseW > .5f ? .45f : .2f);
            bool now = verdictT < 0f || verdictT > VerdictRaiseAt; // in the verdict the line is said first
            raiseW = Mathf.MoveTowards(raiseW, there && now ? 1f : 0f, dt * (there ? 1.6f : 3f));
            o.Look(eye, .5f);
            return true;
        }

        /// <summary>Where the referee stands to raise the hand (inside the fence).</summary>
        Vector3 RaiseGoal(int winner) =>
            FightSim.ClampInside(CombatGeometry.Flat(view[winner].pos) + raiseSide * (.55f * view[winner].Scale), FightSim.CageApothem - .45f);

        /// <summary>Build 014: chooses the side of the winner the referee raises the hand from: across the picture on the side he is on
        /// now, and a little behind them, so the winner stays in front (the referee's black shirt filled half the picture beside them),
        /// then the winner's arm on that side. In the verdict he is put there for the cut.</summary>
        void PlaceForRaise(int winner, Vector3 eye)
        {
            var wv = views[winner];
            if (wv == null) return;
            Vector3 w = CombatGeometry.Flat(view[winner].pos), toLens = CombatGeometry.Flat(eye - w);
            toLens = toLens.sqrMagnitude > .01f ? toLens.normalized : Vector3.back;
            Vector3 across = CombatGeometry.RightOf(-toLens); // across the picture
            Vector3 now = refSpot.placed ? CombatGeometry.Flat(refSpot.at - w) : across;
            float sideNow = Vector3.Dot(now, across) >= 0f ? 1f : -1f;
            raiseSide = (across * sideNow - toLens * .55f).normalized;
            var l = wv.Bone(HumanBodyBones.LeftUpperArm); var r = wv.Bone(HumanBodyBones.RightUpperArm);
            raiseArm = l == null || r == null ? 1 : Vector3.Dot(l.position - r.position, raiseSide) > 0f ? 0 : 1;
            Vector3 goal = RaiseGoal(winner);
            if (raiseSnap || !refSpot.placed) { raiseSnap = false; refSpot.Put(goal, goal + toLens - raiseSide * .3f); }
        }

        /// <summary>After his Pose: the winner's arm goes up (over the clip), and the referee's near hand holds its wrist.</summary>
        void HoldWinnersArm(Official o, int winner, float scale)
        {
            if (winner < 0 || raiseArm < 0 || views[winner] == null) return;
            var wv = views[winner];
            var up = wv.Bone(raiseArm == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            var lo = wv.Bone(raiseArm == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            var hand = wv.Bone(raiseArm == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (up == null || lo == null || hand == null) return;
            Vector3 outward = CombatGeometry.Flat(up.position - view[winner].pos).normalized;
            float k = CombatGeometry.Smooth(raiseW), s = view[winner].Scale;
            Vector3 high = up.position + Vector3.up * (.56f * s) + outward * (.1f * s);
            AnimatedFighterRig.TwoBonePole(up, lo, hand, high, up.position + outward * .5f - Vector3.up * .2f, k);
            // his hand on the wrist, from the side of the winner's arm nearest him (the referee's own pose has been done: one more reach)
            int mine = Vector3.Dot(CombatGeometry.Flat(view[winner].pos - refSpot.at), Quaternion.Euler(0, refSpot.yaw, 0) * Vector3.right) > 0 ? 1 : 0;
            var rUp = o.Bone(mine == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            var rLo = o.Bone(mine == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            var rHand = o.Bone(mine == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (rUp == null || rLo == null || rHand == null) return;
            Vector3 wrist = Vector3.Lerp(lo.position, hand.position, .82f) - outward * .03f;
            AnimatedFighterRig.TwoBonePole(rUp, rLo, rHand, wrist, rUp.position - outward * .3f - Vector3.up * .5f, k);
        }

        // ------------------------------------------------------------ the doctor
        void UpdateDoctor(float dt, bool cut, FightCamera.Shot shot)
        {
            var o = doctor;
            int who = Sim.doctorFor;
            bool checkOn = who >= 0 && (Sim.phase == FightPhase.Doctor || Sim.phase == FightPhase.RoundBreak && Sim.doctorBetween && !Sim.doctorWaiting
                                        || Sim.phase == FightPhase.Over && Sim.result != null && Sim.result.doctor && state != AppState.Results);
            if (checkOn && Sim.doctorChecks != docCheck)
            {
                // a new check: he comes in at the fence behind the fighter, on the far side from the lens
                docCheck = Sim.doctorChecks; docGone = false;
                Vector3 s = CombatGeometry.Flat(view[who].pos);
                Vector3 from = s + CombatGeometry.Flat(s - cam.transform.position).normalized * 2.6f;
                if (Sim.doctorBetween)
                {
                    // in the corner the fighter has turned to the middle: the doctor comes along the fence from the side away from the
                    // close-up (it looks from the cut's side), not round the fighter's back
                    Vector3 fw = CombatGeometry.Flat(view[who].Forward).normalized;
                    int sg = DoctorCutSide(); if (sg == 0) sg = fcam.DoctorShotSide >= 0 ? 1 : -1;
                    from = s - CombatGeometry.RightOf(fw) * (sg * 1.3f) + fw * .25f;
                }
                docSpot.Put(FightSim.ClampInside(from, FightSim.CageApothem - .35f), s);
            }
            // after "FIGHT ON" he goes with the cut back to the broadcast; in the corner, when the stats cover the cage
            bool fightOn = Sim.doctorSaid && !Sim.doctorStops;
            if (!checkOn || docGone || fightOn && (cut || Sim.phase == FightPhase.Fighting) || Sim.doctorBetween && Sim.doctorSaid && Sim.doctorTimer > FightSim.DoctorBreakVerdictAt + .75f)
            {
                docGone = docGone || checkOn;
                o.Show(false);
                if (docStill >= 0) { views[docStill]?.Override(null, 0); docStill = -1; } // the guard comes back up
                return;
            }
            // the one he looks at stands for it, hands down
            if (docStill != who && docStill >= 0) views[docStill]?.Override(null, 0);
            docStill = who;
            views[who]?.Override("Breathing_Idle", Sim.doctorTimer);
            o.Show(true);
            Vector3 at = CombatGeometry.Flat(view[who].pos), face = CombatGeometry.Flat(view[who].Forward).normalized;
            Vector3 goal = at + face * (.36f * view[who].Scale + .06f); // close: at .58 m his hands fell 9 cm short of the temple
            var head = views[who]?.Bone(HumanBodyBones.Head);
            Vector3 headAt = head != null ? head.position : at + Vector3.up * 1.62f;
            Walk(o, docSpot, goal, headAt, dt, 1.05f, .5f);
            bool there = !docSpot.walking && CombatGeometry.Flat(docSpot.at - goal).magnitude < .25f;
            if (there && !(Sim.doctorSaid && Sim.doctorTimer > (Sim.doctorBetween ? FightSim.DoctorBreakVerdictAt : FightSim.DoctorVerdictAt) + .6f))
            {
                // both hands on the head, clear of the cut the camera looks at: one flat on the side of the head on the cut's side, above
                // and behind the eye, its fingers back over the ear; the other cups the back of the head on the other side. (Build 014's
                // first pictures: the far hand held the cheek from below, its fingers up past the chin like a spike; then the near hand
                // stood on the temple with its fingers straight up, a black paddle between the lens and the cut.)
                int sideOfCut = DoctorCutSide(), sgn = sideOfCut == 0 ? (fcam.DoctorShotSide >= 0 ? 1 : -1) : sideOfCut;
                Vector3 own = CombatGeometry.RightOf(face), up = head != null ? head.up : Vector3.up;
                float sc = view[who].Scale;
                Vector3 temple = headAt + own * (sgn * .086f * sc) + up * (.06f * sc) - face * (.015f * sc);
                Vector3 nape = headAt - own * (sgn * .07f * sc) + up * (.045f * sc) - face * (.06f * sc);
                Vector3 brow = headAt + own * (sgn * .04f * sc) + up * (.06f * sc) + face * (.09f * sc);
                // facing the fighter, the doctor's left hand is on the fighter's right
                int cutHand = sgn > 0 ? 0 : 1;
                o.Reach(cutHand, temple, temple + own * (sgn * .3f) - up * .42f + face * .3f, .95f, headAt - temple, up * .45f - face * .8f);
                o.Reach(1 - cutHand, nape, nape - own * (sgn * .3f) - up * .4f + face * .3f, .9f, headAt - nape, up * .7f - face * .35f);
                o.Hands(HandPose.Relaxed, HandPose.Relaxed, 8f);
                o.Look(brow, 1f);
            }
            else o.Look(headAt, .6f);
            o.Pose(dt);
        }
    }
}
