using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>Broadcast-style framing that stays on one side of the fighters, tightens for clinch and drops for the ground.</summary>
    public sealed class FightCamera
    {
        public readonly Camera cam;
        Vector3 look, pos;
        float side = 1, shake, fovKick;
        bool init;

        public enum Shot { Broadcast, ReplayLow, ReplayHigh, ReplayShoulder, Intro, Menu, WalkoutA, WalkoutB, Finish, WalkWide, WalkTrack, Stage, FaceOff, Doctor, Verdict }
        /// <summary>Build 014, "and the winner": between the winner's chest and the referee's, as the hand goes up.</summary>
        public Vector3 verdictAt;
        /// <summary>Build 014, the face-off: 0 a low profile two-shot creeping in, 1 over B's shoulder onto A's face, 2 over A's onto B's.</summary>
        public int faceOffBeat;
        /// <summary>Build 014, the doctor's look: the head being looked at, the way the fighter faces, and the side of the cut on their own
        /// face (-1 left, +1 right, 0 the nose).</summary>
        public Vector3 doctorHead, doctorFacing = Vector3.forward;
        public int doctorSide;
        /// <summary>The side of the fighter's face the close-up is on (their own right +1, left -1): the cut's, or the broadcast's for the nose.</summary>
        public float DoctorShotSide => doctorSide == 0 ? side : doctorSide;
        float sway;
        /// <summary>Build 007 ramp walkouts: which fighter walks (0 = a, 1 = b) and where their ramp meets the cage stage.</summary>
        public int walker;
        /// <summary>Replays, second camera: what it looks at and from which side (ReplayScout finds both).</summary>
        public Vector3 replayFocus, replayCrown, replayDir = Vector3.back;
        public Vector3 walkEnd, walkLead;
        /// <summary>Build 007 create-a-fighter: the free part of the screen (viewport 0..1) fighter A stands in, the heights
        /// above the mat that have to fit in it, the width they need, and the side of the fighter the camera works from.</summary>
        public Rect stageArea = new Rect(0, 0, 1, 1);
        public float stageLow = -.07f, stageHigh = 2f, stageWide = 1.15f;
        public Vector3 stageSide = Vector3.back;
        /// <summary>Main menu: where the camera is in its swing (0 and pi are the middle). It uses stageArea as well.</summary>
        public float menuTurn;
        float menuAt; // how far it stands to the side now, in radians

        public FightCamera(Camera c) { cam = c; }
        Shot lastShot = Shot.Broadcast;
        /// <summary>Hard cuts so far (tests).</summary>
        public int Cuts { get; private set; }
        /// <summary>The last Update jumped the camera (a cut or a snap).</summary>
        public bool JustCut { get; private set; }
        float lastShotTime;
        /// <summary>Where the shot is looking (depth-of-field focus).</summary>
        public Vector3 Focus => lastShot == Shot.Finish ? finishFocus : look;

        /// <summary>Build 019: shake as trauma. A blow adds trauma by its strength (the old amounts .012 .. .12 m map to 0 .. 1); the camera moves
        /// by trauma squared and the trauma drains at a steady rate, so a knockout rocks the picture and eases off while a parried jab barely
        /// stirs it. SCREEN SHAKE in Settings scales it, to nothing when OFF.</summary>
        public void Shake(float amount) { trauma = Mathf.Min(1f, Mathf.Max(trauma, amount / ShakeFull)); }
        public const float ShakeFull = .12f, ShakeMax = .15f, TraumaDrain = 1.6f;
        float trauma;
        /// <summary>Tests: how far the camera is thrown now (m), before the comfort setting.</summary>
        public float ShakeNow => trauma * trauma * ShakeMax;
        /// <summary>Build 017: the director says when a man is pinned on the fence; the low cage-side angle eases in and out.</summary>
        public bool CagePinned;
        float cageLow;
        public float CageLow => cageLow;
        public void Punch(float fov) { fovKick = Mathf.Max(fovKick, fov); }
        public void Snap() { init = false; }
        int lastWalker;

        public void Update(FighterState a, FighterState b, GroundState ground, float dt, Shot shot, float shotTime = 0)
        {
            Vector3 pa = a.pos, pb = b.pos;
            Vector3 mid = (pa + pb) * .5f;
            Vector3 axis = CombatGeometry.Flat(pb - pa);
            float sep = axis.magnitude;
            if (sep < .05f) axis = a.Forward; else axis /= sep;
            Vector3 perp = CombatGeometry.RightOf(axis);
            if (init)
            {
                float cur = Vector3.Dot(CombatGeometry.Flat(pos - mid), perp);
                if (Mathf.Abs(cur) > .4f) side = Mathf.Sign(cur);
            }
            else side = 1f; // fighter A (the player, left HUD bar) starts on screen-left

            bool grounded = ground != null || a.mode == FighterMode.Takedown || b.mode == FighterMode.Takedown ||
                            a.mode == FighterMode.KO && a.offMat != GrappleRole.None || b.mode == FighterMode.KO && b.offMat != GrappleRole.None; // stopped on the mat
            bool clinch = a.mode == FighterMode.Clinch;
            bool down = a.IsDown || b.IsDown;
            // Build 007: the broadcast shot is framed, not set at a fixed distance. It wants a little more room than Build 006
            // (whose 2.9 m minimum cut the tall fighters' heads off under the HUD bars on a phone), keeps the camera inside the
            // fence by swinging toward the open cage, and widens the lens when there is still no room to back out.
            // Build 009: the owner's reference picture: a step closer and half a metre higher, looking down on the pair so the bright canvas fills the
            // lower half and the stands show over the far fence (at chest height the far half of the picture was the dark arena behind the cage)
            float headTop = 1.80f * Mathf.Max(a.Scale, b.Scale) + .16f;
            float want = Mathf.Clamp(2.35f + sep * .85f, 3.0f, 5.2f);
            float height = Height, lookY = headTop * .5f + .14f;
            if (clinch) { want = 3.0f; height = Height - .05f; }
            // Build 017: pinned on the fence (or walking up it) the camera comes down low by the cage, side on along it: the fence, his back on it
            cageLow = Mathf.MoveTowards(cageLow, shot == Shot.Broadcast && CagePinned ? 1f : 0f, dt * 1.2f);
            if (cageLow > 0f) { float k = CombatGeometry.Smooth(cageLow); height = Mathf.Lerp(height, Height - .62f, k); want -= .25f * k; }
            bool held = a.mode == FighterMode.Submission;
            if (held && ground == null) { want = 3.0f; height = Height - .05f; lookY = 1.05f; } // Build 008: the guillotine
            want *= Comfort.CameraScale; height -= (1f - Comfort.CameraScale) * .35f; // Build 019: CAMERA close / wide (a closer camera also stands a little lower)
            if (grounded)
            {
                // the kneeling fighter's head stays under the callouts. A takedown is framed standing first and follows the two of them down
                float low = Mathf.Min(Lowered(a), Lowered(b));
                want = Mathf.Lerp(want, 3.1f, low); height = Mathf.Lerp(height, 2.3f, low); lookY = Mathf.Lerp(lookY, .56f, low);
            }
            if (down) { lookY = Mathf.Min(lookY, .75f); }
            if (held) want = Mathf.Lerp(want, want * .84f, CombatGeometry.Smooth(a.modeTime / 2.5f)); // Build 008: the camera leans in on a hold

            Vector3 baseDir = perp * side;
            if (shot == Shot.Broadcast)
            {
                float bestAng = 0, bestScore = float.MinValue;
                for (int k = 0; k < SwingSteps.Length; k++)
                {
                    float ang = SwingSteps[k];
                    float room = RoomInside(mid, Quaternion.AngleAxis(ang, Vector3.up) * baseDir, CageRoom);
                    float score = Mathf.Min(room, want) * 10f - Mathf.Abs(ang) * .02f + (Mathf.Abs(ang - swing) < 6f ? .3f : 0f);
                    if (score > bestScore) { bestScore = score; bestAng = ang; }
                }
                swing = init ? Mathf.MoveTowards(swing, bestAng, 45f * dt) : bestAng;
            }
            else swing = Mathf.MoveTowards(swing, 0, 90f * dt);
            Vector3 camDir = Quaternion.AngleAxis(swing, Vector3.up) * baseDir;
            float dist = Mathf.Min(want, Mathf.Max(1.6f, RoomInside(mid, camDir, CageRoom)));
            // between the fighters and the fence there is no room to back out: the camera goes up like a crane and looks down on them (at eye height, a step
            // away, not even the widest lens showed their feet)
            float tight = want - dist;
            height += Mathf.Min(1.9f, tight * .35f + Mathf.Max(0, tight - .9f) * .8f);

            Vector3 targetLook = mid + Vector3.up * lookY;
            Vector3 target = mid + camDir * dist + Vector3.up * height - axis * .15f;
            float fov = BaseFov;
            int n = 0;
            if (shot == Shot.Broadcast)
            {
                AddKeys(a, axis, camDir, ref n); AddKeys(b, axis, camDir, ref n);
                float need = NeededTan(target, targetLook, n, cam.aspect, out float top, out float bottom);
                // heads belong under the callouts. Close up (by the fence, or over a fallen fighter) the aim rises first, as far as the feet
                // allow, and the lens opens for what is left: opening alone ran into its limit with the heads behind the callout
                // (and it goes down for the feet, when the camera looks down on them by the fence)
                float half = Mathf.Tan(BaseFov * .5f * Mathf.Deg2Rad), over = top - TopRoom * half, under = bottom - BottomRoom * half;
                float even = (BottomRoom * top - TopRoom * bottom) / (TopRoom + BottomRoom); // up by this much, heads and feet are equally close to their limits
                float shift = over > 0 && even > 0 ? Mathf.Min(over, even) : under > 0 && even < 0 ? -Mathf.Min(under, -even) : 0;
                if (shift != 0)
                {
                    targetLook += Vector3.up * (shift * CombatGeometry.Flat(targetLook - target).magnitude);
                    need = NeededTan(target, targetLook, n, cam.aspect, out top, out bottom);
                }
                fov = Mathf.Clamp(2f * Mathf.Atan(need) * Mathf.Rad2Deg, BaseFov, MaxFov);
            }
            switch (shot)
            {
                case Shot.Menu:
                    MenuShot(a, b, mid, dt, out target, out targetLook, out fov);
                    break;
                case Shot.Intro:
                {
                    // crane sweep round both fighters while the referee brings them together
                    float k = CombatGeometry.Smooth(Mathf.Clamp01(shotTime / 1.8f));
                    Vector3 from = Quaternion.AngleAxis(-20f * side, Vector3.up) * (perp * side);
                    Vector3 dirTo = Vector3.Slerp(from, perp * side, k);
                    target = mid + dirTo * (dist + 1.5f - k * 1.5f) + Vector3.up * Mathf.Lerp(2.15f, height, k);
                    targetLook = mid + Vector3.up * Mathf.Lerp(1.25f, lookY, k);
                    fov = Mathf.Lerp(46f, 42f, k);
                    break;
                }
                case Shot.WalkoutA:
                case Shot.WalkoutB:
                {
                    // slow push-in on one fighter from in front, low and a little off-axis
                    var f = shot == Shot.WalkoutA ? a : b;
                    var o = shot == Shot.WalkoutA ? b : a;
                    Vector3 face = CombatGeometry.Flat(o.pos - f.pos).normalized;
                    if (face.sqrMagnitude < .5f) face = f.Forward;
                    Vector3 off = CombatGeometry.RightOf(face) * (shot == Shot.WalkoutA ? .55f : -.55f);
                    float k = Mathf.Clamp01(shotTime / 2.3f);
                    target = f.pos + face * Mathf.Lerp(2.3f, 1.55f, k) + off + Vector3.up * Mathf.Lerp(1.15f, 1.35f, k);
                    targetLook = f.pos + Vector3.up * 1.42f;
                    fov = 36;
                    break;
                }
                case Shot.WalkWide:
                {
                    // on the ramp near its foot, a long lens up the ramp: the fighter comes out of the screen stage toward
                    // the lens (on the centre line, so the ramp's side barriers never cut across them). It drifts back to the
                    // ramp's foot, tilts up and widens as they come closer: raised gloves stay under the event title
                    var f = walker == 0 ? a : b;
                    Vector3 back = CombatGeometry.Flat(f.pos - walkEnd);
                    back = back.sqrMagnitude > .01f ? back.normalized : -f.Forward;
                    Vector3 rt = CombatGeometry.RightOf(back) * (walker == 0 ? -1f : 1f); // toward the gap between the ramps
                    float k = CombatGeometry.Smooth(Mathf.Clamp01(shotTime / 2.2f));
                    target = walkEnd + back * Mathf.Lerp(1.45f, .2f, k) + rt * .28f + Vector3.up * Mathf.Lerp(1.42f, 1.58f, k);
                    targetLook = f.pos + Vector3.up * Mathf.Lerp(1.3f, 1.45f, k) * f.Scale;
                    fov = Mathf.Lerp(29f, 32f, k);
                    break;
                }
                case Shot.WalkTrack:
                {
                    // leading steadicam: backs down the ramp in front of the fighter, a little off-axis, and stops just past
                    // the ramp's foot (the director sets walkLead) so the shot tightens as they arrive
                    var f = walker == 0 ? a : b;
                    Vector3 rt = CombatGeometry.RightOf(f.Forward) * (walker == 0 ? -1f : 1f);
                    target = walkLead + rt * .55f + Vector3.up * 1.52f * f.Scale;
                    targetLook = f.pos + Vector3.up * 1.38f * f.Scale + f.Forward * .15f;
                    fov = 36;
                    break;
                }
                case Shot.Stage:
                {
                    // the lens looks straight at the stage and slides sideways to put the fighter in the free part of the
                    // screen: turning the camera instead would lean and stretch a figure that stands off centre
                    float asp = Mathf.Max(.5f, cam.aspect), nx = (stageArea.center.x - .5f) * 2f * asp, ny = (stageArea.center.y - .5f) * 2f;
                    // half the height of the picture where the fighter stands, in meters
                    float half = Mathf.Max((stageHigh - stageLow) / (2f * Mathf.Max(.2f, stageArea.height)), stageWide / (2f * asp * Mathf.Max(.1f, stageArea.width)));
                    // the camera goes back as far as that takes; where the fence is in the way (a tablet) the lens gets wider instead
                    const float room = 4.12f;
                    float tan = Mathf.Max(Mathf.Tan(16f * Mathf.Deg2Rad), half / Mathf.Sqrt(Mathf.Max(1f, room * room - half * half * nx * nx))), d = half / tan;
                    fov = 2f * Mathf.Atan(tan) * Mathf.Rad2Deg;
                    Vector3 from = CombatGeometry.Flat(stageSide).normalized, rt = Vector3.Cross(Vector3.up, -from);
                    target = a.pos + Vector3.up * ((stageLow + stageHigh) * .5f) + from * d - rt * (nx * half) - Vector3.up * (ny * half);
                    targetLook = target - from * d;
                    break;
                }
                case Shot.Finish:
                {
                    // a low, slow move round the finish while it plays in slow motion, planned on the cut
                    var won = finishWinner == 0 ? a : finishWinner == 1 ? b : a.IsDown ? b : a; var lost = won == a ? b : a;
                    if (!init || shot != lastShot || shotTime + 1e-4f < lastShotTime) PlanFinish(won, lost, init ? CombatGeometry.Flat(pos - mid) : perp * side);
                    float way = CombatGeometry.Smooth(shotTime / FinishMove), fell = lost.offMat != GrappleRole.None || lost.mode == FighterMode.Submission ? 1f : CombatGeometry.Smooth(lost.modeTime / 1.1f);
                    Vector3 body = lost.pos + finishLies * (.35f * fell);
                    target = FinishSpot(won.pos, body, Vector3.Slerp(finishFrom, finishTo, way), way);
                    Vector3 eye = target;
                    // as wide as it takes to see the winner from the feet to the raised gloves and the beaten fighter on the mat. The black bars
                    // cover a tenth of the picture at the top and at the bottom, and "KNOCKOUT!" stands under the upper one for a second
                    float raised = won.mode == FighterMode.Victory ? CombatGeometry.Smooth(won.modeTime / .7f) : 0f;
                    float Far(Vector3 p) => Mathf.Max(1f, CombatGeometry.Flat(p - eye).magnitude);
                    Vector3 ahead = CombatGeometry.Flat((won.pos + body) * .5f - eye).normalized, beside = CombatGeometry.RightOf(ahead);
                    float left = 0, right = 0, near = Far(won.pos);
                    void Wide(Vector3 p, float r)
                    {
                        Vector3 d = CombatGeometry.Flat(p - eye); float at = Mathf.Atan2(Vector3.Dot(d, beside), Mathf.Max(.2f, Vector3.Dot(d, ahead))), half = r / Mathf.Max(1f, d.magnitude);
                        left = Mathf.Min(left, at - half); right = Mathf.Max(right, at + half);
                    }
                    Wide(won.pos, .4f); Wide(lost.pos, Mathf.Lerp(.4f, .25f, fell)); Wide(lost.pos + finishLies * fell, .15f); Wide(lost.pos - finishLies * (1.1f * fell), .1f);
                    near = Mathf.Min(near, Mathf.Min(Far(lost.pos), Mathf.Min(Far(lost.pos + finishLies * fell), Far(lost.pos - finishLies * (1.1f * fell)))));
                    float hi = Mathf.Max(Mathf.Atan((Mathf.Lerp(1.95f, 2.45f, raised) * won.Scale - eye.y) / Far(won.pos)), Mathf.Atan((Topples(lost) * lost.Scale - eye.y) / Far(body)));
                    float lo = -Mathf.Atan(eye.y / Mathf.Max(.8f, near - .25f)), turn = (left + right) * .5f;
                    fov = Fit(hi, lo, Mathf.Lerp(.58f, .78f, CombatGeometry.Smooth((shotTime - .9f) / .8f)), .73f, (right - left) * .5f, cam.aspect, 44f, 64f, out float aim);
                    Vector3 to = ahead * Mathf.Cos(turn) + beside * Mathf.Sin(turn); float reach = Far((won.pos + body) * .5f);
                    targetLook = eye + to * reach + Vector3.up * (reach * Mathf.Tan(aim));
                    finishFocus = Vector3.Lerp(targetLook, won.pos + Vector3.up * 1.3f, CombatGeometry.Smooth((shotTime - 1.5f) / .9f)); // the focus goes to the winner
                    break;
                }
                case Shot.FaceOff:
                {
                    // Build 014: nose to nose. The two-shot from the side the broadcast works from, low enough to look a little up at them
                    float ha = 1.66f * a.Scale, hb = 1.66f * b.Scale;
                    if (faceOffBeat == 0)
                    {
                        float k = CombatGeometry.Smooth(shotTime / 2.6f);
                        target = mid + perp * (side * Mathf.Lerp(2.05f, 1.7f, k)) + Vector3.up * 1.42f;
                        targetLook = mid + Vector3.up * ((ha + hb) * .5f - .06f);
                        fov = Mathf.Lerp(36f, 32f, k);
                    }
                    else
                    {
                        bool onA = faceOffBeat == 1;
                        Vector3 me = onA ? pb : pa, them = onA ? pa : pb;
                        float hMe = onA ? hb : ha, hThem = onA ? ha : hb;
                        Vector3 back = CombatGeometry.Flat(me - them);
                        back = back.sqrMagnitude > 1e-4f ? back.normalized : (onA ? axis : -axis);
                        // wide of the near head (it fills the edge of the picture, out of focus), so the face across is clear of it: 18 degrees
                        // between them from here, 6 between the edges at a gap of .32 (at .5 back and .55 out the near head and shoulder of a
                        // heavyweight hid a flyweight's face). Nearer the height of the face across than of the near head.
                        float k = CombatGeometry.Smooth(shotTime / 1.6f);
                        target = me + back * .35f + perp * (side * .75f) + Vector3.up * (Mathf.Lerp(hThem, hMe, .3f) - .02f);
                        targetLook = them + Vector3.up * (hThem - .02f);
                        fov = Mathf.Lerp(27f, 25f, k);
                    }
                    break;
                }
                case Shot.Verdict:
                {
                    // Build 014: the referee raising the winner's hand, from where the broadcast was, close and a little low, creeping in
                    Vector3 from = CombatGeometry.Flat(pos - verdictAt);
                    from = from.sqrMagnitude > .01f ? from.normalized : -axis;
                    float k = CombatGeometry.Smooth(shotTime / 3.4f);
                    target = KeepInside(verdictAt + from * Mathf.Lerp(3.1f, 2.6f, k) + Vector3.up * .08f);
                    targetLook = verdictAt + Vector3.up * .12f;
                    fov = Mathf.Lerp(36f, 32f, k);
                    break;
                }
                case Shot.Doctor:
                {
                    // Build 014: close on the cut, from its side and a little in front, while the doctor (in front of the fighter) looks
                    Vector3 face = CombatGeometry.Flat(doctorFacing);
                    face = face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.forward;
                    Vector3 own = CombatGeometry.RightOf(face);
                    float sd = DoctorShotSide, k = CombatGeometry.Smooth(shotTime / 3.5f);
                    Vector3 dir = (face * Mathf.Cos(55f * Mathf.Deg2Rad) + own * (sd * Mathf.Sin(55f * Mathf.Deg2Rad))).normalized;
                    target = doctorHead + dir * Mathf.Lerp(1.05f, .86f, k) + Vector3.up * .04f;
                    targetLook = doctorHead + own * (sd * .03f) + Vector3.up * .02f;
                    fov = Mathf.Lerp(31f, 27f, k);
                    break;
                }
                case Shot.ReplayLow:
                    target = KeepInside(mid + perp * (side * 2.6f) + axis * .7f + Vector3.up * .55f);
                {
                    // both from the feet to the top of the head, between the black bars (a fixed lens cut the tall fighters' heads off)
                    float up = -1f, foot = 0f;
                    for (int i = 0; i < 2; i++)
                    {
                        var s = i == 0 ? a : b;
                        float off = Mathf.Max(1f, CombatGeometry.Flat(s.pos - target).magnitude);
                        float tall = s.mode == FighterMode.Submission ? HoldTall(s, out _) : s.mode == FighterMode.Ground ? Mathf.Lerp(s.role == GrappleRole.Top ? 1.45f : .6f, 1.92f, s.upright) : s.mode == FighterMode.OnBack ? .9f : s.IsDown ? Topples(s) : s.mode == FighterMode.Victory ? Mathf.Lerp(1.92f, 2.45f, CombatGeometry.Smooth(s.modeTime / .7f)) : 1.92f;
                        up = Mathf.Max(up, Mathf.Atan((tall * s.Scale - target.y) / off)); foot = Mathf.Min(foot, -Mathf.Atan(target.y / off));
                    }
                    fov = Fit(up, foot, .80f, .78f, 0f, cam.aspect, 40f, 60f, out float rise);
                    Vector3 over = CombatGeometry.Flat(mid - target);
                    targetLook = new Vector3(mid.x, target.y + over.magnitude * Mathf.Tan(rise), mid.z);
                }
                    break;
                case Shot.ReplayHigh:
                    target = mid - perp * (side * 2.6f) + Vector3.up * 3.3f;
                    targetLook = mid + Vector3.up * .6f; fov = 40;
                    break;
                case Shot.ReplayShoulder:
                    // the side of the winner from which the other one is seen going down (it was a fixed spot behind the winner's
                    // shoulder, and more often than not the winner's back was in the way)
                    target = ReplayScout.Spot(replayFocus, replayDir);
                    targetLook = replayFocus;
                    // a winner who gets up stays in the picture to the top of the head, under the black bar
                    Vector3 spot = KeepInside(target);
                    float Rise(Vector3 p) => Mathf.Atan2(p.y - spot.y, Mathf.Max(.8f, CombatGeometry.Flat(p - spot).magnitude));
                    float above = Mathf.Clamp(Rise(replayCrown) - Rise(replayFocus), .01f, 1f);
                    fov = replayCrown.y < .1f ? ReplayScout.Fov : Mathf.Clamp(Mathf.Atan(Mathf.Tan(above) / .66f) * 2f * Mathf.Rad2Deg, ReplayScout.Fov, 62f);
                    break;
            }
            // Stay inside the fence (posts are at ~4.8 m): the camera works inside the octagon like a modern MMA broadcast rig.
            // When the fighters are near the fence the camera rises instead of backing out through the cage. (The broadcast
            // shot already keeps to CageRoom; this catches the cinematic shots.)
            bool walkShot = shot == Shot.WalkWide || shot == Shot.WalkTrack; // the walkout cameras work out on the ramps
            if (!walkShot) target = KeepInside(target);

            // hard cut into every cinematic shot and whenever a shot restarts (frame-rate independent: the first frame of
            // a shot can already be 0.03 s in at 30 fps); the broadcast and menu cameras glide back instead
            bool restarted = shot == lastShot && (shotTime + 1e-4f < lastShotTime || walkShot && walker != lastWalker);
            lastWalker = walker;
            bool cut = shot != Shot.Broadcast && shot != Shot.Menu && (shot != lastShot || restarted)
                       || shot == Shot.Broadcast && (lastShot == Shot.Doctor || lastShot == Shot.FaceOff); // Build 014: out of a close-up, a cut
            lastShot = shot; lastShotTime = shotTime;
            JustCut = !init || cut;
            if (!init || cut) { pos = target; look = targetLook; fovS = fov; init = true; if (cut) Cuts++; }
            else fovS = shot == Shot.Broadcast || shot == Shot.Menu ? Mathf.Lerp(fovS, fov, 1f - Mathf.Exp(-3.5f * dt)) : shot == Shot.ReplayLow || shot == Shot.Finish ? Mathf.Lerp(fovS, fov, 1f - Mathf.Exp(-8f * dt)) : fov;
            // when the fighters get ahead of the camera, it hurries
            float behind = shot == Shot.Broadcast ? Mathf.Clamp01((LensFor(pos, look, n) - fov - 2f) / 12f) : 0;
            float kp = 1f - Mathf.Exp(-(shot == Shot.Broadcast ? 4.5f + 5f * behind : 2.5f) * dt), kl = 1f - Mathf.Exp(-8f * dt);
            if (shot == Shot.Stage) kp = kl = 1f - Mathf.Exp(-6f * dt); // one rate: the lens glides in and out without swinging
            if (shot == Shot.Finish) kp = kl;
            if (shot == Shot.Menu) kl = kp = 1f - Mathf.Exp(-3.5f * dt);
            pos = Vector3.Lerp(pos, target, kp);
            look = Vector3.Lerp(look, targetLook, kl);
            if (shot == Shot.Broadcast)
            {
                // Fighters who circle fast are ahead of the camera for a moment, and the one who comes closer to it lost their feet at the lower edge. The lens
                // opens at once as far as it takes for what the camera sees from where it really is; after that it closes slowly again
                fovS = Mathf.Max(fovS, Mathf.Min(LensFor(pos, look, n), MaxFov + 8f));
            }
            trauma = Mathf.MoveTowards(trauma, 0, dt * TraumaDrain);
            shake = ShakeNow * Comfort.ShakeGain;
            fovKick = Mathf.MoveTowards(fovKick, 0, dt * 18f);
            Vector3 jitter = shake > 0 ? new Vector3(Mathf.PerlinNoise(Time.time * 37f, 0) - .5f, Mathf.PerlinNoise(0, Time.time * 41f) - .5f, 0) * shake : Vector3.zero;
            // operator sway: a hand-held broadcast camera is never perfectly still (tiny, slow, never in the menus)
            sway += dt;
            float op = shot == Shot.Menu || shot == Shot.Stage ? 0f : 1f;
            Vector3 drift = new Vector3(Mathf.PerlinNoise(sway * .35f, 3.1f) - .5f, Mathf.PerlinNoise(7.7f, sway * .3f) - .5f, 0) * .045f * op;
            Vector3 aimDrift = new Vector3(Mathf.PerlinNoise(sway * .5f, 11f) - .5f, Mathf.PerlinNoise(13f, sway * .45f) - .5f, 0) * .03f * op;
            cam.transform.rotation = Quaternion.LookRotation(look + cam.transform.rotation * aimDrift - pos);
            cam.transform.position = pos + cam.transform.rotation * (jitter + drift);
            cam.fieldOfView = fovS - fovKick * Comfort.ShakeGain; // Build 019: the lens punch is motion too
        }

        /// <summary>The main menu: the camera swings slowly to and fro on the front side of the cage, where the fighters stand in the light and the logo on
        /// the mat reads the right way round. Both of them stand from head to toe in the part of the screen the menu leaves free (stageArea), below the
        /// main event in the top corner. The camera tilts and slides sideways for that, and opens the lens as far as it takes. (It used to circle round
        /// the middle of the cage, half of the time on the dark side and with one fighter behind the menu.)</summary>
        void MenuShot(FighterState a, FighterState b, Vector3 mid, float dt, out Vector3 target, out Vector3 targetLook, out float fov)
        {
            const float Top = .46f, Bottom = .92f, Side = .55f; // how much of half the picture heads and feet may use; half a fighter's width in meters
            const float Beside = .33f; // the slide to the left of the menu takes the camera about this much further round, in radians
            menuTurn += dt * .15f;
            float turn = .8f * Mathf.Sin(menuTurn); // 46 degrees to the left and to the right
            // nobody stands behind the other: the camera stays 37 degrees off the line through both of them, on the side it is on if it can
            Vector3 line = CombatGeometry.Flat(b.pos - a.pos);
            float off = .64f * Mathf.Clamp01((line.magnitude - .4f) * 2f), along = turn + Mathf.Repeat(Mathf.Atan2(-line.x, -line.z) - turn + Mathf.PI * .5f, Mathf.PI) - Mathf.PI * .5f;
            if (Mathf.Abs(turn - along) < off)
            {
                float way = (init ? menuAt : turn) < along ? -off : off;
                turn = Mathf.Abs(along + way) <= 1.15f ? along + way : along - way; // never round to the dark side
            }
            menuAt = init ? Mathf.MoveTowards(menuAt, turn, .5f * dt) : turn;
            Vector3 round = new Vector3(-Mathf.Sin(menuAt - Beside), 0, -Mathf.Cos(menuAt - Beside));
            float l = stageArea.xMin * 2f - 1f, r = stageArea.xMax * 2f - 1f, asp = Mathf.Max(.5f, cam.aspect), away = 3.9f;
            target = targetLook = Vector3.zero; fov = 46f;
            for (int pass = 0; pass < 2; pass++) // the slide can take the camera to the fence: the second time it starts that much closer
            {
                Vector3 eye = round * away + Vector3.up * 2.5f, ahead = CombatGeometry.Flat(mid * .7f - eye).normalized, right = Vector3.Cross(Vector3.up, ahead);
                float da = Mathf.Max(.6f, Vector3.Dot(a.pos - eye, ahead)), db = Mathf.Max(.6f, Vector3.Dot(b.pos - eye, ahead)); // how deep in the picture each one stands
                float xa = Vector3.Dot(a.pos - eye, right), xb = Vector3.Dot(b.pos - eye, right);

                // the angles from the top of the higher head (in the stance) to the nearest foot, half a step in front, and the lens that holds them
                float hi = Mathf.Max(Mathf.Atan2(1.85f * a.Scale - eye.y, da), Mathf.Atan2(1.85f * b.Scale - eye.y, db)), lo = Mathf.Atan2(-eye.y, Mathf.Min(da, db) - .5f);
                float t = Mathf.Tan(Mathf.Clamp(hi - lo, .1f, 1.3f)), tall = (Mathf.Sqrt((Top + Bottom) * (Top + Bottom) + 4f * Top * Bottom * t * t) - Top - Bottom) / (2f * Top * Bottom * t);
                // the same from side to side, for every pair of edges
                float za = da * .94f + .51f, zb = db * .94f + .51f; // along the tilted lens, at the hips
                float Wide(float x0, float z0, float x1, float z1) => (x0 - x1 + 2f * Side) / Mathf.Max(.5f, r * z0 - l * z1);
                float wide = Mathf.Max(Mathf.Max(Wide(xa, za, xa, za), Wide(xb, zb, xb, zb)), Mathf.Max(Wide(xa, za, xb, zb), Wide(xb, zb, xa, za))) / asp;
                float tan = Mathf.Clamp(Mathf.Max(tall, wide), Mathf.Tan(23f * Mathf.Deg2Rad), .75f);

                float up = Mathf.Atan(Top * tan), down = Mathf.Atan(Bottom * tan), tilt = hi - up + (up + down - hi + lo) * .5f; // what is left over goes half above, half below
                float k = tan * asp, slide = (Mathf.Max(xa + Side - r * za * k, xb + Side - r * zb * k) + Mathf.Min(xa - Side - l * za * k, xb - Side - l * zb * k)) * .5f;
                target = eye + right * slide;
                targetLook = target + (ahead * Mathf.Cos(tilt) + Vector3.up * Mathf.Sin(tilt)) * 4.2f;
                fov = 2f * Mathf.Atan(tan) * Mathf.Rad2Deg;
                away = Mathf.Min(away, Mathf.Sqrt(Mathf.Max(9f, 17.2f - slide * slide)));
            }
        }

        // ---- Build 007: the finish
        Vector3 finishFrom = Vector3.back, finishTo = Vector3.back; // from the pair to the lens at the start and at the end of the shot
        Vector3 finishLies;  // from the hips to the head of the beaten fighter, lying
        Vector3 finishFocus;
        /// <summary>Where the winner will stand at the end of the finish (after a stoppage on the mat they get up and step clear).</summary>
        public Vector3 winnerGoes;
        const float FinishMove = 3.6f;

        /// <summary>The finish starts from the side, where the blow reads best, and glides round to the front of the winner with the beaten
        /// fighter at their feet. Every way round is tried against where both will be: room for the lens, nobody in the way, the winner's face
        /// at the end, and no jump across the line the fight was seen from. (The move always went toward the red corner: when the player won,
        /// it ended right behind their back with the head out of the picture.)</summary>
        void PlanFinish(FighterState won, FighterState lost, Vector3 nowDir)
        {
            Vector3 rest = FightSim.FallsTo(lost, out Vector3 head), front = won.Forward, line = CombatGeometry.RightOf(front);
            if (lost.mode == FighterMode.Submission) { rest = lost.pos; head = lost.pos + CombatGeometry.Flat(won.pos - lost.pos).normalized * (.5f * lost.Scale); } // Build 008: tapped, in the hold
            finishLies = CombatGeometry.Flat(head - rest);
            float now = Mathf.Sign(Vector3.Dot(nowDir, line)), best = float.MinValue;
            for (int az = 0; az < 360; az += 15)
                for (int k = 0; k < FinishTurns.Length; k++)
                {
                    Vector3 from = Quaternion.AngleAxis(az, Vector3.up) * front, to = Quaternion.AngleAxis(az + FinishTurns[k], Vector3.up) * front;
                    float score = 0;
                    if (Vector3.Dot(from, line) * now < 0) score -= .7f;
                    if (Vector3.Dot(to, line) * now < 0) score -= .4f;
                    score -= .8f * Mathf.Max(0, Mathf.Abs(Vector3.Dot(from, front)) - .5f);           // the blow from the side
                    for (int i = 0; i < 4; i++)
                    {
                        float t = i / 3f, down = i == 0 ? 0f : i == 1 ? .25f : i == 2 ? .7f : 1f;
                        if (lost.offMat != GrappleRole.None || lost.mode == FighterMode.Submission) down = 1f;
                        Vector3 dir = Vector3.Slerp(from, to, CombatGeometry.Smooth(t)), hips = Vector3.Lerp(lost.pos, rest, down), body = hips + finishLies * (.35f * down), stands = i < 2 ? won.pos : winnerGoes;
                        Vector3 eye = FinishSpot(stands, body, dir, t), toWon = CombatGeometry.Flat(stands - eye), toBody = CombatGeometry.Flat(body - eye);
                        float close = Mathf.Min(toBody.magnitude, Mathf.Min(CombatGeometry.Flat(hips + finishLies * down - eye).magnitude, CombatGeometry.Flat(hips - finishLies * down - eye).magnitude));
                        score -= 1.4f * Mathf.Max(0, 2.5f - toWon.magnitude) + 1.4f * Mathf.Max(0, 1.6f - close) + .5f * (eye.y - FinishHeight); // room for the lens
                        float over = Mathf.Atan(((i < 2 ? 1.95f : 2.45f) * won.Scale - eye.y) / Mathf.Max(.8f, toWon.magnitude)), under = Mathf.Atan(eye.y / Mathf.Max(.5f, Mathf.Min(close, toWon.magnitude) - .25f));
                        score -= .06f * Mathf.Max(0, 2f * Mathf.Atan(Mathf.Tan((over + under) * .5f) / .76f) * Mathf.Rad2Deg - 60f);                // and it has to hold both
                        if (toWon.magnitude < toBody.magnitude || down < .5f) score -= .04f * Mathf.Max(0, 20f - Vector3.Angle(toWon, toBody));   // one hides the other
                        if (i >= 2) score += (i == 3 ? .9f : .4f) * Mathf.Min(.85f, Vector3.Dot(dir, front));                                     // the winner's face
                    }
                    if (score > best) { best = score; finishFrom = from; finishTo = to; }
                }
        }
        static readonly float[] FinishTurns = { -60f, -40f, 40f, 60f };
        /// <summary>How high a fighter who goes down still reaches (for 1.8 m): the head stays up for the first half second of the fall.</summary>
        static float Topples(FighterState s) => s.mode == FighterMode.Submission ? HoldTall(s, out _) : s.offMat != GrappleRole.None ? .5f : Mathf.Lerp(1.95f, .45f, CombatGeometry.Smooth((s.modeTime - .5f) / .55f));

        /// <summary>Build 008: how high a body in a hold reaches (for 1.8 m), and whether it lies along the mat.</summary>
        static float HoldTall(FighterState s, out bool lying)
        {
            bool att = s.HoldAttacker;
            switch (s.hold)
            {
                case SubHold.Guillotine: lying = false; return att ? 1.96f : 1.25f;
                case SubHold.RearNaked: lying = false; return att ? 1.32f : 1.16f;
                case SubHold.Armbar: lying = true; return .55f;
                case SubHold.Triangle: lying = true; return att ? .75f : .95f;
                default: lying = true; return att ? .85f : 1.25f;
            }
        }
        /// <summary>Build 008: who won, for the finish shot (-1: the one who is not down).</summary>
        public int finishWinner = -1;
        const float FinishHeight = .55f;

        static Vector3 FinishSpot(Vector3 won, Vector3 body, Vector3 dir, float way) =>
            KeepInside(CombatGeometry.Flat((won + body) * .5f) + dir * Mathf.Lerp(3.4f, 3.1f, way) + Vector3.up * FinishHeight);

        /// <summary>The lens (vertical angle in degrees) and the aim (elevation in radians) that put everything from lo to hi between two shares of
        /// half the picture's height, and half a width of <paramref name="wide"/> radians into the picture.</summary>
        static float Fit(float hi, float lo, float top, float bottom, float wide, float aspect, float min, float max, out float aim)
        {
            float a = lo, b = hi;
            for (int i = 0; i < 14; i++)
            {
                float m = (a + b) * .5f;
                if (Mathf.Tan(hi - m) * bottom > Mathf.Tan(m - lo) * top) a = m; else b = m;
            }
            float need = Mathf.Max(Mathf.Tan(hi - a) / top, Mathf.Tan(Mathf.Min(1.2f, wide)) / (.94f * aspect));
            float half = Mathf.Clamp(need, Mathf.Tan(min * .5f * Mathf.Deg2Rad), Mathf.Tan(max * .5f * Mathf.Deg2Rad));
            float headAt = hi - Mathf.Atan(top * half), feetAt = lo + Mathf.Atan(bottom * half); // no lower than the first, no higher than the second
            aim = headAt < feetAt ? (headAt + feetAt) * .5f : headAt;
            return 2f * Mathf.Atan(half) * Mathf.Rad2Deg;
        }

        /// <summary>A camera spot moved inside the fence; what it loses in distance it gets in height.</summary>
        public static Vector3 KeepInside(Vector3 spot)
        {
            const float MaxRadius = 4.2f;
            Vector3 flat = CombatGeometry.Flat(spot);
            float excess = flat.magnitude - MaxRadius;
            if (excess > 0) spot = flat.normalized * MaxRadius + Vector3.up * (spot.y + Mathf.Min(excess * .55f, 1.4f));
            spot.y = Mathf.Max(.35f, spot.y);
            return spot;
        }

        // ---- Build 007 framing
        const float TopRoom = .52f, BottomRoom = .84f, SideRoom = .86f, BaseFov = 42f, MaxFov = 64f, CageRoom = 4.15f;
        /// <summary>Build 009: the broadcast camera's height over the canvas when both stand (it was 1.5 m, chest height).</summary>
        public const float Height = 2.05f;
        static readonly float[] SwingSteps = { 0f, 12f, -12f, 24f, -24f, 36f, -36f };
        float swing, fovS = BaseFov;
        readonly Vector3[] keys = new Vector3[14];

        /// <summary>The broadcast lens in use (tests: the framing has to fit both fighters).</summary>
        public float FramingFov => fovS;

        /// <summary>How far the camera can sit from <paramref name="mid"/> along <paramref name="dir"/> and stay inside a circle of radius r.</summary>
        static float RoomInside(Vector3 mid, Vector3 dir, float r)
        {
            Vector3 m = CombatGeometry.Flat(mid), d = CombatGeometry.Flat(dir).normalized;
            float b = Vector3.Dot(m, d), c = m.sqrMagnitude - r * r, disc = b * b - c;
            return disc <= 0 ? 0f : Mathf.Max(0f, -b + Mathf.Sqrt(disc));
        }

        /// <summary>How far a takedown has brought this fighter down: 0 standing, 1 on the mat (and for everything that is no takedown).
        /// They stay on their feet for more than half of it; the fall itself is quick.</summary>
        static float Lowered(FighterState s) =>
            s.mode == FighterMode.Takedown && !s.rolling && !s.downed ? CombatGeometry.Smooth((s.modeTime / Mathf.Max(.1f, s.modeDuration) - .35f) / .6f) : 1f;

        /// <summary>Points that have to stay in the picture: feet, head top and the reach of the arms (or the length of a body on the mat).</summary>
        void AddKeys(FighterState s, Vector3 axis, Vector3 toCam, ref int n)
        {
            if (n + 7 > keys.Length) return;
            bool lying = s.mode == FighterMode.Ground || s.mode == FighterMode.Takedown || s.mode == FighterMode.OnBack || s.IsDown; // Build 012: on the back, feet up
            float h = !lying ? 1.80f * s.Scale + .16f : s.mode == FighterMode.Ground && s.role == GrappleRole.Top ? 1.38f * s.Scale : 1.15f * s.Scale;
            if (s.mode == FighterMode.Ground && s.upright > 0f) h = Mathf.Lerp(h, 1.80f * s.Scale + .16f, s.upright); // Build 012: up the fence
            if (s.mode == FighterMode.Submission) h = (HoldTall(s, out lying) + .1f) * s.Scale; // Build 008
            if (s.mode == FighterMode.Takedown) h = Mathf.Lerp(1.80f * s.Scale + .16f, h, Lowered(s));
            float reach = lying ? .95f : .45f;
            keys[n++] = s.pos + Vector3.up * .03f;
            keys[n++] = s.pos + Vector3.up * h;
            keys[n++] = s.pos + axis * reach + Vector3.up * (lying ? .15f : 1.25f);
            keys[n++] = s.pos - axis * reach + Vector3.up * (lying ? .15f : 1.25f);
            float stance = lying ? reach * .6f : .43f; // how far the feet stand from the middle of the body
            keys[n++] = s.pos + axis * stance + Vector3.up * .03f;
            keys[n++] = s.pos - axis * stance + Vector3.up * .03f;
            // Build 009: the legs of a fighter who is taken down swing out toward the camera, which now stands closer and higher: a foot touched the lower edge
            if (s.mode == FighterMode.Takedown) keys[n++] = s.pos + CombatGeometry.Flat(toCam).normalized * .5f + Vector3.up * .03f;
            // Build 015: so do the legs of the kip-up (AnimatedFighterRig.KipUpClip) before the fighter lands on their feet
            else if (s.mode == FighterMode.GetUp) keys[n++] = s.pos + CombatGeometry.Flat(toCam).normalized * .5f + Vector3.up * .03f;
        }

        /// <summary>The lens (degrees) that just keeps both fighters in the picture from this place, up to its edges.</summary>
        float LensFor(Vector3 camPos, Vector3 lookAt, int n) => 2f * Mathf.Atan(NeededTan(camPos, lookAt, n, cam.aspect, out _, out _, .68f, .91f, .95f)) * Mathf.Rad2Deg;

        /// <summary>tan(vertical half-FOV) needed for every key point to sit inside the picture area (below the HUD bars, off the edges).</summary>
        float NeededTan(Vector3 camPos, Vector3 lookAt, int n, float aspect, out float top, out float bottom, float topRoom = TopRoom, float bottomRoom = BottomRoom, float sideRoom = SideRoom)
        {
            top = bottom = 0;
            Vector3 f = lookAt - camPos;
            if (f.sqrMagnitude < 1e-4f) return Mathf.Tan(BaseFov * .5f * Mathf.Deg2Rad);
            f.Normalize();
            Vector3 r = Vector3.Cross(Vector3.up, f);
            if (r.sqrMagnitude < 1e-4f) r = Vector3.right;
            r.Normalize();
            Vector3 u = Vector3.Cross(f, r);
            float need = 0;
            aspect = Mathf.Max(.5f, aspect);
            for (int i = 0; i < n; i++)
            {
                Vector3 d = keys[i] - camPos;
                float z = Vector3.Dot(d, f);
                if (z < .25f) continue;
                float x = Vector3.Dot(d, r) / z, y = Vector3.Dot(d, u) / z;
                top = Mathf.Max(top, y); bottom = Mathf.Max(bottom, -y);
                need = Mathf.Max(need, Mathf.Abs(x) / (aspect * sideRoom));
            }
            return Mathf.Max(need, Mathf.Max(top / topRoom, bottom / bottomRoom)); // two at a time: the three-value Max makes garbage every frame
        }
    }

    /// <summary>All sounds are synthesised at startup: original, small, no licensed samples.
    /// Build 005 fix: the noise beds (crowd murmur, cheering band, "ooh" reactions) and the whiff whoosh sounded like wind and
    /// were removed. Every clip is peak-normalised (the old ones clipped at full scale) and the whole mix sits lower
    /// (<see cref="Master"/>). The menu theme is <see cref="MenuMusic"/>.</summary>
    public sealed class FightAudio
    {
        const int Rate = 22050;
        /// <summary>Overall level of the fight sound effects.</summary>
        public const float Master = .6f;
        readonly AudioSource[] pool = new AudioSource[12];
        int next;
        readonly AudioClip punch, heavy, body, kick, block, bell, thud, check, boom, slap;
        readonly List<AudioClip> clips = new List<AudioClip>();
        public bool Muted;
        // Build 016: recorded hits (Kenney's Impact Sounds, CC0) on top of the synthesised thump: the leather and skin of a real
        // punch, five takes of each so no two hits sound the same. Missing files leave the synthesised sounds alone.
        AudioClip[] recPunch, recHeavy, recBody, recBlock, recSlap;
        readonly System.Random pick = new System.Random(16);
        /// <summary>Tests: no recorded hits (the synthesised ones only).</summary>
        public static bool DebugNoRecorded;
        public int RecordedCount => (recPunch?.Length ?? 0) + (recHeavy?.Length ?? 0) + (recBody?.Length ?? 0) + (recBlock?.Length ?? 0) + (recSlap?.Length ?? 0);
        bool Recorded => !DebugNoRecorded && RecordedCount > 0;

        static AudioClip[] Takes(AudioClip[] all, string prefix)
        {
            var l = new List<AudioClip>();
            foreach (var c in all) if (c != null && c.name.StartsWith(prefix)) l.Add(c);
            l.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return l.ToArray();
        }

        void PlayTake(AudioClip[] takes, float vol, float pitch, float pan)
        {
            if (takes == null || takes.Length == 0) return;
            Play(takes[pick.Next(takes.Length)], vol, pitch, pan);
        }

        public FightAudio(Transform parent)
        {
            var go = new GameObject("Fight audio");
            go.transform.SetParent(parent, false);
            for (int i = 0; i < pool.Length; i++) { pool[i] = go.AddComponent<AudioSource>(); pool[i].playOnAwake = false; pool[i].spatialBlend = 0; }
            var rnd = new System.Random(7);
            punch = Make("punch", .13f, (t, n) => Mathf.Exp(-t * 38f) * (.55f * n(rnd) * Mathf.Exp(-t * 60f) + .8f * Mathf.Sin(2 * Mathf.PI * 95f * t * (1 - t * 2))));
            heavy = Make("heavy", .24f, (t, n) => Mathf.Exp(-t * 20f) * (.5f * n(rnd) * Mathf.Exp(-t * 45f) + .95f * Mathf.Sin(2 * Mathf.PI * 64f * t * (1 - t * 1.5f))));
            body = Make("body", .22f, (t, n) => Mathf.Exp(-t * 17f) * (.35f * n(rnd) * Mathf.Exp(-t * 30f) + 1.0f * Mathf.Sin(2 * Mathf.PI * 48f * t * (1 - t)) + .25f * Mathf.Sin(2 * Mathf.PI * 130f * t) * Mathf.Exp(-t * 40f)));
            kick = Make("kick", .2f, (t, n) => Mathf.Exp(-t * 26f) * (.9f * n(rnd) * Mathf.Exp(-t * 80f) + .7f * Mathf.Sin(2 * Mathf.PI * 82f * t * (1 - t * 2))));
            block = Make("block", .09f, (t, n) => Mathf.Exp(-t * 55f) * (.75f * n(rnd) + .25f * Mathf.Sin(2 * Mathf.PI * 240f * t)));
            check = Make("check", .14f, (t, n) => Mathf.Exp(-t * 35f) * (.5f * n(rnd) + .6f * Mathf.Sin(2 * Mathf.PI * 140f * t)));
            thud = Make("thud", .40f, (t, n) => Mathf.Exp(-t * 9f) * (.35f * n(rnd) * Mathf.Exp(-t * 20f) + Mathf.Sin(2 * Mathf.PI * 52f * t)));
            boom = Make("boom", 1.6f, (t, n) => Mathf.Exp(-t * 2.4f) * (.9f * Mathf.Sin(2 * Mathf.PI * (52f - t * 14f) * t) + .25f * n(rnd) * Mathf.Exp(-t * 12f)));
            slap = Make("slap", .07f, (t, n) => Mathf.Exp(-t * 75f) * (.85f * n(rnd) + .25f * Mathf.Sin(2 * Mathf.PI * 330f * t))); // Build 008: a hand slapping skin or canvas
            var rec = Resources.LoadAll<AudioClip>("Octagon/Audio/Hits");
            recPunch = Takes(rec, "impactPunch_medium"); recHeavy = Takes(rec, "impactPunch_heavy"); recBody = Takes(rec, "impactSoft_heavy");
            recBlock = Takes(rec, "impactSoft_medium"); recSlap = Takes(rec, "impactGeneric_light");
            rattle = MakeRattle(); // Build 017
            step = Make("step", .09f, (t, n) => Mathf.Exp(-t * 48f) * (.55f * n(rnd) * Mathf.Exp(-t * 20f) + .6f * Mathf.Sin(2 * Mathf.PI * 105f * t))); // Build 019
            heart = Make("heart", .42f, (t, n) => // Build 019: made with the others, never in the middle of a fight
                Mathf.Exp(-t * 30f) * Mathf.Sin(2 * Mathf.PI * 46f * t) +
                (t > .17f ? .7f * Mathf.Exp(-(t - .17f) * 34f) * Mathf.Sin(2 * Mathf.PI * 40f * (t - .17f)) : 0f));
            bell = Make("bell", 1.8f, (t, n) => Mathf.Exp(-t * 2.2f) * (.55f * Mathf.Sin(2 * Mathf.PI * 880f * t) + .30f * Mathf.Sin(2 * Mathf.PI * 2420f * t) * Mathf.Exp(-t * 3f) + .18f * Mathf.Sin(2 * Mathf.PI * 4750f * t) * Mathf.Exp(-t * 6f)));
        }

        delegate float Gen(float t, System.Func<System.Random, float> noise);

        AudioClip rattle;
        /// <summary>Build 017: chain-link shaken by a body: the post's dull knock under a jingle of wire on wire that dies away.</summary>
        AudioClip MakeRattle()
        {
            var rnd = new System.Random(17);
            const float seconds = .75f;
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            // the knock of the post and the panel
            for (int i = 0; i < n; i++) { float t = i / (float)Rate; data[i] += Mathf.Exp(-t * 14f) * .8f * Mathf.Sin(2 * Mathf.PI * (88f - 20f * t) * t); }
            // the links: short metallic pings, dense at first, thinning out as the fence settles
            for (int k = 0; k < 140; k++)
            {
                float at = Mathf.Pow((float)rnd.NextDouble(), 1.8f) * (seconds - .08f);
                float f = 1800f + (float)rnd.NextDouble() * 4200f, f2 = f * (1.37f + (float)rnd.NextDouble() * .3f);
                float amp = (.25f + (float)rnd.NextDouble() * .35f) * Mathf.Exp(-at * 3.2f);
                int s0 = (int)(at * Rate), len = (int)(.05f * Rate);
                for (int j = 0; j < len && s0 + j < n; j++)
                {
                    float t = j / (float)Rate;
                    data[s0 + j] += amp * Mathf.Exp(-t * 90f) * (Mathf.Sin(2 * Mathf.PI * f * t) + .5f * Mathf.Sin(2 * Mathf.PI * f2 * t));
                }
            }
            return Store("rattle", data);
        }

        AudioClip heart, step;
        /// <summary>Build 019: a bare foot set down on the canvas: a soft brush and a low touch, well under the hits.</summary>
        public void Step(float pan) => Play(step, .16f, .9f + Random.value * .2f, pan);
        /// <summary>Build 019: one heartbeat, lub-dub, low and soft: the danger warning when the player is close to being finished.</summary>
        public void Heartbeat(float vol)
        {
            Play(heart, Mathf.Clamp01(vol), 1f);
        }

        /// <summary>Build 017: a body into the fence (vol by how hard).</summary>
        public void Fence(float vol, float pan) => Play(rattle, Mathf.Clamp01(vol), .92f + Mathf.Clamp01(vol) * .12f, pan);

        AudioClip Make(string name, float seconds, Gen g)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            float lp = 0;
            System.Func<System.Random, float> noise = r => { lp += ((float)r.NextDouble() * 2 - 1 - lp) * .35f; return lp * 2.2f; };
            for (int i = 0; i < n; i++) data[i] = g(i / (float)Rate, noise);
            return Store(name, data);
        }

        /// <summary>Peak-normalises to 0.9 (no clipped, distorted hits) and keeps the clip for <see cref="Levels"/>.</summary>
        AudioClip Store(string name, float[] data)
        {
            float peak = 1e-4f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float k = .9f / peak;
            for (int i = 0; i < data.Length; i++) data[i] *= k;
            var clip = AudioClip.Create("Octagon " + name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            clips.Add(clip);
            return clip;
        }

        void Play(AudioClip c, float vol, float pitch = 1, float pan = 0)
        {
            if (Muted || c == null) return;
            var s = pool[next]; next = (next + 1) % pool.Length;
            s.pitch = pitch * (.94f + Random.value * .12f); s.volume = vol * Master * SoundMix.Hits; s.clip = c; s.panStereo = Mathf.Clamp(pan, -.7f, .7f); s.Play();
        }

        /// <summary>Build 007: a body lands on the canvas.</summary>
        public void Mat(float vol, float pan) => Play(thud, vol, 1f, pan);
        /// <summary>Build 008: one slap of a hand that taps out.</summary>
        public void Tap(float pan) { if (Recorded) PlayTake(recSlap, .5f, 1f, pan); else Play(slap, .42f, 1f, pan); }
        /// <summary>Walkout / finish sub boom.</summary>
        public void Boom(float vol = .7f) => Play(boom, vol, 1f);
        /// <summary>Stereo position of a world point on screen (-1 left .. 1 right).</summary>
        public static float Pan(Camera cam, Vector3 p) => cam != null ? Mathf.Clamp(cam.WorldToViewportPoint(p).x * 2f - 1f, -1f, 1f) * .6f : 0f;

        public void OnEvent(FightEvent e, float pan = 0)
        {
            switch (e.type)
            {
                case FightEventType.Hit:
                case FightEventType.Counter:
                {
                    bool big = e.damage >= 8 || e.counter;
                    bool isKick = e.move != null && e.move.IsKick;
                    bool toBody = e.move != null && e.move.Level == StrikeLevel.Body;
                    var c = isKick ? kick : toBody ? body : big ? heavy : punch;
                    if (Recorded)
                    {
                        // the recorded crack on top, the synthesised thump under it for the weight
                        Play(c, big ? .55f : .38f, isKick ? .9f : 1f, pan);
                        PlayTake(isKick ? recHeavy : toBody ? recBody : big ? recHeavy : recPunch, big ? 1f : .8f, isKick ? .86f : toBody ? .92f : 1f, pan);
                    }
                    else Play(c, big ? .9f : .65f, isKick ? .9f : 1f, pan);
                    break;
                }
                case FightEventType.Blocked:
                    if (Recorded) { PlayTake(recBlock, .6f, 1.05f, pan); Play(block, .25f, 1, pan); } else Play(block, .45f, 1, pan);
                    break;
                case FightEventType.Checked: Play(check, .7f, 1, pan); if (Recorded) PlayTake(recBody, .55f, 1.25f, pan); break;
                case FightEventType.TakedownLanded: case FightEventType.Sweep: Play(block, .35f, .75f, pan); break; // the grab; the mat answers when the body gets there (Mat)
                case FightEventType.Knockdown: Play(heavy, .95f, .8f, pan); if (Recorded) PlayTake(recHeavy, 1f, .8f, pan); break;
                case FightEventType.KO: case FightEventType.TKO: Play(heavy, 1f, .7f, pan); Play(boom, .7f); if (Recorded) PlayTake(recHeavy, 1f, .72f, pan); break;
                case FightEventType.Bell: Play(bell, .6f); break;
                case FightEventType.ClinchStart: Play(block, .3f, .7f, pan); break;
                // Build 007: a parry is a sharp leather slap; releasing a loaded punch is a short grunt of a stamp
                case FightEventType.Parry: Play(check, .7f, 1.3f, pan); Play(block, .45f, 1.45f, pan); if (Recorded) PlayTake(recSlap, .7f, 1.15f, pan); break;
                case FightEventType.PowerShot: Play(thud, .28f, 1.55f, pan); break;
                // Build 008: a hold is grabbed and locked on; the tap-out ends on the finish boom (the taps themselves come from the hand, see FighterView)
                case FightEventType.SubAttempt: Play(block, .32f, .7f, pan); break;
                case FightEventType.BackTake: Play(block, .28f, .8f, pan); break;
                case FightEventType.SubTap: Play(boom, .55f); break;
            }
        }

        /// <summary>Clip name, RMS and peak for every synthesised sound (CI: none silent, broken or clipped).</summary>
        public List<(string name, float rms, float peak)> Levels()
        {
            var list = new List<(string, float, float)>();
            foreach (var c in clips)
            {
                var d = new float[c.samples * c.channels];
                c.GetData(d, 0);
                double sum = 0; bool bad = false; float peak = 0;
                foreach (var x in d) { if (float.IsNaN(x) || float.IsInfinity(x)) bad = true; sum += x * x; peak = Mathf.Max(peak, Mathf.Abs(x)); }
                list.Add((c.name, bad ? -1f : (float)System.Math.Sqrt(sum / System.Math.Max(1, d.Length)), peak));
            }
            return list;
        }

        public void Dispose() { foreach (var c in clips) OctagonUtil.Kill(c); }
    }

    /// <summary>Short additive star bursts at contact points, turned to the camera. Pooled; no permanent post effects. (Until Build 007
    /// they were plain spheres, which looked like a ball stuck to the fighter's head.)</summary>
    public sealed class ImpactFx
    {
        sealed class Flash { public Transform t; public Material m; public float age = 1, life, size, roll; public Vector3 at; public Color c; }
        readonly List<Flash> pool = new List<Flash>();
        int next;

        public ImpactFx(Transform parent, MaterialLibrary mats)
        {
            var star = BurstTexture(128, 11, 7);
            mats.Own(star);
            for (int i = 0; i < 8; i++)
            {
                var flash = mats.Get(MaterialLibrary.Kind.Additive, Color.white, 0, star);
                var go = OctagonUtil.Primitive(PrimitiveType.Quad, "Impact flash", parent, flash, false);
                go.SetActive(false);
                pool.Add(new Flash { t = go.transform, m = flash });
            }
        }

        public void Spawn(Vector3 p, float strength, Color c)
        {
            var f = pool[next]; next = (next + 1) % pool.Count;
            f.t.position = f.at = p; f.age = 0; f.life = .11f + strength * .07f; f.size = .36f + strength * .5f; f.c = c;
            f.roll = next * 137.5f; // a different star each time
            f.t.gameObject.SetActive(true);
        }

        /// <summary>A hot core with thin rays of uneven length that taper to a point.</summary>
        static Texture2D BurstTexture(int size, int rays, int seed)
        {
            var r = new System.Random(seed);
            var ang = new float[rays]; var len = new float[rays]; var wid = new float[rays];
            for (int i = 0; i < rays; i++)
            {
                ang[i] = (i + (float)r.NextDouble() * .7f) / rays * Mathf.PI * 2f;
                len[i] = .42f + (float)r.NextDouble() * .5f;
                wid[i] = .016f + (float)r.NextDouble() * .02f;
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "FX burst", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f) / size * 2 - 1, dy = (y + .5f) / size * 2 - 1, d = Mathf.Sqrt(dx * dx + dy * dy);
                float v = Mathf.Pow(Mathf.Clamp01(1 - d / .36f), 2f) + .22f * Mathf.Pow(Mathf.Clamp01(1 - d), 3f);
                for (int i = 0; i < rays; i++)
                {
                    float cos = Mathf.Cos(ang[i]), sin = Mathf.Sin(ang[i]), along = dx * cos + dy * sin, k = 1 - along / len[i];
                    if (along <= 0 || k <= 0) continue;
                    float off = dy * cos - dx * sin, w = wid[i] * (.3f + k);
                    v += k * .9f * Mathf.Exp(-off * off / (w * w));
                }
                px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(v * Mathf.Clamp01((1 - d) * 8f)) * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }

        public void Update(float dt, Transform lens)
        {
            foreach (var f in pool)
            {
                if (f.age >= 1) continue;
                f.age += dt / f.life;
                if (f.age >= 1) { f.t.gameObject.SetActive(false); continue; }
                float k = 1 - f.age;
                f.t.localScale = Vector3.one * (f.size * Mathf.Lerp(.6f, 1.15f, 1 - k * k));
                f.t.position = f.at + (lens.position - f.at).normalized * .18f; // in front of what it hit
                f.t.rotation = lens.rotation * Quaternion.Euler(0, 0, f.roll);
                var col = f.c * (.5f + 1.5f * k); col.a = k;
                if (f.m.HasProperty("_BaseColor")) f.m.SetColor("_BaseColor", col);
            }
        }
    }
}
