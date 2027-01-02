using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    public static partial class OctagonCI
    {
        // ------------------------------------------------------------------ Build 014: Fight Night (the referee, the doctor, the face-off)

        const float Frame014 = 1f / 30f;

        /// <summary>Skinned meshes are frozen in batch-mode pictures unless they recalculate per render (the officials appear in the first frame
        /// of a fight that needs them).</summary>
        static void Unfreeze014()
        {
            foreach (var smr in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
        }

        static Vector3 Flat014(Vector3 v) => new Vector3(v.x, 0, v.z);

        /// <summary>A still of an official: the camera where it is put (a studio shot, the fight camera is not moved back before it).</summary>
        static void Studio014(Camera cam, RenderTexture rt, Vector3 eye, Vector3 at, float fov, string name)
        {
            float before = cam.fieldOfView;
            cam.transform.position = eye; cam.transform.LookAt(at); cam.fieldOfView = fov;
            ReadScene(cam, rt); Shot(cam, rt, name);
            cam.fieldOfView = before;
        }

        /// <summary>"-labMoves officials014": both officials made and dressed, their gloves, the lettering, and where the referee stands in a round.</summary>
        static void Officials014(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            dir.DebugStartFight(0, 0, 1);
            Settle(dir, 1.7f);
            for (int k = 0; k < 40; k++) dir.DebugRender(Frame014);
            Unfreeze014();
            var rf = dir.DebugReferee; var doc = dir.DebugDoctor;
            Check(rf != null && doc != null, "officials014: the referee and the ringside doctor are made for a fight");
            if (rf == null || doc == null) return;
            Info("officials014: " + rf.DebugState);
            Info("officials014: " + doc.DebugState);
            foreach (var o in new[] { rf, doc })
            {
                var r = o.Outfit;
                Check(o.Gloved, $"officials014: {o.instance.name} wears the nitrile gloves with fingers");
                Check(r != null && r.shirt > 300 && r.trousers > 300 && r.shoes > 40 && r.print > 6 && r.note == "",
                      $"officials014: {o.instance.name} is dressed: shirt {r?.shirt}, trousers {r?.trousers}, shoes {r?.shoes}, lettering {r?.print} triangles, skin {r?.skin} {r?.note}");
            }
            var sim = dir.Sim;
            Vector3 mid = (sim.f[0].pos + sim.f[1].pos) * .5f, at = Flat014(rf.instance.transform.position), eye = cam.transform.position;
            float d0 = Flat014(at - sim.f[0].pos).magnitude, d1 = Flat014(at - sim.f[1].pos).magnitude;
            float behind = Vector3.Dot(Flat014(at - mid), Flat014(mid - eye).normalized);
            Info($"officials014: in the round the referee stands {d0:0.00} m and {d1:0.00} m from the fighters, {behind:0.00} m beyond them from the camera, shown {rf.Shown}");
            Check(rf.Shown && Mathf.Min(d0, d1) > 1.1f && behind > .5f, "officials014: in a round the referee stands on the far side of the fighters from the camera, out of their way");
            Check(!doc.Shown, "officials014: the doctor is not in the cage without a check");
            Shot(cam, rt, "officials_round");

            // the referee in the studio: front, back (the lettering), side, his hands close up
            Vector3 f = rf.instance.transform.forward, rgt = rf.instance.transform.right, chest = at + Vector3.up * 1.15f;
            Studio014(cam, rt, chest + f * 2.9f + Vector3.up * .15f, chest, 40f, "ref_front");
            Studio014(cam, rt, chest - f * 2.9f + Vector3.up * .15f, chest, 40f, "ref_back");
            Studio014(cam, rt, at + Vector3.up * 1.45f - f * 1.15f, at + Vector3.up * 1.4f, 32f, "ref_back_close");
            Studio014(cam, rt, chest + rgt * 2.9f, chest, 40f, "ref_side");
            var hand = rf.Bone(HumanBodyBones.RightHand);
            if (hand != null) Studio014(cam, rt, hand.position + f * .45f + rgt * .25f + Vector3.up * .05f, hand.position, 32f, "ref_hand");
            var head = rf.Bone(HumanBodyBones.Head);
            if (head != null) Studio014(cam, rt, head.position + f * .9f, head.position, 30f, "ref_face");

            // the doctor in the studio, beside him (no check: the director has him hidden; he is shown for these pictures only)
            doc.Show(true);
            doc.Place(at + rgt * 1.3f, rf.instance.transform.eulerAngles.y);
            var lib = OctagonAnimLibrary.Load();
            doc.Play(lib.Clip(AnimatedFighterRig.StandClip).clip, .5, 0f); doc.Pose(0);
            Unfreeze014();
            Vector3 dAt = at + rgt * 1.3f, dChest = dAt + Vector3.up * 1.1f;
            Studio014(cam, rt, dChest + f * 2.9f + Vector3.up * .15f, dChest, 40f, "doc_front");
            Studio014(cam, rt, dChest - f * 2.9f + Vector3.up * .15f, dChest, 40f, "doc_back");
            Studio014(cam, rt, (chest + dChest) * .5f + f * 4.2f + Vector3.up * .2f, (chest + dChest) * .5f, 40f, "officials_pair");
            doc.Show(false);
        }

        /// <summary>"-labMoves faceoff014": the face-off after the walkout, its three cuts, and the referee's start.</summary>
        static void FaceOff014(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            dir.DebugStartFight(0, 0, 1, true);
            dir.DebugAttachHud(); hudRef = dir.DebugHud;
            dir.DebugFaceOffAt(0f, Frame014);
            Unfreeze014();
            Check(dir.DebugInFaceOff, "faceoff014: the walkout ends in the face-off");
            var marks = new[] { .7f, 1.7f, 2.6f, 3.4f, 4.1f, 4.9f };
            int m = 0; float t = 0f, gap = 0f, hands = 9f, over = 0f; string where = "", refX = "?"; bool refBetween = true;
            var sim = dir.Sim;
            while (dir.DebugInFaceOff && t < 6f)
            {
                dir.DebugPlayFrame(Frame014); t += Frame014;
                Unfreeze014();
                if (t > 1f && t < 1.1f)
                {
                    var h0 = dir.DebugView(0).Bone(HumanBodyBones.Head); var h1 = dir.DebugView(1).Bone(HumanBodyBones.Head);
                    gap = h0 != null && h1 != null ? Vector3.Distance(h0.position, h1.position) : 0f;
                    var rf = dir.DebugReferee;
                    var rh = rf != null ? rf.Bone(HumanBodyBones.Head) : null;
                    if (rh != null && h0 != null && h1 != null)
                    {
                        // in the two-shot his head is not between their faces
                        float x0 = cam.WorldToViewportPoint(h0.position).x, x1 = cam.WorldToViewportPoint(h1.position).x, xr = cam.WorldToViewportPoint(rh.position).x;
                        refBetween = xr > Mathf.Min(x0, x1) && xr < Mathf.Max(x0, x1);
                        refX = $"{x0:0.00} / {x1:0.00}, referee {xr:0.00}";
                    }
                    (over, where) = Overlap012(dir);
                }
                if (t > OctagonFightDirector.FaceOffSeconds - .25f && hands > 8f)
                {
                    // at the end ("back to your corners") his hands are between them
                    var h0 = dir.DebugView(0).Bone(HumanBodyBones.Head); var h1 = dir.DebugView(1).Bone(HumanBodyBones.Head);
                    var rf = dir.DebugReferee;
                    if (rf != null && h0 != null && h1 != null)
                    {
                        Vector3 mid = (h0.position + h1.position) * .5f;
                        var hl = rf.Bone(HumanBodyBones.LeftHand); var hr = rf.Bone(HumanBodyBones.RightHand);
                        if (hl != null && hr != null) hands = Mathf.Max(Flat014(hl.position - mid).magnitude, Flat014(hr.position - mid).magnitude);
                    }
                }
                if (m < marks.Length && t >= marks[m]) { Shot(cam, rt, $"faceoff_{m}"); m++; }
            }
            Info($"faceoff014: heads {gap:0.00} m apart; the referee's hands {hands:0.00} m from between them; bodies through each other {over * 100:0.0} cm ({where}); it lasted {t:0.0} s");
            Check(gap > .42f && gap < .7f, $"faceoff014: face to face, a forearm apart (Build 016; {gap:0.00} m between their heads)");
            Check(hands < .35f, $"faceoff014: at the end the referee's hands are out between them ({hands:0.00} m)");
            Check(!refBetween, $"faceoff014: in the two-shot the referee's head is not between their faces (across the picture: {refX})");
            Check(over < .05f, $"faceoff014: the two of them do not stand in each other ({over * 100:0.0} cm, {where})");
            Check(!dir.DebugInFaceOff && dir.DebugStateName == "Fight" && sim.phase == FightPhase.Intro, $"faceoff014: then the fight starts ({dir.DebugStateName}, {sim.phase})");
            Check(dir.DebugVoice.Said.Contains(Announcer.RefInstructions), "faceoff014: the referee's instructions are asked for (a recording plays when there is one)");
            // the start: his hand between them, then away
            float s = 0f; int k = 0;
            while (sim.phase == FightPhase.Intro && s < 3f)
            {
                dir.DebugPlayFrame(Frame014); s += Frame014; Unfreeze014();
                if (k == 0 && s > .6f || k == 1 && s > 1.5f) { Shot(cam, rt, $"start_{k}"); k++; }
            }
            for (int j = 0; j < 45; j++) { dir.DebugPlayFrame(Frame014); Unfreeze014(); }
            Shot(cam, rt, "start_2");
            hudRef = null;
        }

        /// <summary>One fight frame after another until a condition (or a time limit); pictures at the given times.</summary>
        static float Play014(OctagonFightDirector dir, Camera cam, RenderTexture rt, float seconds, System.Func<bool> until, (float at, string name)[] shots, System.Action<float> each = null)
        {
            float t = 0f; int m = 0;
            while (t < seconds && (until == null || !until()))
            {
                dir.DebugPlayFrame(Frame014); t += Frame014;
                Unfreeze014();
                each?.Invoke(t);
                while (shots != null && m < shots.Length && t >= shots[m].at) { Shot(cam, rt, shots[m].name); m++; }
            }
            return t;
        }

        /// <summary>"-labMoves doctor014": a check in a round (FIGHT ON), a check that stops it, and a check in the corner between rounds.</summary>
        static void Doctor014(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            // ---- a check in the round: the cut over the left eye of the blue corner
            dir.DebugStartFight(0, 0, 1);
            dir.DebugAttachHud(); hudRef = dir.DebugHud;
            Settle(dir, 2.0f);
            var sim = dir.Sim;
            var face = sim.f[1].face;
            Check(face != null, "doctor014: the fighters have faces");
            if (face == null) return;
            face.cut[FaceDamage.BrowL] = .9f; face.blood[FaceDamage.BrowL] = .8f;
            float sev = FightSim.DoctorSeverity(face, out int spot, out int side);
            Check(sev >= FightSim.DoctorCall && spot == FaceDamage.BrowL && side == -1, $"doctor014: a deep cut over the left eye calls for the doctor (severity {sev:0.00}, spot {spot}, side {side})");
            float clock = sim.clock;
            sim.DebugCallDoctor(1, false);
            bool docSeen = false, docNear = false, docGoneAfter = true; float handGap = 9f;
            Play014(dir, cam, rt, 8.5f, () => sim.phase == FightPhase.Fighting && sim.doctorFor < 0,
                new[] { (.4f, "doctor_time"), (1.4f, "doctor_walkin"), (2.6f, "doctor_close_1"), (4.6f, "doctor_close_2"), (5.7f, "doctor_fighton"), (6.4f, "doctor_back"), (7.4f, "doctor_restart") },
                t =>
                {
                    var doc = dir.DebugDoctor;
                    if (doc == null) return;
                    if (t > 1.2f && t < 5.5f && doc.Shown) docSeen = true;
                    if (t > 6.3f && doc.Shown) docGoneAfter = false;
                    if (t > 4f && t < 4.1f)
                    {
                        var h = dir.DebugView(1).Bone(HumanBodyBones.Head);
                        var a = doc.Bone(HumanBodyBones.LeftHand); var b = doc.Bone(HumanBodyBones.RightHand);
                        if (h != null && a != null && b != null) handGap = Mathf.Min(Vector3.Distance(a.position, h.position), Vector3.Distance(b.position, h.position));
                        docNear = handGap < .2f;
                    }
                });
            Info($"doctor014: in the round: clock {clock:0.0} -> {sim.clock:0.0} s, checks {sim.doctorChecks}, doctor's hand {handGap:0.00} m from the head, phase {sim.phase}");
            Check(Mathf.Abs(sim.clock - clock) < 1f && sim.phase == FightPhase.Fighting && sim.result == null, "doctor014: the clock stops for the check, then FIGHT ON and the round goes on");
            Check(docSeen && docNear, $"doctor014: the doctor comes in and has his hands on the face ({handGap:0.00} m)");
            Check(docGoneAfter, "doctor014: the doctor is gone when the broadcast cuts back");
            Check(dir.DebugVoice.Said.Contains(Announcer.RefTime) && dir.DebugVoice.Said.Contains(Announcer.FightOn), "doctor014: TIME and FIGHT ON are said (lines REF_TIME, ANN_FIGHT_ON)");

            // ---- the doctor has seen enough: TKO by doctor stoppage, no replay, the winner's hand raised on the results
            dir.DebugStartFight(0, 0, 1);
            dir.DebugAttachHud(); hudRef = dir.DebugHud;
            Settle(dir, 2.0f);
            sim = dir.Sim;
            sim.f[1].face.cut[FaceDamage.BrowR] = .95f; sim.f[1].face.blood[FaceDamage.BrowR] = .9f;
            sim.DebugCallDoctor(1, true);
            bool replayed = false;
            Play014(dir, cam, rt, 14f, () => dir.DebugStateName == "Results",
                new[] { (5.6f, "stop_doctor_verdict"), (6.3f, "stop_doctor_waveoff"), (8.2f, "stop_doctor_after") },
                t => replayed |= dir.DebugReplayActive);
            var r = sim.result;
            Info($"doctor014: the stoppage: {r?.method} {r?.detail}, winner {r?.winner}, doctor {r?.doctor}, round {r?.round}, replay {replayed}, state {dir.DebugStateName}");
            Check(r != null && r.method == FightMethod.TKO && r.doctor && r.winner == 0 && r.detail.Contains("DOCTOR"), "doctor014: the doctor's stoppage is a TKO for the other fighter");
            Check(!replayed && dir.DebugStateName == "Results", "doctor014: a doctor stoppage goes to the results without a knockout replay");
            Check(dir.DebugInVerdict, "doctor014: the results begin with the winner's hand raised");
            Play014(dir, cam, rt, 4f, null, new[] { (1.8f, "verdict_doctor"), (3.9f, "stop_doctor_results") });
            Check(dir.DebugRaise > .9f, $"doctor014: the referee raises the winner's hand on the results ({dir.DebugRaise:0.00})");
            RaiseCheck014(dir, "doctor stoppage");

            // ---- in the corner between rounds (FIGHT ON: the stats come after it)
            FightSim.DebugDoctorOdds = 0f;
            try
            {
                dir.DebugStartFight(0, 0, 1);
                dir.DebugAttachHud(); hudRef = dir.DebugHud;
                Settle(dir, 2.0f);
                sim = dir.Sim;
                sim.f[0].face.cut[FaceDamage.BrowR] = .93f; sim.f[0].face.blood[FaceDamage.BrowR] = .7f;
                sim.clock = 2.2f; // inside the last seconds: no check in the round, the doctor comes to the corner at the bell
                bool panelEarly = false; int pics = 0; float faceDot = -9f, waited = -1f, bellAt = -1f;
                // the pictures follow the check: it waits for the fighter to reach his corner and turn round
                var docPics = new[] { (2.9f, "corner_doctor_close"), (4.05f, "corner_doctor_verdict"), (5.4f, "corner_after") };
                Play014(dir, cam, rt, 16f, () => sim.round >= 2 && sim.phase != FightPhase.RoundBreak,
                    new[] { (1.6f, "corner_doctor_in") },
                    t =>
                    {
                        panelEarly |= sim.phase == FightPhase.RoundBreak && sim.doctorTimer < FightSim.DoctorBreakVerdictAt && dir.DebugHud.CurrentScreen == "break";
                        if (bellAt < 0f && sim.phase == FightPhase.RoundBreak) bellAt = t;
                        if (waited < 0f && sim.doctorBetween && !sim.doctorWaiting && sim.doctorFor >= 0) waited = t - bellAt;
                        if (pics < docPics.Length && sim.doctorBetween && !sim.doctorWaiting && sim.doctorTimer >= docPics[pics].Item1)
                        {
                            if (pics == 0)
                            {
                                var head = dir.DebugView(0).Bone(HumanBodyBones.Head);
                                if (head != null) faceDot = Vector3.Dot(CombatGeometry.Flat(cam.transform.position - head.position).normalized, CombatGeometry.Flat(sim.f[0].Forward).normalized);
                            }
                            Shot(cam, rt, docPics[pics].Item2); pics++;
                        }
                    });
                Info($"doctor014: in the corner the check waited {waited:0.0} s for the fighter to get there and turn round; the close-up from {Mathf.Acos(Mathf.Clamp(faceDot, -1f, 1f)) * Mathf.Rad2Deg:0} degrees off his face");
                Check(waited >= 0f && waited <= FightSim.DoctorWaitLongest + .2f && faceDot > .25f, $"doctor014: the corner close-up waits for the fighter to turn round and looks at his face ({faceDot:0.00})");
                Info($"doctor014: in the corner: checks {sim.doctorChecks} ({sim.doctorChecksBetween} between rounds), round {sim.round}, phase {sim.phase}");
                Check(sim.doctorChecksBetween == 1 && sim.doctorChecks == 1 && sim.round == 2 && sim.phase != FightPhase.Over /* the result holds the score cards from round 1 on */, "doctor014: a bad cut late in a round is looked at in the corner at the bell, and round 2 starts after FIGHT ON");
                Check(!panelEarly, "doctor014: the round's stats wait until the doctor is done");
            }
            finally { FightSim.DebugDoctorOdds = 1f; }
            hudRef = null;
        }

        /// <summary>The winner's raised hand: over the head, with the referee's hand at the wrist.</summary>
        static void RaiseCheck014(OctagonFightDirector dir, string what)
        {
            var sim = dir.Sim; var rf = dir.DebugReferee;
            int w = sim.result != null ? sim.result.winner : -1;
            if (w < 0 || rf == null) return;
            var v = dir.DebugView(w);
            var head = v.Bone(HumanBodyBones.Head);
            var hands = new[] { v.Bone(HumanBodyBones.LeftHand), v.Bone(HumanBodyBones.RightHand) };
            // Build 019: the arm he holds (a win pose may throw the other one up too)
            var high = dir.DebugRaiseArm >= 0 ? hands[dir.DebugRaiseArm] : hands.Where(h => h != null).OrderByDescending(h => h.position.y).FirstOrDefault();
            var mine = new[] { rf.Bone(HumanBodyBones.LeftHand), rf.Bone(HumanBodyBones.RightHand) }.Where(h => h != null && high != null).OrderBy(h => Vector3.Distance(h.position, high.position)).FirstOrDefault();
            float over = high != null && head != null ? high.position.y - head.position.y : -9f, grip = mine != null ? Vector3.Distance(mine.position, high.position) : 9f;
            Info($"raise014 ({what}): the winner's hand {over * 100:0} cm over the head, the referee's hand {grip * 100:0} cm from it");
            Check(over > .12f && grip < .2f, $"raise014 ({what}): the winner's hand is held up by the referee");
        }

        /// <summary>"-labMoves stop014": a knockout: the referee comes in and waves it off; on the results he raises the winner's hand.</summary>
        static void Stop014(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            dir.DebugStartFight(0, 0, 1);
            dir.DebugAttachHud(); hudRef = dir.DebugHud;
            var sim = dir.Sim;
            Settle(dir, 1.6f);
            for (int k = 0; k < 90; k++) dir.DebugRender(Frame014);
            Settle(dir, 1f);
            for (int k = 0; k < 130; k++) { sim.Tick(default, default); dir.DebugProcessEvents(); }
            sim.f[1].hp = 1;
            var punch = new FighterCommand { cross = true };
            for (int k = 0; k < 200 && sim.result == null; k++) { sim.Tick(k == 0 ? punch : default, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt); }
            Check(sim.result != null && sim.result.method == FightMethod.KO, "stop014: a knockout");
            if (sim.result == null) return;
            Unfreeze014();
            float closest = 9f, wave = 0f;
            var film = new List<Color32[]>();
            int frames = 0;
            Play014(dir, cam, rt, 30f, () => dir.DebugStateName == "Results", null, t =>
            {
                var rf = dir.DebugReferee;
                if (dir.DebugStateName == "PostFight" && rf != null)
                {
                    closest = Mathf.Min(closest, Flat014(rf.instance.transform.position - sim.f[1].pos).magnitude);
                    var hl = rf.Bone(HumanBodyBones.LeftHand); var hd = rf.Bone(HumanBodyBones.Head);
                    if (hl != null && hd != null && hl.position.y > hd.position.y) wave += Frame014;
                    if (frames++ % 8 == 0 && film.Count < 16) film.Add(ReadScene(cam, rt));
                }
            });
            WriteTiles("stop_ko_film", film, rt.width, rt.height, 4);
            Info($"stop014: after the knockout the referee came within {closest:0.00} m of the beaten fighter and waved it off for {wave:0.0} s (slow motion)");
            Check(closest < 1.5f && wave > .4f, "stop014: the referee comes in to the beaten fighter and waves it off");
            bool verdict = dir.DebugInVerdict;
            Check(verdict, "stop014: the results begin with the verdict, the winner's hand raised before the panel");
            float early = 9f;
            Play014(dir, cam, rt, 2.6f, null, new[] { (.4f, "verdict_ko_0"), (1.3f, "verdict_ko_1"), (2.5f, "verdict_ko_2") },
                    t => { if (t < .6f) early = Mathf.Min(early, dir.DebugRaise > .05f ? t : 9f); });
            Check(early > .5f, "stop014: the line is said before the hand goes up");
            Check(dir.DebugRaise > .9f, $"stop014: the winner's hand raised in the verdict ({dir.DebugRaise:0.00})");
            RaiseCheck014(dir, "knockout, the verdict");
            Play014(dir, cam, rt, 1.6f, null, new[] { (1.5f, "stop_results_raise") });
            Check(!dir.DebugInVerdict && dir.DebugHud.CurrentScreen == "results", $"stop014: then the results panel ({dir.DebugHud.CurrentScreen})");
            RaiseCheck014(dir, "knockout, behind the panel");
            hudRef = null;
        }

        /// <summary>"-labMoves refwatch014": a minute of CPU against CPU: the referee never in front of the fighters, never in their way.</summary>
        static void RefWatch014(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            dir.DebugSeed = 4141;
            dir.DebugStartFight(4, 0, 1);
            dir.DebugSeed = 0;
            var sim = dir.Sim;
            int frames = 0, shown = 0, inFront = 0, blocking = 0, shots = 0;
            float nearest = 9f, walked = 0f; Vector3 last = Vector3.zero; bool have = false;
            var film = new List<Color32[]>();
            Play014(dir, cam, rt, 60f, () => sim.phase == FightPhase.Over, null, t =>
            {
                var rf = dir.DebugReferee;
                if (rf == null || sim.phase != FightPhase.Fighting) return;
                frames++;
                Vector3 at = Flat014(rf.instance.transform.position), mid = Flat014((sim.f[0].pos + sim.f[1].pos) * .5f), eye = cam.transform.position;
                if (have) walked += (at - last).magnitude;
                last = at; have = true;
                if (!rf.Shown) return;
                shown++;
                if (Vector3.Dot(at - mid, Flat014(mid - eye).normalized) < -.3f) inFront++; // clearly on the camera's side, not just beside them
                if (rf.Blocks(eye, sim.f[0].pos + Vector3.up * 1.3f) || rf.Blocks(eye, sim.f[1].pos + Vector3.up * 1.3f)) blocking++;
                nearest = Mathf.Min(nearest, Mathf.Min(Flat014(at - sim.f[0].pos).magnitude, Flat014(at - sim.f[1].pos).magnitude));
                if (frames % 75 == 0 && shots++ < 16) film.Add(ReadScene(cam, rt));
            });
            WriteTiles("refwatch_film", film, rt.width, rt.height, 4);
            Info($"refwatch014: {frames} frames of the round: the referee drawn in {shown}, on the camera's side of them in {inFront}, in the way in {blocking}; " +
                 $"nearest a fighter {nearest:0.00} m; he walked {walked:0.0} m");
            Check(frames > 300 && shown > frames * .85f, $"refwatch014: the referee is in the picture most of the round ({shown}/{frames})");
            Check(blocking == 0, $"refwatch014: never drawn in the camera's way ({blocking} frames)");
            Check(inFront < frames * .04f, $"refwatch014: he keeps to the far side ({inFront} frames on the near side)");
            Check(nearest > .6f, $"refwatch014: he keeps out of the fighters' way ({nearest:0.00} m at the nearest, centre to centre)");
            Check(walked > 3f && walked < frames * Frame014 * 1.6f, $"refwatch014: he moves with the fight, at a walk ({walked:0.0} m)");
        }

        /// <summary>"-labMoves doctorodds014": how often the doctor is called and stops a fight, CPU against CPU over the roster (target: a check in a
        /// few fights in a hundred, a stoppage in one or two).</summary>
        static void DoctorOdds014(CombatData data, int fights)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var ids = data.fighters.Where(f => !f.trainingPartner).Select(f => f.id).ToArray();
            if (ids.Length < 2) ids = data.fighters.Select(f => f.id).ToArray();
            int withCheck = 0, checks = 0, between = 0, stops = 0, cut = 0, finished = 0;
            var methods = new Dictionary<string, int>();
            for (int n = 0; n < fights; n++)
            {
                string a = ids[n % ids.Length], b = ids[(n * 7 + 3) % ids.Length];
                if (a == b) b = ids[(n + 1) % ids.Length];
                var sim = new FightSim(data, new FightConfig { fighterA = a, fighterB = b, seed = 1400 + n * 13, rounds = 3, roundSeconds = data.rules.roundSeconds });
                var ba = new CpuBrain(0, Difficulty.Normal, 1400 + n); var bb = new CpuBrain(1, Difficulty.Normal, 2400 + n);
                for (int t = 0; t < 40000 && sim.phase != FightPhase.Over; t++)
                {
                    var ca = ba.Finalize(ba.Think(sim)); var cb = bb.Finalize(bb.Think(sim));
                    sim.Tick(ca, cb);
                    ba.PostTick(sim); bb.PostTick(sim);
                    sim.events.Clear();
                }
                if (sim.result == null) continue;
                finished++;
                string key = sim.result.doctor ? "DOCTOR" : sim.result.method.ToString();
                methods[key] = methods.TryGetValue(key, out int c) ? c + 1 : 1;
                checks += sim.doctorChecks; between += sim.doctorChecksBetween;
                if (sim.doctorChecks > 0) withCheck++;
                if (sim.result.doctor) stops++;
                if (sim.f[0].face != null && sim.f[0].face.cutsOpened + sim.f[1].face.cutsOpened > 0) cut++;
            }
            float per = 100f / Mathf.Max(1, finished);
            Info($"doctorodds014: {finished} fights in {watch.Elapsed.TotalSeconds:0} s: a cut in {cut * per:0.0}%, a doctor's check in {withCheck * per:0.0}% ({checks} checks, {between} in the corner), " +
                 $"stopped by the doctor {stops * per:0.0}%; endings {string.Join(", ", methods.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value * per:0}%"))}");
            Check(withCheck * per >= 1f && withCheck * per <= 10f, $"doctorodds014: the doctor is called in a few fights in a hundred ({withCheck * per:0.0}%)");
            Check(stops * per >= .3f && stops * per <= 4f, $"doctorodds014: the doctor stops one or two fights in a hundred ({stops * per:0.0}%)");
        }

        /// <summary>"-labMoves faceprobe014": the face-off in each standing clip at a few gaps: how close their heads come before their bodies meet.</summary>
        static void FaceProbe014(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var shots = new List<Color32[]>();
            var lines = new List<string>();
            try
            {
                foreach (var clip in new[] { "Breathing_Idle", "Standing", "Boxing", "Mma_Idle" })
                {
                    float bestGap = -1f, bestHeads = 9f;
                    foreach (var gap in new[] { .60f, .50f, .44f, .40f, .36f })
                    {
                        OctagonFightDirector.DebugFaceOffClip = clip; OctagonFightDirector.DebugFaceOffGap = gap;
                        dir.DebugStartFight(0, 0, 1, true);
                        dir.DebugFaceOffAt(0f, Frame014);
                        Unfreeze014();
                        for (int k = 0; k < 20; k++) dir.DebugPlayFrame(Frame014);
                        var h0 = dir.DebugView(0).Bone(HumanBodyBones.Head); var h1 = dir.DebugView(1).Bone(HumanBodyBones.Head);
                        float heads = h0 != null && h1 != null ? Vector3.Distance(h0.position, h1.position) : 9f;
                        var (over, where) = Overlap012(dir);
                        lines.Add($"{clip} at {gap:0.00}: heads {heads:0.00} m apart, through each other {over * 100:0.0} cm ({where})");
                        if (over < .03f && heads < bestHeads) { bestHeads = heads; bestGap = gap; }
                        if (Mathf.Abs(gap - .44f) < .001f || Mathf.Abs(gap - .36f) < .001f) shots.Add(ReadScene(cam, rt));
                    }
                    Info($"faceprobe014: {clip}: the closest without touching is {bestGap:0.00} m, heads {bestHeads:0.00} m apart");
                }
            }
            finally { OctagonFightDirector.DebugFaceOffClip = null; OctagonFightDirector.DebugFaceOffGap = 0f; }
            foreach (var l in lines) Info("faceprobe014: " + l);
            WriteTiles("faceprobe", shots, rt.width, rt.height, 2);
        }

        /// <summary>"-labMoves reel014": a whole fight between two CPU brains (fast, without pictures), the moments it kept, HIGHLIGHTS on the
        /// results, the reel played to its end (a tap goes on to the next moment) and back to the results, and the reel written to a
        /// file and read back as it was.</summary>
        static void Reel014(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            dir.DebugStartFight(0, 0, 1);
            dir.DebugAttachHud(); hudRef = dir.DebugHud;
            var sim = dir.Sim;
            var ba = new CpuBrain(0, Difficulty.Hard, 9014); var bb = new CpuBrain(1, Difficulty.Hard, 9015);
            int ticks = 0;
            while (sim.phase != FightPhase.Over && ticks < 60 * 60 * 8)
            {
                var ca = ba.Finalize(ba.Think(sim)); var cb = bb.Finalize(bb.Think(sim));
                dir.DebugTickRecord(ca, cb);
                ba.PostTick(sim); bb.PostTick(sim);
                ticks++;
            }
            for (int i = 0; i < 160; i++) dir.DebugTickRecord(default, default); // the seconds the game records after the end
            var r = sim.result;
            Info($"reel014: {ticks / 60f:0} s of fight, {r?.detail} in round {r?.round}");
            var reel = dir.DebugReel;
            Check(reel != null && reel.moments.Count >= 3, $"reel014: the fight kept its moments ({reel?.moments.Count ?? 0})");
            if (reel == null || reel.moments.Count == 0) return;
            foreach (var m in reel.moments)
                Info($"reel014: {m.kind,-9} {m.Line}  score {m.score}  {m.Frames} frames, the moment at {m.hit}{(m.hasBlow ? ", with its blow" : "")}");
            var play = OctagonFightDirector.PickMoments(reel);
            float secs = play.Sum(m => m.Seconds);
            Info($"reel014: the reel plays {play.Count} of them, {secs:0.0} s: {string.Join(", ", play.Select(m => m.kind))}");
            bool finished = r != null && (r.method == FightMethod.KO || r.method == FightMethod.TKO || r.method == FightMethod.Submission) && !r.doctor;
            if (finished) Check(play.Count > 0 && play[play.Count - 1].finish, "reel014: a finish is in the reel, last");
            bool ordered = true;
            for (int i = 1; i < play.Count; i++) if (!play[i].finish && play[i].at < play[i - 1].at) ordered = false;
            Check(ordered, "reel014: the moments play in the order they happened");
            Check(play.Count >= 2 && secs > 12f && secs < 36f, $"reel014: 20 to 30 seconds of it ({secs:0.0} s)");
            Check(reel.moments.All(m => m.hit >= 0 && m.hit < m.Frames && m.a.All(x => x != null) && m.b.All(x => x != null)), "reel014: every moment has all its frames and its moment inside them");

            // the results: HIGHLIGHTS, then the reel to its end
            int shown = dir.DebugResultsShown;
            dir.DebugShowResults(); shown = dir.DebugResultsShown;
            Check(dir.DebugHud.ResultReelShown, "reel014: HIGHLIGHTS is on the results");
            dir.DebugHudAction("highlights");
            Check(dir.DebugInReel && dir.DebugStateName == "Replay" && dir.DebugHud.ReplayTag == "HIGHLIGHTS",
                  $"reel014: it plays ({dir.DebugStateName}, tag {dir.DebugHud.ReplayTag}, {dir.DebugHud.ReplayLine})");
            var marks = new List<(float, string)>();
            for (int i = 0; i < 8; i++) marks.Add((.9f + i * 3.4f, $"reel_{i}"));
            int seen = 0, last = -1; bool stalled = false; float t = 0f, sinceMove = 0f;
            int m0 = 0;
            while (dir.DebugInReel && t < 60f)
            {
                dir.DebugPlayFrame(Frame014); t += Frame014; Unfreeze014();
                if (dir.DebugReelIndex != last) { last = dir.DebugReelIndex; if (last < play.Count) seen++; sinceMove = 0f; } // (past the last one: the reel has ended) else sinceMove += Frame014;
                if (sinceMove > 12f) stalled = true;
                while (m0 < marks.Count && t >= marks[m0].Item1) { Shot(cam, rt, marks[m0].Item2); m0++; }
            }
            Info($"reel014: played {seen} moments in {t:0.0} s");
            Check(!dir.DebugInReel && seen == play.Count && !stalled, $"reel014: it plays every moment and ends ({seen} of {play.Count}, {t:0.0} s)");
            Check(dir.DebugStateName == "Results" && dir.DebugHud.CurrentScreen == "results" && dir.DebugResultsShown == shown,
                  $"reel014: then the results again, as they were ({dir.DebugStateName}, {dir.DebugHud.CurrentScreen}, shown {dir.DebugResultsShown - shown} more times)");
            // a tap goes on to the next moment
            dir.DebugHudAction("highlights");
            for (int i = 0; i < 30; i++) { dir.DebugPlayFrame(Frame014); Unfreeze014(); }
            int before = dir.DebugReelIndex;
            dir.DebugHud.Touch = new TouchState { tap = true };
            dir.DebugPlayFrame(Frame014);
            dir.DebugHud.Touch = default;
            Check(dir.DebugReelIndex == before + 1 || !dir.DebugInReel, $"reel014: a tap goes on to the next moment ({before} -> {dir.DebugReelIndex})");
            while (dir.DebugInReel) { dir.DebugHud.Touch = new TouchState { tap = true }; dir.DebugPlayFrame(Frame014); dir.DebugHud.Touch = default; for (int i = 0; i < 20; i++) dir.DebugPlayFrame(Frame014); }

            // kept: to a file and back
            string path = Path.Combine(OutDir, "reel014.reel");
            var keep = new HighlightReel { a = reel.a, b = reel.b, title = reel.title };
            keep.moments.AddRange(play);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            keep.Save(path);
            long bytes = new FileInfo(path).Length;
            var back = HighlightReel.Load(path, dir.Data, sim.f[0].def, sim.f[1].def);
            sw.Stop();
            int frames = keep.moments.Sum(m => m.Frames), same = 0, compared = 0;
            if (back != null && back.moments.Count == keep.moments.Count)
                for (int i = 0; i < keep.moments.Count; i++)
                {
                    var x = keep.moments[i]; var y = back.moments[i];
                    if (x.Frames != y.Frames || x.hit != y.hit || x.title != y.title) continue;
                    for (int k = 0; k < x.Frames; k += 7)
                    {
                        compared++;
                        var p = x.a[k]; var q = y.a[k]; var p2 = x.b[k]; var q2 = y.b[k];
                        bool ok = p.pos == q.pos && p.yaw == q.yaw && p.mode == q.mode && p.modeTime == q.modeTime && (p.move?.id == q.move?.id)
                                  && p2.pos == q2.pos && p2.hp == q2.hp && (x.ground[k] == null) == (y.ground[k] == null)
                                  && (x.ground[k] == null || x.ground[k].position == y.ground[k].position && x.ground[k].mid == y.ground[k].mid)
                                  && (p.face == null || q.face != null && p.face.cut[0] == q.face.cut[0] && p.face.zone[1] == q.face.zone[1]);
                        if (ok) same++;
                    }
                }
            Info($"reel014: kept {keep.moments.Count} moments, {frames} frames in {bytes / 1024f:0} KB ({bytes / Mathf.Max(1, frames):0} bytes a frame), written and read in {sw.ElapsedMilliseconds} ms");
            Check(back != null && back.moments.Count == keep.moments.Count && compared > 0 && same == compared,
                  $"reel014: the kept reel reads back as it was ({same} of {compared} frames the same)");
            Check(bytes < 2 * 1024 * 1024, $"reel014: a kept reel is small ({bytes / 1024f:0} KB)");
            hudRef = null;
        }

        /// <summary>The Build 014 labs ("-labMoves officials014,faceoff014,doctor014,stop014,refwatch014,doctorodds014,faceprobe014,reel014").</summary>
        // ------------------------------------------------------------------ Build 014: SHARE makes its own clip and poster

        /// <summary>The tests' video writer: does what it is asked, keeps a few frames to look at and counts the rest.</summary>
        sealed class FakeWriter014 : KoClip.IWriter
        {
            public bool available = true, failBegin, answerAtOnce = true;
            public int failAt = -1, begins, frames, finishes, cancels, w, h, fps;
            public string path = "";
            public readonly HashSet<int> keep = new HashSet<int>();
            public readonly Dictionary<int, byte[]> kept = new Dictionary<int, byte[]>();
            public bool Available => available;
            public string Error { get; set; } = "";
            public bool Begin(string p, int width, int height, int f)
            {
                begins++; path = p; w = width; h = height; fps = f; frames = 0; kept.Clear();
                if (failBegin) { Error = "No video encoder"; return false; }
                File.WriteAllText(p, "clip"); // the file the phone would write
                return true;
            }
            public bool Frame(byte[] px)
            {
                if (failAt >= 0 && frames >= failAt) { Error = "Disk full"; return false; }
                if (px == null || px.Length != w * h * 4) { Error = "A frame of the wrong size"; return false; }
                if (keep.Contains(frames)) kept[frames] = (byte[])px.Clone();
                frames++;
                return true;
            }
            public void Finish(string answerTo) { finishes++; if (answerAtOnce) KoClip.Answer("OnClipWritten", ""); }
            public void Cancel() => cancels++;
        }

        /// <summary>The tests' share sheet: notes what it was given; the test answers for the phone.</summary>
        sealed class FakeSharer014 : KoClip.ISharer
        {
            public bool available = true;
            public int shares;
            public string[] paths = new string[0];
            public string title = "";
            public bool Available => available;
            public void Share(string[] p, string t, string answerTo) { shares++; paths = p; title = t; }
        }

        static int BigEndian014(byte[] b, int at) => b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3];

        static void SavePicture014(byte[] rgba, int w, int h, string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.LoadRawTextureData(rgba); tex.Apply(false);
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        /// <summary>"-labMoves share014" (and share011, which it replaced): SHARE after a finish makes the vertical clip and the KO poster
        /// itself, with the tests' writer and share sheet standing in for the phone's: offered after a KO, a TKO or a submission, not after
        /// a decision, a doctor stoppage or in training; the whole replay filmed upright with both fighters in the frame and the titles over
        /// it; the poster; the share sheet with both over the results, which are not put up twice; and every way it can go wrong.</summary>
        static void ShareLab014(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var writer = new FakeWriter014();
            var sharer = new FakeSharer014();
            KoClip.TestWriter = null; KoClip.TestSharer = null;
            Check(!KoClip.Supported, "share014: the editor has no video writer of its own (SHARE is the phone's)");
            {
                var ios = UnityEditor.AssetImporter.GetAtPath("Assets/TBC/Octagon/Plugins/iOS/OctagonShare.mm") as UnityEditor.PluginImporter;
                string fw = ios != null ? ios.GetPlatformData(UnityEditor.BuildTarget.iOS, "FrameworkDependencies") ?? "" : "";
                Check(ios != null && ios.GetCompatibleWithPlatform(UnityEditor.BuildTarget.iOS) && !ios.GetCompatibleWithPlatform(UnityEditor.BuildTarget.Android)
                      && !ios.GetCompatibleWithEditor() && !ios.GetCompatibleWithAnyPlatform() && fw.Contains("AVFoundation") && fw.Contains("CoreMedia")
                      && fw.Contains("CoreVideo") && !fw.Contains("ReplayKit"),
                      $"share014: the iPhone's writer is for the iPhone alone and links AVFoundation, CoreMedia and CoreVideo, not ReplayKit (\"{fw}\")");
                const string lib = "Assets/TBC/Octagon/Plugins/Android/OctagonShare.androidlib";
                var droid = UnityEditor.AssetImporter.GetAtPath(lib) as UnityEditor.PluginImporter;
                Check(droid != null && droid.GetCompatibleWithPlatform(UnityEditor.BuildTarget.Android) && !droid.GetCompatibleWithPlatform(UnityEditor.BuildTarget.iOS)
                      && !droid.GetCompatibleWithEditor(), $"share014: the Android library is for Android alone ({(droid != null ? "found" : "not imported as a plugin")})");
                string man = File.Exists(lib + "/src/main/AndroidManifest.xml") ? File.ReadAllText(lib + "/src/main/AndroidManifest.xml") : "";
                Check(man.Contains("com.tbc.octagon.OctagonShareProvider") && man.Contains("android:exported=\"false\"") && man.Contains("android:grantUriPermissions=\"true\"")
                      && man.Contains("${applicationId}.octagonshare"), "share014: Android's provider is private: it lends a file only when the share sheet grants it");
                string gradle = File.Exists(lib + "/build.gradle") ? File.ReadAllText(lib + "/build.gradle") : "";
                Check(gradle.Contains("com.android.library") && gradle.Contains("namespace") && gradle.Contains("consumerProguardFiles"), "share014: the Android library builds as one of unityLibrary's, and keeps its classes in a minified build");
            }
            {
                // the iPhone build's Info.plist gets the line iOS needs before Save to Photos (once, and only for an iPhone build)
                const string plist = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<plist version=\"1.0\">\n<dict>\n\t<key>CFBundleName</key>\n\t<string>Octagon Clash</string>\n</dict>\n</plist>\n";
                string export = "Temp/OctagonPlist014", path = Path.Combine(export, "Info.plist");
                Directory.CreateDirectory(export);
                File.WriteAllText(path, plist);
                OctagonIosBuild.OnPostprocessBuild(UnityEditor.BuildTarget.Android, export);
                bool androidLeft = File.ReadAllText(path) == plist;
                OctagonIosBuild.OnPostprocessBuild(UnityEditor.BuildTarget.iOS, export);
                string once = File.ReadAllText(path);
                OctagonIosBuild.OnPostprocessBuild(UnityEditor.BuildTarget.iOS, export);
                bool twiceSame = File.ReadAllText(path) == once;
                Check(androidLeft && twiceSame && once.Contains("<key>" + OctagonIosBuild.PhotosKey + "</key>") && once.Contains(OctagonIosBuild.PhotosWhy),
                      $"share014: an iPhone build's Info.plist says why the game saves to Photos, once (another platform's left alone: {androidLeft})");
            }
            {
                // a frame goes to the phones the right way up: RGBA with the bottom row first in, BGRA (iOS) and I420 (Android) top row first out
                const int w = 4, h = 2;
                var src = new byte[w * h * 4];
                for (int x = 0; x < w; x++) { int b = x * 4, t = (w + x) * 4; src[b] = 255; src[b + 3] = 255; src[t + 2] = 255; src[t + 3] = 255; } // bottom red, top blue
                var bgra = new byte[w * h * 4];
                KoClip.ToBgraTopDown(src, bgra, w, h);
                bool bgraOk = bgra[0] == 255 && bgra[1] == 0 && bgra[2] == 0 && bgra[w * 4] == 0 && bgra[w * 4 + 2] == 255;
                var yuv = new sbyte[w * h * 3 / 2];
                KoClip.ToI420TopDown(src, yuv, w, h);
                byte y0 = (byte)yuv[0], y1 = (byte)yuv[w];
                Check(bgraOk && y0 == 41 && y1 == 82, $"share014: a frame goes to the iPhone's writer as BGRA and to Android's as I420, the top row first (Y {y0} over {y1})");
            }

            bool noVerdict = OctagonFightDirector.DebugNoVerdict;
            try
            {
                OctagonFightDirector.DebugNoVerdict = true; // the results at once (the verdict has its own lab)
                KoClip.TestWriter = writer; KoClip.TestSharer = sharer;
                dir.DebugStartFight(0, 0, 1);
                dir.DebugAttachHud(); hudRef = dir.DebugHud;
                var sim = dir.Sim;
                Settle(dir, 1f);
                for (int k = 0; k < 130; k++) dir.DebugTickRecord(default, default);
                sim.f[1].hp = 1;
                var punch = new FighterCommand { cross = true };
                for (int k = 0; k < 200 && sim.result == null; k++) { dir.DebugTickRecord(k == 0 ? punch : default, default); dir.DebugRender(FightSim.Dt); }
                if (sim.result == null) { Fail("share014: no knockout"); return; }
                for (int k = 0; k < 900 && dir.DebugPostFight(1f / 30); k++) { }
                for (int k = 0; k < 3000 && dir.DebugStepReplay(1f / 30); k++) { }
                for (int k = 0; k < 10; k++) dir.DebugShareStep(1f / 30);
                var hud = dir.DebugHud;
                Check(dir.DebugStateName == "Results" && hud.ResultShareShown && dir.DebugShareLabel == "SHARE KO",
                      $"share014: after a knockout the results offer SHARE KO (state {dir.DebugStateName}, label {dir.DebugShareLabel ?? "none"})");
                int shown = dir.DebugResultsShown;

                // what is offered when
                var r = sim.result;
                var method = r.method;
                r.method = FightMethod.Submission; string sub = dir.DebugShareLabel;
                r.method = FightMethod.TKO; string tko = dir.DebugShareLabel;
                r.doctor = true; string doc = dir.DebugShareLabel; r.doctor = false;
                r.method = FightMethod.Decision; string dec = dir.DebugShareLabel;
                r.method = method;
                writer.available = false; string none = dir.DebugShareLabel; writer.available = true;
                Check(sub == "SHARE SUB" && tko == "SHARE TKO" && doc == null && dec == null && none == null,
                      $"share014: SHARE SUB after a tap-out, SHARE TKO after a stoppage; nothing after a decision ({dec ?? "none"}), a doctor stoppage ({doc ?? "none"}) or where the phone can't make a video ({none ?? "none"})");

                // the clip: the replay of the finish, filmed upright
                dir.DebugShare();
                Unfreeze014(); // (batch mode skins each mesh once unless told otherwise)
                int total = dir.DebugClipTotal;
                Check(dir.DebugStateName == "Replay" && dir.DebugSharing && KoClip.State == KoClip.Phase.Writing && hud.ReplayTag == "SHARE"
                      && writer.begins == 1 && writer.w == 720 && writer.h == 1280 && writer.fps == 30 && writer.path.EndsWith(".mp4"),
                      $"share014: SHARE starts the clip at 720 by 1280, 30 a second, and replays the finish (state {dir.DebugStateName}, clip {KoClip.State}, tag {hud.ReplayTag})");
                foreach (float f in new[] { .06f, .2f, .42f, .6f, .8f, .96f }) writer.keep.Add(Mathf.FloorToInt(total * f));
                int steps = 0, outside = 0, looked = 0; float worstX = 0f, worstY = 0f;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (dir.DebugStateName == "Replay" && steps++ < 4000)
                {
                    dir.DebugShareStep(1f / 30);
                    var art = dir.DebugShareArt;
                    if (art != null && steps % 6 == 0)
                    {
                        looked++;
                        foreach (var p in dir.DebugSharePoints)
                        {
                            var v = art.Lens.WorldToViewportPoint(p);
                            float ax = Mathf.Abs(v.x - .5f) * 2f, ay = Mathf.Abs(v.y - .5f) * 2f;
                            worstX = Mathf.Max(worstX, ax); worstY = Mathf.Max(worstY, ay);
                            if (v.z <= 0f || ax > .96f || ay > .8f) outside++;
                        }
                    }
                    if (steps == 40) { Unfreeze014(); Shot(cam, rt, "share014_making"); }
                }
                Info($"share014: {writer.frames} frames ({writer.frames / 30f:0.0} s of clip; {total} expected), made in {watch.Elapsed.TotalSeconds:0.0} s here; " +
                     $"the fighters in the frame: {worstX:0.00} of the way out across at worst, {worstY:0.00} up or down, {outside} points out in {looked} looks");
                Check(writer.frames == total && writer.frames >= 150, $"share014: the whole replay of the finish is in the clip ({writer.frames} of {total} frames)");
                Check(outside == 0 && looked > 10, $"share014: both fighters stay in the upright frame, head to feet ({outside} points out)");
                foreach (var kv in writer.kept.OrderBy(k => k.Key)) SavePicture014(kv.Value, writer.w, writer.h, $"share014_clip_{kv.Key:000}");
                {
                    // the titles are on every frame: the top band has the white of the title, the bottom one the winner's name
                    int titled = 0;
                    foreach (var px in writer.kept.Values)
                    {
                        int top = 0, bottom = 0;
                        for (int y = 0; y < 1280; y++)
                        {
                            bool inTop = y > 1280 - 160, inBottom = y > 230 && y < 330;
                            if (!inTop && !inBottom) continue;
                            for (int x = 0; x < 720; x++)
                            {
                                int i = (y * 720 + x) * 4;
                                if (px[i] > 235 && px[i + 1] > 235 && px[i + 2] > 235) { if (inTop) top++; else bottom++; }
                            }
                        }
                        if (top > 1500 && bottom > 1000) titled++;
                    }
                    Check(writer.kept.Count >= 4 && titled == writer.kept.Count, $"share014: the titles are over the frames ({titled} of {writer.kept.Count})");
                }
                Check(dir.DebugStateName == "Results" && KoClip.State == KoClip.Phase.Written && writer.finishes == 1 && dir.DebugShareArt == null,
                      $"share014: at the end of the replay the clip is finished and the results come back (state {dir.DebugStateName}, clip {KoClip.State})");
                Check(dir.DebugResultsShown == shown, $"share014: the results are not put up again, so a career fight counts once ({dir.DebugResultsShown - shown} more)");

                // the poster
                string poster = dir.DebugPosterPath;
                byte[] png = dir.DebugPosterMade && File.Exists(poster) ? File.ReadAllBytes(poster) : new byte[0];
                int pw = png.Length > 24 ? BigEndian014(png, 16) : 0, ph = png.Length > 24 ? BigEndian014(png, 20) : 0;
                if (png.Length > 0) File.Copy(poster, Path.Combine(OutDir, "share014_poster.png"), true);
                Info($"share014: the poster {pw} x {ph}, {png.Length / 1024} KB");
                Check(pw == 1080 && ph == 1920 && png.Length > 150 * 1024, $"share014: a KO poster is made, 1080 by 1920 ({pw} x {ph})");

                // the share sheet: the clip and the poster
                dir.DebugShareStep(1f / 30);
                Check(sharer.shares == 1 && sharer.paths.Length == 2 && sharer.paths[0] == writer.path && sharer.paths[1] == poster && KoClip.State == KoClip.Phase.Sheet,
                      $"share014: the share sheet comes up with the clip and the poster ({sharer.shares} times, {string.Join(", ", sharer.paths.Select(Path.GetFileName))})");
                KoClip.Answer("OnClipShared", "shared");
                dir.DebugShareStep(1f / 30);
                Check(KoClip.State == KoClip.Phase.Idle && KoClip.Shared && hud.ResultNote == "CLIP SHARED", $"share014: shared, the results say so (\"{hud.ResultNote}\")");
                Check(hud.ResultShareShown, "share014: SHARE stays for another go");
                // the game's next frames behind the results: a cut from the replay's last camera (the overhead pass) back to the broadcast view
                float downWas = -cam.transform.forward.y;
                for (int k = 0; k < 3; k++) dir.DebugPlayFrame(1f / 30);
                float downNow = -cam.transform.forward.y;
                Check(downNow < .6f, $"share014: behind the results the camera is back on the broadcast view, not overhead (looking down {downWas:0.00} at the end of the replay, {downNow:0.00} now)");
                Shot(cam, rt, "share014_results");
                // Android only says its sheet opened
                dir.DebugShare();
                while (dir.DebugStateName == "Replay" && steps++ < 9000) dir.DebugShareStep(1f / 30);
                dir.DebugShareStep(1f / 30);
                KoClip.Answer("OnClipShared", "opened");
                dir.DebugShareStep(1f / 30);
                Check(KoClip.State == KoClip.Phase.Idle && sharer.shares == 2 && hud.ResultNote == "", $"share014: Android's sheet opened and closed: no line (\"{hud.ResultNote}\")");

                // the phone can't start a video
                writer.failBegin = true;
                dir.DebugShare();
                Check(dir.DebugStateName == "Results" && hud.ResultNote.StartsWith("COULDN'T MAKE THE CLIP") && KoClip.State == KoClip.Phase.Idle && !dir.DebugSharing && dir.DebugShareArt == null,
                      $"share014: a phone that can't start a video says so on the results (state {dir.DebugStateName}, \"{hud.ResultNote}\")");
                writer.failBegin = false;
                // the clip breaks off halfway
                writer.failAt = 30;
                dir.DebugShare();
                string brokenPath = writer.path;
                for (int k = 0; k < 60 && dir.DebugStateName == "Replay"; k++) dir.DebugShareStep(1f / 30);
                Check(dir.DebugStateName == "Results" && hud.ResultNote.Contains("DISK FULL") && KoClip.State == KoClip.Phase.Idle && !File.Exists(brokenPath) && dir.DebugShareArt == null,
                      $"share014: a clip that breaks off goes back to the results with why, and leaves no file (state {dir.DebugStateName}, \"{hud.ResultNote}\")");
                writer.failAt = -1;
                // the phone never finishes the file
                writer.answerAtOnce = false;
                int sharesBefore = sharer.shares;
                dir.DebugShare();
                while (dir.DebugStateName == "Replay" && steps++ < 20000) dir.DebugShareStep(1f / 30);
                bool finishing = KoClip.State == KoClip.Phase.Finishing && hud.ResultNote.StartsWith("FINISHING");
                for (int k = 0; k < 30 * 21 && KoClip.State == KoClip.Phase.Finishing; k++) dir.DebugShareStep(1f / 30);
                Check(finishing && KoClip.State == KoClip.Phase.Idle && hud.ResultNote.Contains("TOOK TOO LONG"),
                      $"share014: while the phone finishes the file the results say so, and it gives up after a while (\"{hud.ResultNote}\")");
                // the next clip: a late answer about the one given up on is not taken for it; then the phone fails to finish this one
                dir.DebugShare();
                KoClip.Answer("OnClipFailed", "LATE"); KoClip.Answer("OnClipWritten", "");
                bool lateIgnored = KoClip.State == KoClip.Phase.Writing && dir.DebugSharing;
                while (dir.DebugStateName == "Replay" && steps++ < 25000) dir.DebugShareStep(1f / 30);
                bool wasFinishing = KoClip.State == KoClip.Phase.Finishing;
                KoClip.Answer("OnClipFailed", "No space left");
                dir.DebugShareStep(1f / 30);
                Check(lateIgnored, $"share014: a late answer about a clip given up on is not taken for the next one's (clip {(lateIgnored ? "Writing" : KoClip.State.ToString())})");
                Check(wasFinishing && KoClip.State == KoClip.Phase.Idle && hud.ResultNote.Contains("NO SPACE LEFT") && sharer.shares == sharesBefore,
                      $"share014: a file the phone can't finish says why on the results, with no share sheet (\"{hud.ResultNote}\", clip {KoClip.State})");
                // a new fight drops a clip still being finished (its sheet would come up over the next fight)
                dir.DebugShare();
                while (dir.DebugStateName == "Replay" && steps++ < 30000) dir.DebugShareStep(1f / 30);
                int sheets = sharer.shares;
                dir.DebugStartFight(0, 0, 1);
                KoClip.Answer("OnClipWritten", "");
                Check(KoClip.State == KoClip.Phase.Idle && sharer.shares == sheets, $"share014: a new fight drops the last one's clip (clip {KoClip.State})");
                writer.answerAtOnce = true;

                // training: no SHARE
                dir.DebugStartFight(1, 0, 1);
                sim = dir.Sim;
                Check(sim.config.training, "share014: mode 1 is training");
                sim.result = new FightResult { method = FightMethod.KO, winner = 0 };
                sim.phase = FightPhase.Over;
                dir.DebugTickRecord(default, default);
                Check(dir.DebugShareLabel == null, "share014: no SHARE in training");
            }
            finally
            {
                OctagonFightDirector.DebugNoVerdict = noVerdict;
                KoClip.Cancel(); KoClip.Acknowledge();
                KoClip.TestWriter = null; KoClip.TestSharer = null;
            }
        }

        // ------------------------------------------------------------------ Build 014: the announcer and the referee

        /// <summary>"-labMoves voice014": every line the game can say is in Docs/Announcer-Script.md, with every fighter's name; on a fight
        /// night the lines are asked for at their moments (the walkout, the face-off, the round, the bell, the finish, the verdict; each
        /// event of the fight; ten seconds; a fighter badly hurt); recordings (stand-ins here) are played, names follow their lines, the
        /// calls over the action never talk over each other, and the mute button silences everything.</summary>
        static void Voice014(OctagonFightDirector dir)
        {
            // the script
            const string scriptPath = "Docs/Announcer-Script.md";
            string script = File.Exists(scriptPath) ? File.ReadAllText(scriptPath) : "";
            var missing = Announcer.AllLines().Where(id => !script.Contains("`" + id + "`")).ToList();
            var names = dir.Data.fighters.Select(f => Announcer.Name(f)).Where(n => n != null).ToList();
            var noName = names.Where(n => !script.Contains("`" + n + "`")).ToList();
            Info($"voice014: {Announcer.AllLines().Count()} lines and {names.Count} names; the script is {script.Length / 1024} KB");
            Check(script.Length > 0, "voice014: the script is in the project (" + scriptPath + ")");
            Check(missing.Count == 0, "voice014: every line the game can say is in the script" + (missing.Count > 0 ? " (missing " + string.Join(", ", missing) + ")" : ""));
            Check(noName.Count == 0, "voice014: every fighter's name is in the script" + (noName.Count > 0 ? " (missing " + string.Join(", ", noName) + ")" : ""));

            bool noVerdict = OctagonFightDirector.DebugNoVerdict;
            try
            {
                // a fight night: the walkout, the face-off, the first round and a knockout, the verdict
                OctagonFightDirector.DebugNoVerdict = false;
                var voice = dir.DebugVoice;
                var said = voice.Said;
                said.Clear();
                dir.DebugStartFight(0, 0, 1, true);
                float t = 0f;
                while (dir.DebugStateName == "Walkout" && t < 40f) { dir.DebugPlayFrame(Frame014); t += Frame014; }
                var sim = dir.Sim;
                for (int k = 0; k < 900 && sim.phase != FightPhase.Fighting && dir.DebugStateName == "Fight"; k++) dir.DebugPlayFrame(Frame014);
                Info("voice014: the walkout and the bell: " + string.Join(", ", said));
                int open = said.FindIndex(s => s == Announcer.MainEvent || s == Announcer.TitleFight), red = said.IndexOf(Announcer.IntroRed),
                    blue = said.IndexOf(Announcer.IntroBlue), rules = said.IndexOf(Announcer.RefInstructions), round = said.IndexOf("ROUND_1"), fight = said.IndexOf(Announcer.RefFight);
                Check(open >= 0 && red > open && blue > red, $"voice014: the walkout calls the main event, the red corner, then the blue corner ({open}, {red}, {blue})");
                Check(rules > blue && round > rules && fight > round, $"voice014: then the referee's instructions, the round and the referee's \"fight\" ({rules}, {round}, {fight})");
                // (a fight from the middle of the cage, as the share lab's)
                dir.DebugStartFight(0, 0, 1);
                sim = dir.Sim;
                Settle(dir, 1f);
                for (int k = 0; k < 130; k++) dir.DebugTickRecord(default, default);
                said.Clear();
                sim.f[1].hp = 1;
                var punch = new FighterCommand { cross = true };
                for (int k = 0; k < 240 && sim.result == null; k++) { dir.DebugTickRecord(k % 40 == 0 ? punch : default, default); dir.DebugRender(FightSim.Dt); }
                bool ko = sim.result != null && sim.result.method == FightMethod.KO;
                Check(ko && (said.Contains(Announcer.KO) || said.Contains(Announcer.FlashKO)), $"voice014: a knockout is called ({string.Join(", ", said)})");
                said.Clear();
                for (int k = 0; k < 900 && dir.DebugPostFight(1f / 30); k++) { }
                for (int k = 0; k < 3000 && dir.DebugStepReplay(1f / 30); k++) { }
                Check(said.Contains(Announcer.WinnerKO) && dir.DebugInVerdict, $"voice014: the verdict names the winner by knockout ({string.Join(", ", said)})");

                // every event of the fight
                dir.DebugStartFight(0, 0, 1);
                sim = dir.Sim;
                var events = new (FightEventType type, int who, string text, string line)[]
                {
                    (FightEventType.Knockdown, 0, "KNOCKDOWN!", Announcer.Knockdown),
                    (FightEventType.TakedownLanded, 1, "TAKEDOWN!", Announcer.Takedown),
                    (FightEventType.SubAttempt, 0, "REAR-NAKED CHOKE", Announcer.SubAttempt),
                    (FightEventType.SubEscape, 1, "ESCAPED THE REAR-NAKED CHOKE", Announcer.Escape),
                    (FightEventType.SubTap, 0, "TAP!", Announcer.Tap),
                    (FightEventType.TKO, 0, "REFEREE STOPPAGE!", Announcer.RefStop),
                    (FightEventType.Callout, -1, "FIGHT!", Announcer.RefFight),
                    (FightEventType.RoundEnd, -1, "END OF ROUND 1", Announcer.EndOfRound),
                    (FightEventType.FightEnd, -1, "DRAW", Announcer.Draw),
                };
                var wrong = new List<string>();
                foreach (var e in events)
                {
                    said.Clear();
                    dir.DebugVoiceEvent(e.type, e.who, e.text);
                    if (said.Count == 0 || said[0] != e.line) wrong.Add($"{e.type}: {(said.Count > 0 ? said[0] : "nothing")}");
                }
                said.Clear(); dir.DebugVoiceEvent(FightEventType.Callout, 0, "COUNTER!"); dir.DebugVoiceEvent(FightEventType.FightEnd, 0, "WINS");
                if (said.Count > 0) wrong.Add("a callout or a winner's FightEnd: " + string.Join(", ", said));
                Check(wrong.Count == 0, "voice014: each event of the fight has its line (and other callouts none)" + (wrong.Count > 0 ? ": " + string.Join("; ", wrong) : ""));
                // ten seconds left, and a fighter badly hurt
                said.Clear();
                sim.clock = 10.12f;
                for (int k = 0; k < 20 && !said.Contains(Announcer.TenSeconds); k++) dir.DebugTickRecord(default, default);
                Check(said.Contains(Announcer.TenSeconds), $"voice014: ten seconds left in the round is called (clock {sim.clock:0.00})");
                said.Clear();
                sim.f[1].daze = 75f;
                dir.DebugTickRecord(default, default);
                dir.DebugTickRecord(default, default);
                int hurt = said.Count(s => s == Announcer.Rocked);
                Check(hurt == 1, $"voice014: a badly hurt fighter is called once ({hurt} times)");
                // nothing in training
                dir.DebugStartFight(1, 0, 1);
                said.Clear();
                dir.DebugVoiceEvent(FightEventType.Knockdown, 0, "KNOCKDOWN!");
                dir.DebugVoiceEvent(FightEventType.RoundStart, -1, "TRAINING");
                Check(dir.Sim.config.training && said.Count == 0, $"voice014: nothing is said in training ({string.Join(", ", said)})");
            }
            finally { OctagonFightDirector.DebugNoVerdict = noVerdict; }

            // recordings: stand-ins for the owner's
            var stand = new HashSet<string> { Announcer.KO, Announcer.KO + "_2", "NAME_CLEPTO", Announcer.Draw, Announcer.IntroRed };
            var made = new List<AudioClip>();
            var holder = new GameObject("Voice014");
            try
            {
                Announcer.TestLoad = n => { if (!stand.Contains(n)) return null; var c = AudioClip.Create(n, 4800, 1, 48000, false); made.Add(c); return c; };
                var a = new Announcer(holder.transform);
                int recorded = a.Recorded;
                bool first = a.Say(Announcer.KO, "NAME_CLEPTO");
                string one = a.Current; int queued = a.Queued;
                bool chimed = a.Chime(Announcer.Takedown);
                a.After(Announcer.Draw);
                int after = a.Queued;
                a.Say(Announcer.KO);
                string two = a.Current;
                bool none = a.Say(Announcer.Takedown);
                Info($"voice014: {recorded} lines recorded; ANN_KO put on \"{one}\" then \"{two}\", the name queued ({queued}), a call over it {(chimed ? "said" : "held")}, the draw after it ({after} waiting)");
                Check(recorded == 3 && first && !none, $"voice014: a line with a recording is played, one without isn't ({recorded} recorded)");
                Check(one == Announcer.KO && two == Announcer.KO + "_2", $"voice014: a second take is used the second time (\"{one}\", \"{two}\")");
                Check(queued == 1 && after == 2 && !chimed, "voice014: the name follows its line, a line said after waits its turn, and the calls over the action never talk over another line");
                a.Muted = true;
                bool mutedSay = a.Say(Announcer.IntroRed, "NAME_CLEPTO");
                Check(a.Queued == 0 && a.Current != Announcer.IntroRed && mutedSay, $"voice014: muted, nothing is played or waiting ({a.Queued} waiting, on \"{a.Current}\")");
            }
            finally
            {
                Announcer.TestLoad = null;
                Object.DestroyImmediate(holder);
                foreach (var c in made) Object.DestroyImmediate(c);
            }
        }

        static void Labs014(OctagonFightDirector dir, Camera cam, RenderTexture rt, System.Func<string, bool> want)
        {
            if (want("officials014")) { Officials014(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("officials014"); }
            if (want("faceoff014")) { FaceOff014(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("faceoff014"); }
            if (want("doctor014")) { Doctor014(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("doctor014"); }
            if (want("stop014")) { Stop014(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("stop014"); }
            if (want("refwatch014")) { RefWatch014(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("refwatch014"); }
            if (want("doctorodds014")) { DoctorOdds014(dir.Data, 200); Lap("doctorodds014"); }
            if (want("faceprobe014")) { FaceProbe014(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("faceprobe014"); }
            if (want("reel014")) { Reel014(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("reel014"); }
            if (want("voice014")) { Voice014(dir); Lap("voice014"); }
        }
    }
}
