using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 007 ground game poses. They replace the Build 004–006 layout, where the bottom fighter lay flat, the top fighter
    /// knelt half a metre back (so the guard could not close), and the strikes were aimed from a standing shoulder height (so a
    /// ground elbow went straight up in the air).
    ///
    /// Closed guard: the top fighter kneels in the bottom fighter's hips, knees wide and toes tucked, postured up with a hand
    /// posted on the chest while striking, leaning in to smother when the strikes stop. The bottom fighter's hips sit up on the
    /// top fighter's thighs, the legs wrap the waist with the ankles crossed behind the back, the head is off the mat and the
    /// hands fight the wrists or shell up. Mount: sitting on the belly, knees beside the ribs, insteps hooked by the hips; the
    /// bottom fighter frames on the hips with the feet planted to bridge. Strikes are posed from the kneeling shoulder: a punch
    /// cocks by the ear and drops with the body behind it; an elbow folds the arm, lifts the point of the elbow and slices it
    /// down with the chest following. Technique only (how MMA games and real ground and pound read on screen); nothing copied.
    ///
    /// Both posers derive the shared geometry from sim state alone (no per-poser smoothing), so the bodies interlock: the
    /// bottom fighter's ankles land on the same back the top fighter's poser built.
    /// </summary>
    public sealed partial class FighterPoser
    {
        public const float PassSeconds = .5f;

        bool hasLook, hasFootPose;
        Vector3 lookAt, footFwdOvL, footFwdOvR, footUpOvL, footUpOvR;
        float groundTwist, hitAge = 9f, seenHitTime = -10f;

        struct BottomBody { public Vector3 pelvis, chest, head, ribs; }
        struct TopBody { public Vector3 rest, pelvis, chest, head, wristL, wristR; public float twist, lift, step; } // rest = the hips between the strikes

        /// <summary>Strike phases from the sim clock: cock (first half of the windup), drive (second half, accelerating into
        /// the target, which the sim hits at the end of the windup) and recover (back to base over the recovery).</summary>
        static void StrikePhase(FighterState s, out float cock, out float drive, out float recover)
        {
            cock = drive = recover = 0;
            if (s.move == null) return;
            float su = Mathf.Max(.02f, s.Startup), ae = Mathf.Max(su, s.ActiveEnd), tt = Mathf.Max(ae + .02f, s.TotalTime), t = s.moveTime;
            float c = su * .5f;
            cock = CombatGeometry.Smooth(Mathf.Clamp01(t / c));
            float d = Mathf.Clamp01((t - c) / (su - c));
            drive = d * d;
            recover = CombatGeometry.Smooth(Mathf.Clamp01((t - ae) / (tt - ae)));
        }

        /// <summary>1 = postured up (striking, or just struck), easing toward leaning in to smother when the strikes stop.</summary>
        static float PostureUp(GroundState g, FighterState top)
        {
            if (top.move != null) return 1f;
            float since = g.timer - Mathf.Max(0f, g.lastStrike);
            return 1f - CombatGeometry.Smooth(Mathf.Clamp01((since - 1.3f) / .9f)) * .7f;
        }

        /// <summary>How far the back of a body lies behind the hip joint and behind the shoulder line, at scale 1 (measured on the models: MatBuild007
        /// in the CI checks it). A fighter on their back rests on the mat at these heights. One height for everybody left the whole roster
        /// hovering 12 to 17 cm over the mat in the guard.</summary>
        static void BackOf(FighterDef def, out float hips, out float chest) => BackOf(def, out hips, out chest, out _);

        /// <param name="head">The head joint over the mat with the head rolled onto its side.</param>
        static void BackOf(FighterDef def, out float hips, out float chest, out float head)
        {
            switch (def != null ? def.model : "")
            {
                // Build 015: the rebuilt Clepto and TP measured again in the mat lab (a deeper seat, and the shorts). Clepto's chest is his skin's:
                // his locs hang 7 cm behind his shoulder blades and go into the mat where his back rests on it
                case "clepto": hips = .152f; chest = .138f; head = .115f; break; // lying on the locs
                case "tp": hips = .154f; chest = .165f; head = .125f; break;
                case "ben": hips = .116f; chest = .111f; head = .125f; break;
                case "shane": hips = .126f; chest = .116f; head = .094f; break;
                case "hayden": hips = .090f; chest = .128f; head = .108f; break;
                case "joseph": hips = .111f; chest = .135f; head = .155f; break;
                case "blake": hips = .098f; chest = .138f; head = .086f; break;
                case "james": hips = .134f; chest = .109f; head = .073f; break;
                case "justus": hips = .121f; chest = .135f; head = .126f; break;
                case "cf_lean": hips = .104f; chest = .119f; head = .127f; break;
                case "cf_heavy": hips = .142f; chest = .127f; head = .138f; break;
                case "cf_ath": hips = .128f; chest = .126f; head = .141f; break;
                case "cf_mid": hips = .143f; chest = .145f; head = .134f; break;
                case "cf_fem": hips = .116f; chest = .129f; head = .138f; break;
                default: hips = .115f; chest = .13f; head = .118f; break;
            }
        }

        static float ShrimpSide(GroundState g) => ((int)(g.timer * .7f) & 1) == 0 ? 1f : -1f;

        /// <summary>Build 012: in half guard, where the top fighter's trapped knee and ankle are: the leg goes back between the other one's legs, the
        /// knee on the mat behind the hips and the shin along the mat. From the top fighter's hips between the strikes (TopOf) and his own leg lengths,
        /// as his poser kneels on them, so the other one's legs lock round the leg where it is drawn.</summary>
        static void TrappedLeg(GroundState g, Vector3 rest, in Proportions PT, float st, out Vector3 knee, out Vector3 ankle)
        {
            Vector3 up = Vector3.up, axis = g.axis, passed = CombatGeometry.RightOf(axis) * g.side;
            float T = PT.thigh, kneeUp = .072f * st, ankleUp = .105f * st, hipUp = Mathf.Min(rest.y, kneeUp + T * .82f); // (as GroundLayout's half guard)
            // a little short of full reach: a punch carries the hips forward, away from this knee, and a leg drawn at full stretch had nothing left
            float reach = .92f * Mathf.Sqrt(Mathf.Max(0f, T * T - (hipUp - kneeUp) * (hipUp - kneeUp)));
            Vector3 hip = CombatGeometry.Flat(rest) - passed * PT.hipHalf;
            knee = hip + (-axis * .92f - passed * .38f).normalized * reach + up * kneeUp;
            ankle = CombatGeometry.Flat(knee) - axis * Mathf.Sqrt(Mathf.Max(.01f, PT.shin * PT.shin - (kneeUp - ankleUp) * (kneeUp - ankleUp))) + up * ankleUp;
        }

        static BottomBody BottomOf(GroundState g, FighterState bot, Vector3 B, float mountK, float half = 0f)
        {
            Vector3 up = Vector3.up, axis = g.axis, side = CombatGeometry.RightOf(axis);
            float sb = bot.Scale, cover = bot.blockHeld ? 1f : 0f, effort = g.effort;
            var b = new BottomBody();
            // shoulder blades on the mat. Guard: hips a little up, on the top fighter's thighs; mount: flat and pinned. Hitting back or covering up, they curl off the mat
            BackOf(bot.def, out float backHips, out float backChest);
            float curl = cover * .02f;
            if (bot.move != null) { StrikePhase(bot, out float bc, out float bd, out float br); curl += Mathf.Max(bc * .4f, bd) * (1f - br) * Mathf.Lerp(.10f, .05f, mountK); }
            b.pelvis = B + up * ((backHips + Mathf.Lerp(.015f, 0f, Mathf.Max(mountK, half))) * sb) - axis * (.02f * sb); // Build 012: in half guard flat on the mat
            b.chest = B + axis * (.39f * sb) + up * ((backChest + curl) * sb);
            b.head = b.chest + axis * (.19f * sb) + up * ((.09f + cover * .04f) * sb);
            if (effort > 0f)
            {
                float e = CombatGeometry.Smooth(effort);
                if (mountK < .5f)
                {
                    // shrimp: hips out to one side to make an angle
                    float sgn = ShrimpSide(g);
                    b.pelvis += side * (.10f * e * sgn * sb); b.chest -= side * (.04f * e * sgn * sb); b.head -= side * (.05f * e * sgn * sb);
                }
                else
                {
                    // bridge: hips drive up off the planted feet, shoulders stay down
                    b.pelvis += up * (.16f * e * sb); b.chest += up * (.01f * e * sb);
                }
            }
            b.ribs = Vector3.Lerp(b.pelvis, b.chest, .55f) + up * (.09f * sb);
            return b;
        }

        static TopBody TopOf(GroundState g, FighterState top, FighterState bot, Vector3 B, BottomBody b, float shoulderHalf, float mountK, float half = 0f)
        {
            Vector3 up = Vector3.up, axis = g.axis, side = CombatGeometry.RightOf(axis);
            float st = top.Scale, sb = bot.Scale;
            float posture = PostureUp(g, top);
            if (bot.move != null && top.move == null)
            {
                // strikes off the back come with a pull on the head: the bottom fighter breaks the posture to reach
                StrikePhase(bot, out float bc, out float bd, out float br);
                posture = Mathf.Lerp(posture, .2f, Mathf.Max(bc, bd) * (1f - br));
            }
            var t = new TopBody();

            // ---- guard: kneeling in the hips, knees wide, toes tucked behind
            Vector3 gUp = B - axis * (.16f * sb + .06f * st) + up * (.47f * st);
            Vector3 gDown = B - axis * (.10f * sb + .14f * st) + up * (.42f * st);
            // Build 012: half guard: one leg past his, so the hips are nearer his and over to the passed side, lower, the chest down on his
            Vector3 passed = side * g.side;
            gUp += (axis * (.08f * sb) + passed * (.10f * sb) - up * (.03f * st)) * half;
            gDown += (axis * (.10f * sb) + passed * (.09f * sb) - up * (.06f * st)) * half;
            Vector3 gPelvis = Vector3.Lerp(gDown, gUp, posture);
            Vector3 gChest = Vector3.Lerp(gPelvis + up * ((.20f - .05f * half) * st) + axis * ((.38f + .05f * half) * st) - passed * (.04f * half * st),
                                          gPelvis + up * (.385f * st) + axis * (.23f * st), posture);
            // ---- mount: sitting on the belly, knees beside the ribs
            Vector3 mPelvis = B + axis * (.17f * sb) + up * (.30f * sb + .03f * st);
            Vector3 mChest = Vector3.Lerp(mPelvis + up * (.30f * st) + axis * (.30f * st), mPelvis + up * (.44f * st) + axis * (.05f * st), posture);

            float k = mountK;
            float stepOver = Mathf.Sin(k * Mathf.PI); // hips lift as he steps a knee over the leg
            t.rest = Vector3.Lerp(gPelvis, mPelvis, k); t.step = stepOver; t.lift = .12f * stepOver * st;
            t.chest = Vector3.Lerp(gChest, mChest, k) + up * (.06f * stepOver * st);
            if (g.effort > 0f)
            {
                // a bridge lifts whoever sits on it and tips them forward
                float lift = CombatGeometry.Smooth(g.effort) * k;
                t.lift += .10f * lift * sb; t.chest += (up * .08f + axis * .07f) * (lift * sb);
            }
            t.pelvis = t.rest + up * t.lift;

            // posting hands: on the chest when postured up, beside the head when leaning in
            Vector3 postL = b.chest + up * (.19f * sb) - side * (.11f * sb) - axis * (.05f * sb);
            Vector3 postR = b.chest + up * (.19f * sb) + side * (.11f * sb) - axis * (.05f * sb);
            Vector3 headL = b.head - axis * (.05f * sb) - side * (.21f * sb) + up * (.01f * sb);
            Vector3 headR = b.head - axis * (.05f * sb) + side * (.21f * sb) + up * (.01f * sb);
            t.wristL = Vector3.Lerp(headL, postL, posture);
            t.wristR = Vector3.Lerp(headR, postR, posture);

            // ---- the strike drives the body: chest and hips follow the hand down onto the target
            if (top.move != null && top.role == GrappleRole.Top)
            {
                StrikePhase(top, out float cock, out float drive, out float rec);
                float hs = top.strikeHand != 0 ? top.strikeHand : 1f;
                Vector3 hsW = side * hs;
                bool elbow = top.move.Path == StrikePath.GroundElbow;
                Vector3 target = elbow ? b.head + up * (.09f * sb) + hsW * (.02f * sb)
                               : top.strikeBody ? b.ribs + hsW * (.10f * sb) : b.head + up * (.07f * sb) + hsW * (.03f * sb);
                Vector3 wantShoulder = elbow ? target + up * (.24f * st) - axis * (.08f * st) : target + up * (.40f * st) - axis * (.22f * st);
                Vector3 chestHit = wantShoulder - hsW * shoulderHalf;
                float lean = drive * (1f - rec);
                Vector3 delta = (chestHit - t.chest) * lean;
                t.chest += delta + up * (.05f * st * cock * (1f - drive)); // rise into the cock, then drop through it
                t.pelvis += delta * (elbow ? .55f : .35f);
                t.twist = hs * (20f * cock * (1f - drive) - 15f * drive) * (1f - rec);
            }
            t.head = t.chest + up * (.15f * st) + axis * (.08f * st);
            return t;
        }

        /// <param name="B">Where the bottom fighter's hips are: everything else is built around them.</param>
        /// <summary>Once a frame on the mat: how long ago this fighter was last hit (the head snaps back, and comes up again).</summary>
        void SeeHits(FighterState s, float dt) // (Build 012: every frame, so a punch taken standing is old news on the mat)
        {
            if (s.lastHitTime != seenHitTime) { seenHitTime = s.lastHitTime; hitAge = 0; } else hitAge += dt;
        }

        /// <param name="mountOverride">Build 012: how far into the mount (0 guard, 1 mount; below 0: from the pass, as Build 007 drew it).</param>
        /// <param name="half">Build 012: half guard (1): one of the top fighter's legs is trapped between the other one's, the other knee is past them.</param>
        void GroundLayout(FighterState s, FighterState o, GroundState g, Vector3 B, float dt, out Vector3 pelvis, out Vector3 chest, out Vector3 head,
            out Vector3 handL, out Vector3 handR, out Vector3 footL, out Vector3 footR,
            out Vector3 poleArmL, out Vector3 poleArmR, out Vector3 poleLegL, out Vector3 poleLegR, float mountOverride = -1f, float half = 0f)
        {
            Vector3 up = Vector3.up, axis = g.axis, side = CombatGeometry.RightOf(axis);
            bool isTop = s.index == g.top;
            var topF = isTop ? s : o; var botF = isTop ? o : s;
            float mountK = mountOverride >= 0f ? mountOverride
                         : g.position == GroundPosition.Mount ? (g.passTime >= 0 ? CombatGeometry.Smooth(Mathf.Clamp01((g.timer - g.passTime) / PassSeconds)) : 1f) : 0f;
            var b = BottomOf(g, botF, B, mountK, half);
            var t = TopOf(g, topF, botF, B, b, P.shoulderHalf, mountK, half);
            Vector3 passed = side * g.side; // Build 012: the side his free knee went past to (half guard)
            Vector3 trapKnee = default, trapAnkle = default;
            if (half > 0f) TrappedLeg(g, t.rest, isTop ? P : rival != null ? rival.P : Proportions.Default(topF.Scale), topF.Scale, out trapKnee, out trapAnkle);
            float sc = s.Scale;
            groundTwist = 0;
            hasLook = true; hasFootPose = true;

            if (isTop)
            {
                pelvis = t.pelvis; chest = t.chest; head = t.head;
                groundTwist = t.twist;
                handL = t.wristL; handR = t.wristR;
                // elbows out and back while posting
                poleArmL = -axis * .4f - side * .8f - up * .2f; poleArmR = -axis * .4f + side * .8f - up * .2f;
                if (s.move != null)
                {
                    StrikePhase(s, out float cock, out float drive, out float rec);
                    float hs = s.strikeHand != 0 ? s.strikeHand : 1f;
                    Vector3 hsW = side * hs;
                    bool elbow = s.move.Path == StrikePath.GroundElbow;
                    Vector3 shoulder = t.chest + hsW * P.shoulderHalf;
                    Vector3 rest = hs < 0 ? t.wristL : t.wristR;
                    Vector3 off = b.chest + up * (.19f * botF.Scale) - hsW * (.08f * botF.Scale) - axis * (.06f * botF.Scale); // pin with the other hand
                    Vector3 hand, pole;
                    if (!elbow)
                    {
                        Vector3 target = s.strikeBody ? b.ribs + hsW * (.10f * botF.Scale) : b.head + up * (.07f * botF.Scale) + hsW * (.03f * botF.Scale);
                        Vector3 cocked = shoulder + up * (.18f * sc) - axis * (.06f * sc) + hsW * (.05f * sc);
                        Vector3 ctrl = Vector3.Lerp(cocked, target, .4f) + up * (.08f * sc);
                        Vector3 drop = Bezier(cocked, ctrl, target, drive);
                        hand = Vector3.Lerp(Vector3.Lerp(rest, cocked, cock), drop, drive > 0f ? 1f : 0f);
                        hand = Vector3.Lerp(hand, rest, rec);
                        pole = up * .4f + hsW * .9f - axis * .3f;
                    }
                    else
                    {
                        // the point of the elbow is the weapon: the hand folds by the ear and the elbow is aimed (IK pole) at the face
                        Vector3 target = b.head + up * (.09f * botF.Scale) + hsW * (.02f * botF.Scale);
                        Vector3 high = shoulder + up * (.26f * sc) + hsW * (.12f * sc) - axis * (.02f * sc);
                        Vector3 tip = Vector3.Lerp(Vector3.Lerp(shoulder + hsW * (.20f * sc) - up * (.10f * sc), high, cock), target, drive);
                        Vector3 folded = shoulder + up * (.10f * sc) + axis * (.05f * sc) - hsW * (.03f * sc);
                        hand = Vector3.Lerp(Vector3.Lerp(rest, folded, Mathf.Max(cock, drive)), rest, rec);
                        pole = Vector3.Lerp(tip - shoulder, -axis * .4f + hsW * .8f - up * .2f, rec);
                    }
                    if (hs < 0) { handL = hand; poleArmL = pole; handR = Vector3.Lerp(handR, off, 1f - rec); }
                    else { handR = hand; poleArmR = pole; handL = Vector3.Lerp(handL, off, 1f - rec); }
                }
                // kneeling with this body's own legs: knees and feet on the mat, beside the hips in guard and by the ribs in mount. A strike or a bridge
                // carries the hips over the planted knees. (Fixed offsets left short legs kneeling 12 cm up in the air.)
                float T = P.thigh, kneeUp = Mathf.Lerp(.064f, .055f, mountK) * sc, ankleUp = Mathf.Lerp(.10f, .03f, mountK) * sc,
                      hipUp = Mathf.Min(t.rest.y, kneeUp + T * Mathf.Lerp(.985f, .82f, half)); // Build 012: low in half guard, the free knee forward by his waist
                                                                                                 // (short thighs hung straight down from the hip, into his leg)
                float thighOut2 = Mathf.Max(0f, T * T - (hipUp - kneeUp) * (hipUp - kneeUp)), shinOut = Mathf.Sqrt(Mathf.Max(.01f, P.shin * P.shin - (kneeUp - ankleUp) * (kneeUp - ankleUp)));
                Vector3 seat = CombatGeometry.Flat(t.rest), hip = side * P.hipHalf;
                Vector3 dirR = Vector3.Lerp(axis * .65f + side * .76f, axis * .80f + side * .60f, mountK).normalized, dirL = dirR - side * (2f * Vector3.Dot(dirR, side));
                if (half > 0f)
                {
                    // Build 012: half guard: the free knee down beside his hip, a little in front of the hips
                    Vector3 free = (axis * .80f + passed * .60f).normalized;
                    if (g.side > 0) dirR = Vector3.Lerp(dirR, free, half).normalized; else dirL = Vector3.Lerp(dirL, free, half).normalized;
                }
                Vector3 kneeL = seat - hip + dirL * Mathf.Sqrt(thighOut2) + up * kneeUp, kneeR = seat + hip + dirR * Mathf.Sqrt(thighOut2) + up * kneeUp;
                Vector3 ankleL = CombatGeometry.Flat(kneeL) - axis * shinOut + up * ankleUp, ankleR = CombatGeometry.Flat(kneeR) - axis * shinOut + up * ankleUp;
                if (half > 0f)
                {
                    // the trapped leg goes back between his legs: the knee on the mat behind the hips, the shin along the mat, his legs locked round it
                    if (g.side > 0) { kneeL = Vector3.Lerp(kneeL, trapKnee, half); ankleL = Vector3.Lerp(ankleL, trapAnkle, half); }
                    else { kneeR = Vector3.Lerp(kneeR, trapKnee, half); ankleR = Vector3.Lerp(ankleR, trapAnkle, half); }
                }
                float HipOver(Vector3 h, Vector3 knee) => kneeUp + Mathf.Sqrt(Mathf.Max(.09f * T * T, T * T - CombatGeometry.Flat(h - knee).sqrMagnitude));
                pelvis.y = (HipOver(pelvis - hip, kneeL) + HipOver(pelvis + hip, kneeR)) * .5f + t.lift;
                // the far knee (the right one) steps over the bottom fighter's leg during the pass
                kneeR += up * (.30f * t.step * sc); ankleR += up * (.25f * t.step * sc);
                footL = ankleL - up * .06f; footR = ankleR - up * .06f; // (the solver puts the ankle 6 cm over the foot)
                poleLegL = kneeL - (pelvis + ankleL) * .5f;
                poleLegR = kneeR - (pelvis + ankleR) * .5f;
                // guard: on the toes, heels up; mount: insteps flat, soles up
                footFwdOvL = footFwdOvR = Vector3.Slerp(-up * .70f - axis * .714f, -axis, mountK).normalized;
                footUpOvL = footUpOvR = Vector3.Slerp(-up * .714f + axis * .70f, -up, mountK).normalized;
                lookAt = b.head;
                return;
            }

            // ---------------- bottom
            pelvis = b.pelvis; chest = b.chest; head = b.head;
            // a clean shot drives the head back onto the canvas, and it comes up again
            if (hitAge < .55f && !s.lastHitBlocked)
                head -= up * (.10f * sc * CombatGeometry.Smooth(Mathf.Clamp01(hitAge / .06f)) * (1f - CombatGeometry.Smooth(Mathf.Clamp01((hitAge - .10f) / .42f))));
            Vector3 L = side; // the bottom fighter faces up with the head along +axis: his left is +side
            bool cover = s.blockHeld;
            // hands: fight the wrists in guard, frame on the hips under mount, shell up when covering
            Vector3 gripL = t.wristR + up * (.05f * sc) - axis * (.04f * sc), gripR = t.wristL + up * (.05f * sc) - axis * (.04f * sc);
            Vector3 frameL = t.pelvis + L * (.16f * topF.Scale) - up * (.02f * sc), frameR = t.pelvis - L * (.16f * topF.Scale) - up * (.02f * sc);
            handL = Vector3.Lerp(gripL, frameL, mountK); handR = Vector3.Lerp(gripR, frameR, mountK);
            poleArmL = -up + L * .5f; poleArmR = -up - L * .5f;
            if (half > 0f)
            {
                // Build 012: half guard, his chest down: an underhook on the side he passed to and a hand on his neck (reaching for his hands by the
                // head, the arms went up by the ears and the shoulders into the mat)
                float down = (1f - PostureUp(g, topF)) * half;
                Vector3 underhook = t.chest + passed * (.15f * topF.Scale) + up * (.02f * sc) - axis * (.10f * sc);
                Vector3 neck = t.head - axis * (.10f * sc) - passed * (.05f * sc) - up * (.05f * sc);
                bool leftUnder = g.side > 0; // his left arm is on the passed side when that is +side
                handL = Vector3.Lerp(handL, leftUnder ? underhook : neck, down); handR = Vector3.Lerp(handR, leftUnder ? neck : underhook, down);
                poleArmL = Vector3.Lerp(poleArmL, up * .15f + L * .9f, half); poleArmR = Vector3.Lerp(poleArmR, up * .15f - L * .9f, half);
            }
            // flinch: when the top fighter's punch is coming, the hand on that wrist lets go and comes up by the face
            if (topF.move != null && !cover)
            {
                StrikePhase(topF, out float tc, out float td, out float tr);
                float flinch = Mathf.Max(tc, td) * (1f - tr) * .6f;
                Vector3 face = b.head + up * (.16f * sc) - axis * (.06f * sc);
                handL = Vector3.Lerp(handL, face + L * (.09f * sc), flinch);
                handR = Vector3.Lerp(handR, face - L * (.09f * sc), flinch);
            }
            // Build 007: down from a knockdown with the other one still on the way: hands up, knees up, feet on the mat. The legs close when they arrive.
            float open = s.downed ? Mathf.Clamp01((CombatGeometry.Flat(topF.pos - t.pelvis).magnitude - .25f) / .6f) : 0f;
            if (open > 0f && !cover)
            {
                handL = Vector3.Lerp(handL, b.head + up * (.26f * sc) - axis * (.20f * sc) + L * (.15f * sc), open);
                handR = Vector3.Lerp(handR, b.head + up * (.26f * sc) - axis * (.20f * sc) - L * (.15f * sc), open);
            }
            if (cover)
            {
                handL = b.head + up * (.15f * sc) + L * (.06f * sc) - axis * (.04f * sc);
                handR = b.head + up * (.15f * sc) - L * (.06f * sc) - axis * (.04f * sc);
                poleArmL = -axis * .6f + up * .3f + L * .4f; poleArmR = -axis * .6f + up * .3f - L * .4f;
            }
            if (s.move != null)
            {
                // short punches and elbows off the back at the top fighter's head (the arm reaches as far as it can)
                StrikePhase(s, out float cock, out float drive, out float rec);
                float hs = s.strikeHand != 0 ? s.strikeHand : 1f;
                Vector3 hsW = L * -hs; // his right hand (+1) is on -side
                Vector3 shoulder = b.chest + hsW * P.shoulderHalf;
                bool elbow = s.move.Path == StrikePath.Elbow;
                Vector3 target = t.head + (elbow ? hsW * (.06f * sc) : Vector3.zero);
                Vector3 cocked = shoulder + up * (.08f * sc) - axis * (.10f * sc) + hsW * (.06f * sc);
                Vector3 hand = Vector3.Lerp(Vector3.Lerp(hs < 0 ? handL : handR, cocked, cock), target, drive);
                hand = Vector3.Lerp(hand, hs < 0 ? handL : handR, rec);
                Vector3 pole = elbow ? hsW * .9f + up * .2f : -up * .6f + hsW * .6f;
                if (hs < 0) { handL = hand; poleArmL = pole; } else { handR = hand; poleArmR = pole; }
            }

            // legs: closed guard wraps the waist with the ankles crossed behind the back; under mount the feet are planted to bridge
            Vector3 back = t.pelvis - axis * (.15f * topF.Scale);
            Vector3 gFootL = back - L * (.05f * sc) + up * (.04f * sc), gFootR = back + L * (.05f * sc) - up * (.01f * sc);
            Vector3 mFootL = B - axis * (.46f * sc) + L * (.17f * sc), mFootR = B - axis * (.46f * sc) - L * (.17f * sc);
            mFootL.y = mFootR.y = .04f;
            float planted = Mathf.Max(mountK, open);
            footL = Vector3.Lerp(gFootL, mFootL, planted); footR = Vector3.Lerp(gFootR, mFootR, planted);
            poleLegL = Vector3.Lerp(up * .6f + L, up + L * .25f, planted);
            poleLegR = Vector3.Lerp(up * .6f - L, up - L * .25f, planted);
            if (half > 0f && open < 1f)
            {
                // Build 012: half guard: the legs locked round his trapped leg, the outside one over the calf and the inside one under the shin
                Vector3 calf = Vector3.Lerp(trapKnee, trapAnkle, .62f); // low on the calf: the legs straighter, the inside knee lower and back from his hips
                Vector3 over = calf - passed * (.05f * sc) + up * (.12f * sc), under = calf + passed * (.10f * sc) - axis * (.10f * sc);
                under.y = .045f;
                float k = half * (1f - open);
                // his left leg is on +side: with the passed side on +side the left leg is the inside one
                Vector3 inL = g.side > 0 ? under : over, inR = g.side > 0 ? over : under;
                footL = Vector3.Lerp(footL, inL, k); footR = Vector3.Lerp(footR, inR, k);
                // the inside knee straight up, between his legs (out, it came up under his free hip; in, into his trapped thigh); the outside knee up
                // and out over the calf
                Vector3 poleIn = up - axis * .20f, poleOut = up - passed * .35f;
                poleLegL = Vector3.Lerp(poleLegL, g.side > 0 ? poleIn : poleOut, k);
                poleLegR = Vector3.Lerp(poleLegR, g.side > 0 ? poleOut : poleIn, k);
            }
            footFwdOvL = footFwdOvR = -axis;
            footUpOvL = footUpOvR = up;
            hasFootPose = planted > .5f; // crossed ankles keep the pointed-toe default
            // watch the top fighter; a clean shot snaps the head away from the hand that threw it
            lookAt = t.head;
            if (hitAge < .45f && !s.lastHitBlocked)
            {
                float snap = 1f - CombatGeometry.Smooth(hitAge / .45f);
                Vector3 away = side * -(topF.strikeHand != 0 ? topF.strikeHand : 1f);
                lookAt = Vector3.Lerp(lookAt, b.head + away * .8f + up * .1f, snap);
            }
            else if (cover) lookAt = t.head + side * .25f;
        }

        // ---- stopped on the mat
        bool limp, limpFrom;
        readonly Vector3[] fell = new Vector3[7], fellFeet = new Vector3[4];
        Quaternion fellHead = Quaternion.identity;

        /// <summary>The referee has stopped it: the beaten fighter stays on the mat and everything lets go. From the last ground pose the
        /// hips settle, the arms drop out to the sides (one after the other, faster and faster), the legs fall open and the head rolls
        /// over. Someone knocked out on top slumps forward and sideways onto the mat beside the other one. (Until now the standing
        /// knockout clip played here: a fighter who was flat on their back was on their feet again for a moment, and fell over.)</summary>
        void GoLimp(FighterState s, FighterState o)
        {
            float sc = s.Scale;
            Vector3 up = Vector3.up, F = s.Forward, R = s.Right, at = s.pos;
            if (!limp)
            {
                limp = true; limpFrom = smoothInit;
                fell[0] = sPelvis; fell[1] = sChest; fell[2] = sHead; fell[3] = sHandL; fell[4] = sHandR; fell[5] = sFootL; fell[6] = sFootR;
                fellFeet[0] = pose.footFwdL; fellFeet[1] = pose.footFwdR; fellFeet[2] = pose.footUpL; fellFeet[3] = pose.footUpR;
                fellHead = pose.headRot;
            }
            // the two face each other, so a right hand comes from this fighter's left: the head rolls (and the top fighter falls) to the right
            float roll = o.strikeHand != 0 ? o.strikeHand : 1f;
            Vector3 pelvis, chest, head, handL, handR, footL, footR, poleArmL, poleArmR, poleLegL, poleLegR, look, toeL, toeR, shin;
            if (s.offMat == GrappleRole.Bottom)
            {
                Vector3 H = -F, L = -R; // on the back: the head points away from the opponent
                Vector3 to = R * roll;
                BackOf(s.def, out float backHips, out float backChest, out float sideHead);
                pelvis = at + up * ((backHips - .03f) * sc); // legs flat: the seat sinks in further
                chest = at + H * (.43f * sc) + up * (backChest * sc);
                head = chest + H * (.21f * sc) + to * (.03f * sc); head.y = sideHead * sc; // on its side: a head is as wide as it is, whatever the chest
                handL = chest + L * (.60f * sc) - H * (.16f * sc); handR = chest - L * (.54f * sc) + H * (.24f * sc);
                handL.y = handR.y = .055f * sc;
                poleArmL = -H + up * .05f; poleArmR = -H + up * .05f;
                footL = at - H * (.80f * sc) + L * (.27f * sc); footR = at - H * (.66f * sc) - L * (.30f * sc);
                footL.y = footR.y = 0f;
                poleLegL = up * .7f + L * .7f; poleLegR = up * .35f - L; // one knee fallen right open
                toeL = up * .75f + L * .55f - H * .35f; toeR = up * .35f - L * .9f - H * .3f; shin = H;
                look = up * .35f + to * .95f + H * .05f;
            }
            else
            {
                Vector3 S = R * roll; // the side they topple to
                pelvis = at + S * (.50f * sc) - F * (.16f * sc) + up * (.17f * sc);
                chest = pelvis + F * (.42f * sc) + S * (.10f * sc) - up * (.02f * sc);
                head = chest + F * (.21f * sc) + S * (.04f * sc); head.y = .11f * sc;
                Vector3 far = chest + S * (.42f * sc) + F * (.26f * sc), near = pelvis - S * (.20f * sc) + F * (.10f * sc);
                handL = roll > 0 ? near : far; handR = roll > 0 ? far : near;
                handL.y = handR.y = .06f * sc;
                poleArmL = -R + up * .1f; poleArmR = R + up * .1f;
                footL = pelvis - F * (.80f * sc) - R * (.14f * sc); footR = pelvis - F * (.62f * sc) + R * (.24f * sc);
                footL.y = footR.y = .02f * sc;
                poleLegL = -up * .4f - R * .5f; poleLegR = -up * .2f + R;
                toeL = -F - up * .3f; toeR = -F + R * .4f - up * .3f; shin = -up;
                look = -up * .35f + S * .9f + F * .2f;
            }
            float T(float from, float seconds) => limpFrom ? Mathf.Clamp01((s.modeTime - from) / seconds) : 1f;
            float body = CombatGeometry.Smooth(T(0, .34f)), armA = T(.02f, .36f), armB = T(.08f, .44f), legs = T(.03f, .50f), rolls = CombatGeometry.Smooth(T(.05f, .42f));
            armA *= armA; armB *= armB; legs = legs * legs * (3f - 2f * legs);
            Vector3 wide = s.offMat == GrappleRole.Bottom ? -R * (Mathf.Sin(legs * Mathf.PI) * .16f * sc) : Vector3.zero; // the legs open round the other one's hips
            sPelvis = Lerp(fell[0], pelvis, body); sChest = Lerp(fell[1], chest, body); sHead = Lerp(fell[2], head, body);
            sHandL = Lerp(fell[3], handL, armA); sHandR = Lerp(fell[4], handR, armB);
            sFootL = Lerp(fell[5], footL, legs) + wide; sFootR = Lerp(fell[6], footR, legs) - wide;
            smoothInit = feetInit = true;
            planted[0] = sFootL; planted[1] = sFootR; stepT[0] = stepT[1] = 1;
            lying = lyingTarget = 1f; fallDir = -F;
            hasLook = true; lookAt = sHead + look.normalized;
            hasFootPose = true;
            footFwdOvL = Vector3.Slerp(fellFeet[0], toeL.normalized, limpFrom ? legs : 1f); footFwdOvR = Vector3.Slerp(fellFeet[1], toeR.normalized, limpFrom ? legs : 1f);
            footUpOvL = Vector3.Slerp(fellFeet[2], shin, limpFrom ? legs : 1f); footUpOvR = Vector3.Slerp(fellFeet[3], shin, limpFrom ? legs : 1f);
            Build(s, o, F, 0, poleArmL, poleArmR, poleLegL, poleLegR, true, true);
            if (limpFrom) pose.headRot = Quaternion.Slerp(fellHead, pose.headRot, rolls);
        }

        static Vector3 Bezier(Vector3 a, Vector3 c, Vector3 b, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * c + t * t * b;
        }
    }
}
