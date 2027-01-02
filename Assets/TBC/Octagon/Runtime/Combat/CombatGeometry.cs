using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Shared body geometry. The simulation uses it for hurtboxes and strike traces; the pose solver uses the same
    /// functions to place fists/feet, so what you see connecting is exactly what the hit gate tested.
    /// </summary>
    public static class CombatGeometry
    {
        public const float HeadRadius = .125f;
        public const float ChestRadius = .17f;
        public const float LegRadius = .085f;

        public static float Bell(float x) { x = Mathf.Clamp01(x); return Mathf.Sin(x * Mathf.PI); }
        public static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }
        public static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
        public static Vector3 RightOf(Vector3 f) => new Vector3(f.z, 0, -f.x);
        public static Vector3 Rotate(Vector3 v, float degrees) => Quaternion.AngleAxis(degrees, Vector3.up) * v;

        public struct Posture { public float dip, lateral, forward; }

        /// <summary>Build 007: on the knees after a shot that was stopped. (A grab that missed is in the same mode for a moment, on its feet.)</summary>
        public static bool OnKnees(FighterState f) => f.mode == FighterMode.Stuffed && f.modeDuration > .4f;

        /// <summary>Build 007: 0 to 1 and back to 0 within the mode. After a sprawl both fighters were upright again in a single frame.</summary>
        public static float DownAndUp(FighterState f, float down, float up) =>
            Smooth(f.modeTime / down) * (1f - Smooth((f.modeTime - (f.modeDuration - up)) / up));

        /// <summary>Standing posture offsets driven by state (slips move the head, level changes lower it).</summary>
        public static Posture GetPosture(FighterState f)
        {
            var p = new Posture { forward = .02f };
            float s = f.Scale;
            switch (f.mode)
            {
                case FighterMode.Slip:
                {
                    // fast out (25%), hold (to 60%), ease back: the evasive window is readable and timing-dependent
                    float k = f.modeTime / Mathf.Max(.01f, f.modeDuration);
                    float b = k < .25f ? Smooth(k / .25f) : k < .6f ? 1f : 1f - Smooth((k - .6f) / .4f);
                    b *= f.slipReach; // Build 011: a slip that started late (a closing eye) moves the head a third of the way
                    if (f.slipSide == 2) { p.forward -= .26f * b; p.dip += .04f * b; }
                    else { p.lateral = f.slipSide * .31f * b; p.dip += .12f * b; p.forward += .03f * b; }
                    break;
                }
                case FighterMode.Neutral:
                    if (f.guard == GuardLevel.High) { p.dip += .03f; p.forward -= .015f; }
                    else if (f.guard == GuardLevel.Low) { p.dip += .07f; p.forward += .03f; }
                    p.dip += .14f * f.crouch; p.forward += .05f * f.crouch; // Build 010: the level dip (the tell of a shot)
                    break;
                case FighterMode.Shoot:
                {
                    float k = Mathf.Clamp01(f.modeTime / .22f);
                    p.dip += .48f * k; p.forward += .30f * k;
                    break;
                }
                case FighterMode.Sprawl:
                {
                    float k = DownAndUp(f, .18f, .24f);
                    p.dip += .34f * k; p.forward += .18f * k;
                    break;
                }
                case FighterMode.ClinchEntry:
                {
                    float k = Smooth(f.modeTime / .20f);
                    p.dip += .05f * k; p.forward += .12f * k;
                    break;
                }
                case FighterMode.Stuffed:
                    if (OnKnees(f))
                    {
                        float k = Smooth(f.modeTime / .15f), rise = 1f - Smooth((f.modeTime - (f.modeDuration - .30f)) / .30f);
                        p.dip += Mathf.Lerp(.48f, .55f, k) * rise; p.forward += Mathf.Lerp(.30f, .25f, k) * rise;
                    }
                    else
                    {
                        float k = 1f - Smooth(f.modeTime / Mathf.Max(.01f, f.modeDuration));
                        p.dip += .05f * k; p.forward += .12f * k;
                    }
                    break;
                case FighterMode.Hitstun: p.forward -= .07f; p.dip += .02f; break;
                case FighterMode.Blockstun: p.forward -= .03f; p.dip += .03f; break;
                case FighterMode.Check: p.dip += .02f; break;
                case FighterMode.Attack:
                    if (f.move != null)
                    {
                        float e = Extension(f, f.moveTime);
                        if (f.move.Path == StrikePath.Straight) p.forward += .07f * e;
                        if (f.move.Level == StrikeLevel.Body && !f.move.IsKick) p.dip += .14f * e;
                        if (f.move.IsKick) p.forward -= .08f * e;
                    }
                    break;
            }
            p.dip *= s; p.lateral *= s; p.forward *= s;
            p.dip -= f.air; // Build 010: a leap carries the head up with it
            return p;
        }

        public static Vector3 HeadCenter(FighterState f)
        {
            var p = GetPosture(f);
            float s = f.Scale;
            return f.pos + Vector3.up * (1.64f * s - p.dip) + f.Right * p.lateral + f.Forward * p.forward;
        }

        public static void ChestSegment(FighterState f, out Vector3 a, out Vector3 b)
        {
            var p = GetPosture(f);
            float s = f.Scale;
            a = f.pos + Vector3.up * (0.98f * s - p.dip * .45f) + f.Forward * (p.forward * .3f);
            b = f.pos + Vector3.up * (1.36f * s - p.dip * .85f) + f.Forward * (p.forward * .75f) + f.Right * (p.lateral * .6f);
        }

        public static Vector3 FootRest(FighterState f, bool lead)
        {
            float s = f.Scale, side = lead ? f.LeadSide : -f.LeadSide;
            return f.pos + f.Forward * ((lead ? .20f : -.19f) * s) + f.Right * (side * .14f * s);
        }

        public static void LegSegment(FighterState f, bool lead, out Vector3 a, out Vector3 b, bool raisedCheck = true)
        {
            float s = f.Scale, side = lead ? f.LeadSide : -f.LeadSide;
            a = FootRest(f, lead) + Vector3.up * .05f;
            if (raisedCheck && lead && f.mode == FighterMode.Check) a += Vector3.up * .40f * s + f.Forward * .08f * s;
            b = f.pos + Vector3.up * (.86f * s) + f.Forward * ((lead ? .06f : -.05f) * s) + f.Right * (side * .10f * s);
        }

        public static Vector3 Shoulder(FighterState f, float side)
        {
            var p = GetPosture(f);
            float s = f.Scale;
            return f.pos + Vector3.up * (1.43f * s - p.dip * .9f) + f.Right * (side * .19f * s + p.lateral * .8f) + f.Forward * (.02f * s + p.forward * .8f);
        }

        public static Vector3 Hip(FighterState f, float side)
        {
            var p = GetPosture(f);
            float s = f.Scale;
            return f.pos + Vector3.up * (.93f * s - p.dip * .55f) + f.Right * (side * .10f * s) + f.Forward * (p.forward * .2f);
        }

        /// <summary>Hand position in guard. High guard covers the head, low guard drops the elbows over the ribs.</summary>
        public static Vector3 GuardHand(FighterState f, bool lead)
        {
            var p = GetPosture(f);
            float s = f.Scale, side = lead ? f.LeadSide : -f.LeadSide;
            Vector3 F = f.Forward, R = f.Right, up = Vector3.up;
            Vector3 basePos = f.pos + R * (p.lateral * .9f) + F * p.forward - up * p.dip;
            if (f.mode == FighterMode.Neutral && f.guard == GuardLevel.High)
                return basePos + up * (1.62f * s) + F * (.17f * s) + R * (side * .075f * s);
            if (f.mode == FighterMode.Neutral && f.guard == GuardLevel.Low)
                return basePos + up * (1.30f * s) + F * (.20f * s) + R * (side * .12f * s);
            if (f.mode == FighterMode.Blockstun)
                return basePos + up * (1.58f * s) + F * (.14f * s) + R * (side * .08f * s);
            return lead
                ? basePos + up * (1.46f * s) + F * (.31f * s) + R * (side * .10f * s)
                : basePos + up * (1.50f * s) + F * (.19f * s) + R * (side * .12f * s);
        }

        /// <summary>0 at guard, 1 at full extension. Fast acceleration through startup, held through active, eased recovery.</summary>
        public static float Extension(FighterState f, float t)
        {
            if (f.move == null) return 0;
            float su = f.move.startup * f.moveScale, ac = f.move.active * f.moveScale, rc = f.move.recovery * f.moveScale;
            if (t < su) { float k = t / Mathf.Max(su, .001f); return .82f * k * k; }
            if (t < su + ac) return .82f + .18f * ((t - su) / Mathf.Max(ac, .001f));
            float r = Mathf.Clamp01((t - su - ac) / Mathf.Max(rc, .001f));
            return 1 - Smooth(r);
        }

        public static float LimbSide(FighterState f, Limb limb)
            => limb == Limb.LeadHand || limb == Limb.LeadLeg ? f.LeadSide : -f.LeadSide;

        public static bool IsLead(Limb limb) => limb == Limb.LeadHand || limb == Limb.LeadLeg;

        /// <summary>World-space position of the striking surface (knuckles, shin/instep, knee or elbow) at time t.</summary>
        public static Vector3 StrikeTip(FighterState f, float t)
        {
            var m = f.move;
            if (m == null) return GuardHand(f, true);
            float s = f.Scale;
            float e = Extension(f, t);
            float side = LimbSide(f, m.Limb);
            bool lead = IsLead(m.Limb);
            Vector3 F = f.aimDir.sqrMagnitude > .01f ? f.aimDir : f.Forward;
            Vector3 up = Vector3.up;
            float reach = m.reach * s * (f.def != null ? Mathf.Lerp(1, f.def.reach, .6f) : 1f);
            if (m.Context == MoveContext.Stand) reach = Mathf.Min(reach, f.reachLimit);
            switch (m.Path)
            {
                case StrikePath.Straight:
                case StrikePath.ShortPunch:
                {
                    Vector3 o = Shoulder(f, side), g = GuardHand(f, lead);
                    Vector3 target = o + F * reach; target.y = f.aimHeight;
                    Vector3 full = o + (target - o).normalized * reach;
                    return Vector3.Lerp(g, full, e);
                }
                case StrikePath.Hook:
                case StrikePath.Elbow:
                {
                    Vector3 o = Shoulder(f, side), g = GuardHand(f, lead);
                    float start = side * (m.Path == StrikePath.Elbow ? 70f : 88f), end = -side * 12f;
                    float r = reach * (m.Path == StrikePath.Elbow ? 1f : (.72f + .28f * e));
                    Vector3 arc = o + Rotate(F, Mathf.Lerp(start, end, Smooth(e))) * r;
                    arc.y = Mathf.Lerp(g.y, f.aimHeight, Smooth(e * 1.3f));
                    return Vector3.Lerp(g, arc, Mathf.Clamp01(e * 1.8f));
                }
                case StrikePath.Uppercut:
                {
                    Vector3 o = Shoulder(f, side), g = GuardHand(f, lead);
                    Vector3 low = o + F * (.12f * s) + up * (-.40f * s);
                    Vector3 end = o + F * reach; end.y = f.aimHeight + .02f;
                    float k = e;
                    Vector3 a = Vector3.Lerp(g, low, k), b = Vector3.Lerp(low, end, k);
                    return Vector3.Lerp(a, b, k);
                }
                case StrikePath.Roundhouse:
                case StrikePath.LowKick:
                {
                    Vector3 hip = Hip(f, side), foot = FootRest(f, lead);
                    float start = side * (m.Path == StrikePath.LowKick ? 92f : 104f), end = -side * 6f;
                    float r = reach * (.55f + .45f * e);
                    Vector3 arc = Flat(hip) + Rotate(F, Mathf.Lerp(start, end, Smooth(e))) * r;
                    arc.y = Mathf.Lerp(.18f * s, f.aimHeight, Smooth(e * 1.15f));
                    return Vector3.Lerp(foot + up * .05f, arc, Mathf.Clamp01(e * 2.2f));
                }
                case StrikePath.Knee:
                {
                    // Build 010: a knee to the head (the flying knee, the knee into a shot) drives the hips in and goes to the head it was aimed
                    // at, as high as the leap carries it
                    bool head = m.Level == StrikeLevel.Head && m.Context == MoveContext.Stand;
                    Vector3 hip = Hip(f, side) + up * f.air, foot = FootRest(f, lead) + up * f.air;
                    Vector3 kneeHigh = hip + F * ((head ? .52f : .40f) * s) + up * (.22f * s);
                    if (head) kneeHigh.y = Mathf.Clamp(f.aimHeight, hip.y + .10f * s, hip.y + .75f * s);
                    return Vector3.Lerp(foot + up * (.48f * s), kneeHigh, e);
                }
                case StrikePath.Push:
                {
                    // Build 019: the teep. The lead knee comes up with the foot tucked under it, then the sole drives straight out at the belly
                    Vector3 hip = Hip(f, side), foot = FootRest(f, lead);
                    Vector3 chamber = Flat(hip) + F * (.24f * s); chamber.y = hip.y - .14f * s;
                    Vector3 full = Flat(hip) + F * reach; full.y = f.aimHeight;
                    return e < .45f ? Vector3.Lerp(foot + up * .05f, chamber, Smooth(e / .45f)) : Vector3.Lerp(chamber, full, Smooth((e - .45f) / .37f)); // full stretch as it starts to land (.82)
                }
                case StrikePath.Spin:
                {
                    // Build 010: the spinning back fist. The arm comes round straight with the turn of the body and whips in from the other
                    // side than a hook from that hand would (the back of the fist leads)
                    Vector3 o = Shoulder(f, side), g = GuardHand(f, lead);
                    float start = -side * 100f, end = side * 14f;
                    Vector3 arc = Flat(f.pos) + Rotate(F, Mathf.Lerp(start, end, Smooth(e))) * (reach + .20f * s);
                    arc.y = Mathf.Lerp(o.y, f.aimHeight, Smooth(e));
                    return Vector3.Lerp(g, arc, Mathf.Clamp01(e * 1.6f));
                }
                case StrikePath.GroundPunch:
                case StrikePath.GroundElbow:
                {
                    Vector3 o = Shoulder(f, side);
                    Vector3 cocked = o + up * (m.Path == StrikePath.GroundElbow ? .34f : .16f) * s + F * (.05f * s);
                    Vector3 target = f.pos + F * (reach * .9f); target.y = f.aimHeight;
                    return Vector3.Lerp(cocked, target, e);
                }
            }
            return GuardHand(f, lead);
        }

        /// <summary>Hurtbox centre the attacker aims at when a strike starts.</summary>
        public static Vector3 TargetPoint(FighterState target, StrikeLevel level)
        {
            switch (level)
            {
                case StrikeLevel.Head: return HeadCenter(target);
                case StrikeLevel.Body:
                {
                    ChestSegment(target, out var a, out var b);
                    return Vector3.Lerp(a, b, .55f);
                }
                default:
                {
                    LegSegment(target, true, out var a, out var b);
                    return Vector3.Lerp(a, b, .55f);
                }
            }
        }

        public static float SegmentSegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            if (a <= 1e-6f && e <= 1e-6f) return (p1 - p2).magnitude;
            if (a <= 1e-6f) { s = 0; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-6f) { t = 0; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2), denom = a * e - b * b;
                    s = denom != 0 ? Mathf.Clamp01((b * f - c * e) / denom) : 0;
                    t = (b * s + f) / e;
                    if (t < 0) { t = 0; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1) { t = 1; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            return ((p1 + d1 * s) - (p2 + d2 * t)).magnitude;
        }

        public static float PointSegmentDistance(Vector3 p, Vector3 a, Vector3 b)
            => SegmentSegmentDistance(p, p, a, b);

        /// <summary>Swept-sphere test of the strike tip against the hurtbox for the move's level.</summary>
        public static bool TraceHit(FighterState attacker, FighterState target, Vector3 from, Vector3 to, out Vector3 point)
        {
            var m = attacker.move;
            float r = m.radius * attacker.Scale;
            point = to;
            switch (m.Level)
            {
                case StrikeLevel.Head:
                {
                    Vector3 h = HeadCenter(target);
                    if (SegmentSegmentDistance(from, to, h, h) <= HeadRadius * target.Scale + r) { point = h; return true; }
                    return false;
                }
                case StrikeLevel.Body:
                {
                    ChestSegment(target, out var a, out var b);
                    if (SegmentSegmentDistance(from, to, a, b) <= ChestRadius * target.Scale + r) { point = Vector3.Lerp(a, b, .5f); return true; }
                    return false;
                }
                default:
                {
                    for (int i = 0; i < 2; i++)
                    {
                        LegSegment(target, i == 0, out var a, out var b);
                        if (SegmentSegmentDistance(from, to, a, b) <= LegRadius * target.Scale + r) { point = Vector3.Lerp(a, b, .5f); return true; }
                    }
                    // A raised check blocks the lane the shin was standing in, not only the shin itself.
                    if (target.mode == FighterMode.Check)
                    {
                        LegSegment(target, true, out var ra, out var rb, false);
                        if (SegmentSegmentDistance(from, to, ra, rb) <= LegRadius * target.Scale + r + .06f) { point = Vector3.Lerp(ra, rb, .45f); return true; }
                    }
                    return false;
                }
            }
        }
    }
}
