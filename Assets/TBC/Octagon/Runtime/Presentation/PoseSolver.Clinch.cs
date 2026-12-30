using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 007 clinch poses. Build 006 had the dominant fighter's hands floating at the opponent's neck and the controlled
    /// fighter standing upright with his hands on a chest, so a clinch read as two men leaning on each other.
    ///
    /// Now (how a Thai plum and a cage clinch read on screen): the dominant fighter stands tall, cups both hands behind the
    /// opponent's head and pulls it down to his own collarbone, elbows pinched in, chin over the top of it; the controlled
    /// fighter's posture is broken, bent at the waist with the head down and drawn in, hips back, hands framing on the biceps
    /// or fighting for an inside tie (pummelling, the hands swap every second or so), and he straightens up as he works to
    /// break. (The first Build 007 cut pulled the head down only 0.12 m, so the dominant fighter had to stoop to put his head
    /// beside it, and on screen the held man looked like the one in control.) A knee is a pull and a drive: the head is yanked
    /// down while the hips thrust forward and the knee rises under the ribs, the standing leg up on its toes; the held man folds
    /// over the kneecap and his hips are knocked back. An elbow turns the whole torso through it. Near the fence the pair leans: the controlled fighter's back to the cage, the dominant fighter's
    /// head driven into his chest.
    ///
    /// Shared geometry (the controlled fighter's head, the cage pressure) is derived from sim state only, so the dominant
    /// fighter's hands land on the head that the other poser built.
    /// </summary>
    public sealed partial class FighterPoser
    {
        struct ClinchFrame
        {
            public Vector3 axis, side;     // axis: dominant to controlled, flat
            public float press, pull, drive, posture;
            public Vector3 ctlHead;
            // a knee: where the kneecap's joint ends up, and the held man folded over it: the middle of his belly and the way his back runs, hips to shoulders
            public Vector3 knee, belly, back;
        }

        /// <summary>Cage pressure from positions alone (the sim's own formula on the pair's midpoint).</summary>
        static float CagePress(FighterState a, FighterState b)
        {
            Vector3 mid = (a.pos + b.pos) * .5f;
            return Mathf.Clamp01(1f - (FightSim.WallDistance(mid) - .35f) / .6f);
        }

        static ClinchFrame FrameOf(FighterState dom, FighterState ctl, in Proportions held)
        {
            var f = new ClinchFrame();
            Vector3 ax = CombatGeometry.Flat(ctl.pos - dom.pos);
            f.axis = ax.sqrMagnitude > 1e-4f ? ax.normalized : dom.Forward;
            f.side = CombatGeometry.RightOf(f.axis);
            f.press = CagePress(dom, ctl);
            if (dom.move != null && dom.move.Path == StrikePath.Knee)
            {
                StrikePhase(dom, out float cock, out float drive, out float rec);
                f.pull = Mathf.Max(cock, drive) * (1f - rec);
                f.drive = drive * (1f - rec);
            }
            // the controlled fighter fights to stand tall: posture comes back while he works the break (block / slip taps)
            f.posture = ctl.blockHeld ? .55f : .2f;
            float sc = ctl.Scale;
            Vector3 stand = ctl.pos + Vector3.up * (1.64f * sc);
            // the head comes down about 0.3 m, to the other man's collarbone, and is drawn in to his chest; working the break
            // straightens him a little, and at the fence (his back to the cage) he stays taller
            float down = (.34f - .14f * f.posture + .12f * f.pull - .14f * f.press) * sc;
            float drawn = (.20f + .06f * f.pull - .10f * f.press) * sc;
            f.ctlHead = stand - Vector3.up * down - f.axis * drawn;
            if (f.pull > 0f)
            {
                // the kneecap comes up under the ribs, as high as the hip of the one who throws it, and no higher than the held man can be lifted.
                // (It used to go to where his belly is when he stands: bent over, that is his spine, and the knee came out of his back.)
                float ds = dom.Scale, limb = CombatGeometry.LimbSide(dom, dom.move.Limb), deep = KneeCap(dom.def) * ds + (Belly(ctl.def) - Sink) * sc;
                Vector3 tip = dom.pos + f.axis * (.53f * ds) + Vector3.up * Mathf.Min(.96f * ds, 1.08f * sc - .147f);
                if (dom.move.Level == StrikeLevel.Head)
                {
                    // Build 010: the knee to the head. Both hands drag the head down onto the knee, which comes up as high as the hip: he is bent
                    // nearly flat at the hips (the spine 20 degrees over the horizontal), his face on the kneecap, his hips well back
                    tip = dom.pos + f.axis * (.50f * ds) + Vector3.up * (1.0f * ds);
                    f.knee = tip + f.side * (limb * .05f * ds);
                    Vector3 face = tip + f.axis * ((KneeCap(dom.def) + .05f) * ds) + Vector3.up * (.05f * sc);
                    float bow = Mathf.Lerp(30f, 20f, f.drive) * Mathf.Deg2Rad;
                    f.back = Vector3.up * Mathf.Sin(bow) - f.axis * Mathf.Cos(bow);
                    f.belly = face - f.back * (.45f * held.spine) - FoldedNeck(f.axis) * (held.neck + .10f);
                    f.ctlHead = Vector3.Lerp(f.ctlHead, face, f.pull);
                    return f;
                }
                f.knee = tip + f.side * (limb * .05f * ds);
                // he folds over it as far as his legs allow: a knee that is high for them leaves him more upright, on his toes
                float lean = 33f, most = 62f;
                if (Hangs(lean, tip, ctl, f.axis, deep, held))
                    for (int i = 0; i < 9; i++) { float mid = (lean + most) * .5f; if (Hangs(mid, tip, ctl, f.axis, deep, held)) lean = mid; else most = mid; }
                f.belly = Fold(Mathf.Lerp(lean + 9f, lean, f.drive), tip, f.axis, deep, out f.back);
                f.belly -= (Vector3.up * .06f + f.axis * .05f) * ((1f - f.drive) * sc); // before it lands he hangs lower and closer: it lifts him and knocks his hips back
                f.ctlHead = Vector3.Lerp(f.ctlHead, f.belly + f.back * (.45f * held.spine) + FoldedNeck(f.axis) * (held.neck + .10f), f.pull);
            }
            return f;
        }

        /// <summary>A body folded over a kneecap, its spine so many degrees over the horizontal: the point of the spine behind the knee, and the
        /// direction from the hips to the shoulders.</summary>
        static Vector3 Fold(float lean, Vector3 knee, Vector3 axis, float deep, out Vector3 back)
        {
            float c = Mathf.Cos(lean * Mathf.Deg2Rad), n = Mathf.Sin(lean * Mathf.Deg2Rad);
            back = Vector3.up * n - axis * c;
            return knee + (Vector3.up * c + axis * n) * deep;
        }

        /// <summary>Whether his feet would leave the mat, even on his toes.</summary>
        static bool Hangs(float lean, Vector3 knee, FighterState s, Vector3 axis, float deep, in Proportions held)
        {
            Vector3 belly = Fold(lean, knee, axis, deep, out var back), joint = belly - back * (.55f * held.spine + held.hipDrop);
            float at = Vector3.Dot(joint - s.pos, axis);
            return Mathf.Max(Heel(joint.y, at - FoldedFoot(at, true, s.Scale), held), Heel(joint.y, at - FoldedFoot(at, false, s.Scale), held)) > .075f * s.Scale;
        }

        /// <summary>Where a foot goes when a knee knocks the hips back: after them, as far as it can be dragged (along the line between the two, from his place).</summary>
        static float FoldedFoot(float joint, bool front, float sc) => front ? Mathf.Min(.04f * sc, joint - .10f * sc) : Mathf.Min(.31f * sc, joint + .05f * sc);

        /// <summary>How far the heel has to come up for a leg to reach the mat from a leg joint at this height, with the foot so far in front or behind.</summary>
        static float Heel(float joint, float away, in Proportions of)
        {
            float leg = (of.thigh + of.shin) * .985f;
            return joint - of.ankle - Mathf.Sqrt(Mathf.Max(.01f, leg * leg - away * away));
        }

        /// <summary>A foot on its toes: the heel comes up, the toes stay on the mat.</summary>
        static void Tiptoe(float heel, Vector3 F, float sc, out Vector3 fwd, out Vector3 upw)
        {
            float a = Mathf.Asin(Mathf.Clamp(heel / (.16f * sc), 0f, .7f)), c = Mathf.Cos(a), n = Mathf.Sin(a);
            fwd = F * c - Vector3.up * n; upw = Vector3.up * c + F * n;
        }

        /// <summary>How deep a kneecap sinks into a belly (at scale 1).</summary>
        const float Sink = .03f;

        /// <summary>From the knee joint to the front of the kneecap at scale 1 (KneeBuild007 in the CI measures it on the skin of every fighter).</summary>
        static float KneeCap(FighterDef def)
        {
            switch (def != null ? def.model : "")
            {
                case "tp": return .074f; // Build 015: the rebuilt TP and Clepto measured again
                case "justus": return .064f;
                case "clepto": return .057f;
                case "cf_lean": return .055f;
                case "shane": case "hayden": case "james": return .038f;
                default: return .046f;
            }
        }

        /// <summary>From the spine of a body folded over a knee to the skin under the ribs, at scale 1 (measured in the same way).</summary>
        static float Belly(FighterDef def)
        {
            switch (def != null ? def.model : "")
            {
                case "clepto": return .218f; // Build 015: the rebuilt Clepto and TP measured again (Clepto's locs hang in front of his chest)
                case "tp": return .158f;
                case "ben": return .154f;
                case "shane": return .143f;
                case "hayden": return .146f;
                case "joseph": return .150f;
                case "blake": return .157f;
                case "james": return .163f;
                case "justus": return .222f;
                case "cf_lean": return .158f;
                case "cf_heavy": return .191f;
                case "cf_ath": return .158f;
                case "cf_mid": return .166f;
                case "cf_fem": return .173f;
                default: return .165f;
            }
        }

        /// <summary>Folded over a knee: the neck runs on forwards, the hands hold the head up from below.</summary>
        static Vector3 FoldedNeck(Vector3 axis) => Vector3.up * .26f - axis * .966f;

        void ClinchTargets(FighterState s, FighterState o, ref Vector3 pelvis, ref Vector3 chest, ref Vector3 head,
            ref Vector3 handL, ref Vector3 handR, ref Vector3 poleL, ref Vector3 poleR, ref int kickFoot, ref Vector3 kickTip, ref float twist)
        {
            Vector3 F = s.Forward, R = s.Right, up = Vector3.up;
            bool dom = s.role == GrappleRole.Dominant;
            var domF = dom ? s : o; var ctlF = dom ? o : s;
            var cf = FrameOf(domF, ctlF, dom ? rival != null ? rival.P : Proportions.Default(o.Scale) : P);
            float sc = s.Scale;
            hasLook = true;

            if (dom)
            {
                // tall: hips under him (he needs them for the knee), chest up, chin over the held head and a touch to one side
                float hs = (s.moveInstance & 1) == 0 ? 1f : -1f; // which side his head goes to; flips with each strike
                pelvis += F * (.02f * sc) + up * (.05f * cf.drive * sc);
                chest += F * ((.05f + .10f * cf.press) * sc) - F * (.09f * cf.drive * sc);
                Vector3 tall = s.pos + up * (1.58f * sc) + F * ((.11f - .07f * cf.drive) * sc) + cf.side * (hs * .07f * sc); // the knee: the shoulders go back as the hips come in
                // at the fence he drives his head into the held man's chest
                Vector3 inChest = cf.ctlHead - up * (.22f * ctlF.Scale) - cf.axis * (.16f * sc) + cf.side * (hs * .10f * sc);
                head = Vector3.Lerp(tall, inChest, .6f * cf.press);
                // hands cupped on the back of the bowed head (one over the other), elbows pinched in on the collarbones
                Vector3 back = cf.ctlHead + cf.axis * (.06f * ctlF.Scale) + up * (.06f * ctlF.Scale);
                handL = back - R * (.045f * sc) - up * (.01f * sc);
                handR = back + R * (.045f * sc) + up * (.015f * sc);
                poleL = -up * .7f + F * .45f - R * .22f; poleR = -up * .7f + F * .45f + R * .22f;
                lookAt = cf.ctlHead - up * .25f;
                CageDominant(s, ctlF, cf, ref pelvis, ref chest, ref head, ref handL, ref handR, ref poleL, ref poleR);
            }
            else
            {
                // posture broken: hips back, chest down, head pulled in; frames on the biceps or fights for an inside tie
                float bend = (1f - cf.posture) * (1f - .6f * cf.press);
                pelvis += -F * ((.14f * bend + .04f * cf.pull) * sc) - F * (.06f * cf.press * sc) - up * (.05f * bend * sc);
                chest += F * ((.15f * bend) * sc) - up * ((.13f * bend + .06f * cf.pull) * sc) - F * (.05f * cf.press * sc);
                head = cf.ctlHead;
                Vector3 dShoulderL = CombatGeometry.Shoulder(o, -1), dShoulderR = CombatGeometry.Shoulder(o, 1);
                Vector3 bicepL = Vector3.Lerp(dShoulderR, o.pos + up * (1.15f * o.Scale), .5f); // his left hand on the other's right arm
                Vector3 bicepR = Vector3.Lerp(dShoulderL, o.pos + up * (1.15f * o.Scale), .5f);
                // pummel: one hand at a time digs inside for the collar tie, swapping about every 1.1 s
                float cycle = s.modeTime / 1.1f;
                float dig = CombatGeometry.Bell(cycle - Mathf.Floor(cycle));
                bool leftDigs = ((int)cycle & 1) == 0;
                Vector3 inside = CombatGeometry.HeadCenter(o) - up * (.12f * o.Scale) - o.Forward * (.04f * o.Scale);
                handL = Vector3.Lerp(bicepL, inside - R * (.06f * sc), leftDigs ? dig * .8f : 0f);
                handR = Vector3.Lerp(bicepR, inside + R * (.06f * sc), leftDigs ? 0f : dig * .8f);
                if (s.blockHeld)
                {
                    // working the break: forearm frame across the other man's collarbone
                    Vector3 collar = (dShoulderL + dShoulderR) * .5f - up * (.06f * o.Scale);
                    handL = collar - R * (.08f * sc); handR = collar + R * (.10f * sc) - up * (.05f * sc);
                }
                poleL = -up * .7f - R * .6f + F * .1f; poleR = -up * .7f + R * .6f + F * .1f;
                lookAt = o.pos + up * (1.0f * o.Scale);
                CageHeld(s, o, cf, ref pelvis, ref chest, ref head, ref handL, ref handR, ref poleL, ref poleR);
                // eats a knee: the head is yanked down, he folds at the hips and hangs over the kneecap, which lifts him and knocks his hips back
                if (cf.pull > 0f)
                {
                    Vector3 foldChest = cf.belly + cf.back * (.45f * P.spine), foldPelvis = cf.belly - cf.back * (.55f * P.spine);
                    chest = Vector3.Lerp(chest, foldChest, cf.pull); pelvis = Vector3.Lerp(pelvis, foldPelvis, cf.pull);
                    head = Vector3.Lerp(head, foldChest + FoldedNeck(cf.axis) * (P.neck + .10f), cf.pull);
                    // he feels it coming: both hands let go of the tie and push down on the thigh. (With the arms still up, his own
                    // shoulder hid his bowed head from the broadcast camera, and he looked headless.)
                    Vector3 stop = Vector3.Lerp(o.pos + up * (.93f * o.Scale), cf.knee, .55f) + up * (.11f * o.Scale);
                    float drop = .9f * cf.pull;
                    handL = Vector3.Lerp(handL, stop - R * (.14f * sc), drop); handR = Vector3.Lerp(handR, stop + R * (.14f * sc), drop);
                    poleL = Vector3.Lerp(poleL, -R * .8f - F * .35f - up * .1f, drop); poleR = Vector3.Lerp(poleR, R * .8f - F * .35f - up * .1f, drop);
                    // his feet are dragged back after the hips, and he comes up onto his toes as far as the legs need
                    Vector3 joint = foldPelvis - cf.back * P.hipDrop;
                    float at = Vector3.Dot(joint - s.pos, cf.axis), hop = .04f * sc * Mathf.Sin(cf.pull * Mathf.PI);
                    for (int i = 0; i < 2; i++)
                    {
                        float to = FoldedFoot(at, (i == 0) == s.LeadSide < 0, sc), heel = Mathf.Clamp(Heel(joint.y, at - to, P), 0f, .10f * sc) * cf.pull;
                        Vector3 nudge = cf.axis * ((to - Vector3.Dot(FootNow(s, i) - s.pos, cf.axis)) * cf.pull) + up * (heel + hop);
                        Tiptoe(heel, F, sc, out var fwd, out var upw);
                        if (i == 0) { footNudgeL = nudge; footFwdOvL = fwd; footUpOvL = upw; } else { footNudgeR = nudge; footFwdOvR = fwd; footUpOvR = upw; }
                    }
                    hasFootPose = true;
                }
            }

            if (s.move != null)
            {
                float side = CombatGeometry.LimbSide(s, s.move.Limb);
                StrikePhase(s, out float cock, out float drive, out float rec);
                float e = drive * (1f - rec);
                if (s.move.Path == StrikePath.Knee)
                {
                    // the knee: the foot leaves the mat and loads behind, then the knee drives up under the ribs, the hips come in as far as the thigh
                    // needs to put the kneecap there (whatever the length of the leg), and the standing leg rises onto its toes
                    kickFoot = side < 0 ? 0 : 1;
                    Vector3 spine = (chest - pelvis).normalized, joint = pelvis - spine * P.hipDrop + R * (side * P.hipHalf), to = cf.knee - joint;
                    float dy = to.y, dz = Vector3.Dot(to, R), flat = Mathf.Sqrt(Mathf.Max(.04f, P.thigh * P.thigh - dy * dy - dz * dz));
                    Vector3 hipsIn = F * (Mathf.Clamp(Vector3.Dot(to, F) - flat, -.08f * sc, .20f * sc) * e);
                    pelvis += hipsIn; joint += hipsIn;
                    Vector3 loaded = s.pos - F * (.06f * sc) + R * (side * .14f * sc) + up * (.50f * sc);
                    Vector3 kneeAt = Vector3.Lerp(loaded, cf.knee, e);
                    Vector3 hang = (-up - F * Mathf.Lerp(.62f, .34f, e)).normalized; // the shin hangs under the knee, toes pointed
                    float off = CombatGeometry.Smooth(s.moveTime / Mathf.Max(.02f, .4f * s.Startup)) * (1f - CombatGeometry.Smooth((rec - .5f) / .5f));
                    kickTip = Vector3.Lerp(FootNow(s, kickFoot), kneeAt + hang * P.shin - up * P.ankle, off);
                    // the leg bends towards that knee (it swung 10 to 15 cm out to the side), the toes hang, the other heel comes up with the hips
                    kickPole = kneeAt - (joint + kickTip) * .5f; hasKickPole = true;
                    int stand = 1 - kickFoot;
                    Vector3 other = joint - R * (2f * side * P.hipHalf), under = FootNow(s, stand); under.y = other.y;
                    float heel = Mathf.Clamp(Heel(other.y, (other - under).magnitude, P), 0f, .09f * sc) * cf.pull, hung = .7f * off;
                    Tiptoe(heel, F, sc, out var fwdS, out var upS);
                    Vector3 fwdK = F * Mathf.Cos(hung) - up * Mathf.Sin(hung), upK = up * Mathf.Cos(hung) + F * Mathf.Sin(hung);
                    if (stand == 0) { footNudgeL = up * heel; footFwdOvL = fwdS; footUpOvL = upS; footFwdOvR = fwdK; footUpOvR = upK; }
                    else { footNudgeR = up * heel; footFwdOvR = fwdS; footUpOvR = upS; footFwdOvL = fwdK; footUpOvL = upK; }
                    hasFootPose = true;
                    twist += -side * 10f * e;
                }
                else if (s.move.Path == StrikePath.Elbow)
                {
                    // a short horizontal elbow: the hand comes across in front of the face, the torso turns through it
                    Vector3 sh = CombatGeometry.Shoulder(s, side);
                    // the dominant fighter's elbow goes to the bowed head as drawn (the sim keeps heads at standing height)
                    Vector3 tgt = (dom ? cf.ctlHead : CombatGeometry.HeadCenter(o)) - F * (.05f * sc);
                    Vector3 cocked = sh + R * (side * .16f * sc) + up * (.12f * sc) - F * (.04f * sc);
                    Vector3 across = tgt - R * (side * .22f * sc) + up * (.02f * sc);
                    Vector3 hand = Vector3.Lerp(Vector3.Lerp(side < 0 ? handL : handR, cocked, cock), across, drive);
                    hand = Vector3.Lerp(hand, side < 0 ? handL : handR, rec);
                    if (side < 0) { handL = hand; poleL = R * (side * .9f) + up * .35f + F * .3f; } else { handR = hand; poleR = R * (side * .9f) + up * .35f + F * .3f; }
                    twist += -side * (38f * e - 12f * cock * (1f - drive));
                }
                else
                {
                    // short punches and (Build 010) the uppercut inside the tie: the fist dips to the hip and drives up under the chin
                    Vector3 tip = CombatGeometry.StrikeTip(s, s.moveTime);
                    if (dom) tip += (cf.ctlHead - CombatGeometry.HeadCenter(o)) * e; // up into the bowed face, not over it
                    if (side < 0) handL = tip; else handR = tip;
                    bool upper = s.move.Path == StrikePath.Uppercut;
                    if (upper) { if (side < 0) poleL = -up * .9f - R * .35f; else poleR = -up * .9f + R * .35f; } // the elbow under the fist
                    twist += -side * (upper ? 26f : 18f) * e;
                }
            }
        }
    }
}
