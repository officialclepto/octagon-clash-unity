using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>What the arms are doing in the clinch: the one in control has one underhook (over-under) or both (double underhooks).</summary>
    public enum ClinchTie { OverUnder, DoubleUnders }

    /// <summary>
    /// Build 017, Cage Wars: the fight against the fence.
    /// - The pummel: GRAB for the one held is a fight for the underhooks. Win one and the tie is even; win the second and he has the position.
    ///   Pummel while the other one throws or tries a trip and it goes in far more often. The one in control wins his underhooks back if
    ///   nobody fights him for them.
    /// - Pinned on the fence (pressCage over .6): the one in control leans on him (MOVE toward him drains the stamina of the one on the fence),
    ///   knees the thigh (LOW), and GRAB with LEVEL is the double leg against the cage, which a BLOCK in time turns into a whizzer.
    ///   The one on the fence breaks away faster sideways along it (BREAK with MOVE left or right: he circles off the fence), and the
    ///   position he wins there turns the pair round: now the other one has his back on the cage.
    /// - On the mat: the one on top can take the back of a man walking up the fence (GRAB with LEVEL once he is halfway up), and his ground
    ///   and pound lands harder on a head with the fence behind it (nowhere to go).
    /// </summary>
    public sealed partial class FightSim
    {
        /// <summary>The pinned share of pressCage, the time one pummel takes, the time the one in control needs to win an underhook back,
        /// the time the defender has to whizzer a cage shot, how long the pair takes to turn round in a switch.</summary>
        public const float PinnedFrom = .6f, PummelSeconds = .45f, HookBackSeconds = 2.6f, WhizzerWindow = .38f, SwitchSeconds = .40f;

        public static bool Pinned(ClinchState cl) => cl != null && cl.pressCage > PinnedFrom;
        public static ClinchTie Tie(ClinchState cl) => cl != null && cl.domHooks >= 2 ? ClinchTie.DoubleUnders : ClinchTie.OverUnder;
        public static string TieName(ClinchState cl) => Tie(cl) == ClinchTie.DoubleUnders ? "DOUBLE UNDERHOOKS" : "OVER-UNDER";

        /// <summary>GRAB for the one held: fight for an underhook.</summary>
        void Pummel(FighterState s, FighterState o)
        {
            var cl = clinch;
            s.grappleCooldown = PummelSeconds;
            float ratio = s.style.clinch / Mathf.Max(.3f, o.style.clinch);
            bool busy = o.move != null && o.moveTime < o.Startup + .1f || cl.shotTime >= 0f; // his arms are on a strike or a shot
            float chance = .36f * ratio + (busy ? .35f : 0f) + (o.stamina < 25 ? .15f : 0f) - (cl.domHooks >= 2 ? .08f : 0f) - (s.stamina < 15 ? .15f : 0f);
            s.stamina = Mathf.Max(0, s.stamina - 3.5f);
            cl.pummels++;
            if (!(Teaching || Rand < Mathf.Clamp(chance, .1f, .9f))) { cl.lastPummel = cl.timer; return; }
            cl.lastPummel = cl.timer; cl.hookTime = cl.timer;
            cl.domHooks--;
            if (cl.domHooks > 0) { Emit(FightEventType.Callout, s.index, o.index, text: busy ? "PUMMELS INSIDE!" : "WINS THE UNDERHOOK"); return; }
            // both underhooks: the position is his
            bool turn = Pinned(cl);
            cl.dominant = s.index; s.role = GrappleRole.Dominant; o.role = GrappleRole.Controlled; cl.breakMeter = 0; cl.domHooks = 1;
            if (turn) { cl.switchT = 0f; cl.switchMid = (s.pos + o.pos) * .5f; cl.switchFrom = CombatGeometry.Flat(o.pos - s.pos).normalized; }
            Emit(FightEventType.ClinchReversal, s.index, o.index, text: (busy ? "PUMMELS INSIDE! " : "") + (turn ? "SWITCHES! HIS BACK IS ON THE FENCE" : "POSITION REVERSED"));
        }

        /// <summary>The one in control, every tick: he wins his underhooks back while nobody fights for them; on the fence MOVE toward
        /// him leans on him.</summary>
        void ControlTick(FighterState s, in FighterCommand c, FighterState o)
        {
            var cl = clinch;
            if (cl.domHooks < 2 && s.move == null && cl.timer - cl.hookTime > HookBackSeconds && cl.timer - cl.lastPummel > 1.2f)
            {
                cl.domHooks++; cl.hookTime = cl.timer;
                if (cl.domHooks == 2) Emit(FightEventType.Callout, s.index, o.index, text: "DOUBLE UNDERHOOKS");
            }
            cl.leaning = Pinned(cl) && c.move.y > .5f && s.move == null && cl.shotTime < 0f;
            if (cl.leaning)
            {
                o.stamina = Mathf.Max(0, o.stamina - 7f * Dt * s.style.clinch);
                s.stamina = Mathf.Max(0, s.stamina - .9f * Dt);
                if (cl.timer - cl.leanCall > 6f) { cl.leanCall = cl.timer; Emit(FightEventType.Callout, s.index, o.index, text: "LEANS ON HIM"); }
            }
        }

        /// <summary>GRAB with LEVEL on the fence: the double leg against the cage. It goes in after a beat, in which the one on the fence can whizzer.</summary>
        void StartCageShot(FighterState s, FighterState o)
        {
            var cl = clinch;
            if (s.stamina < 12) return;
            s.grappleCooldown = 1.3f;
            s.stamina = Mathf.Max(0, s.stamina - 14);
            s.stats.takedownAttempts++;
            cl.shotTime = cl.timer; cl.whizzer = false;
            Emit(FightEventType.Callout, s.index, o.index, text: "DROPS FOR THE DOUBLE LEG");
        }

        void ResolveCageShot(FighterState s, FighterState o)
        {
            var cl = clinch;
            cl.shotTime = -1f;
            float chance = .44f * s.style.takedown / Mathf.Max(.4f, o.style.sprawl) + (cl.domHooks >= 2 ? .15f : 0f) + (o.stamina < 25 ? .2f : 0f);
            if (cl.whizzer) chance *= .35f;
            if (Teaching || Rand < Mathf.Clamp(chance, .08f, .9f))
            {
                clinch = null; StartTakedown(s, o, true, 0f, false, "DOUBLE LEG ON THE FENCE!", .25f);
                if (Teaching) s.grappleCooldown = 0f;
                return;
            }
            cl.breakMeter += 25; cl.domHooks = Mathf.Max(1, cl.domHooks - 1); cl.hookTime = cl.timer;
            Emit(FightEventType.Callout, o.index, s.index, text: cl.whizzer ? "WHIZZER! SHOT STUFFED" : "TAKEDOWN DEFENDED");
        }

        /// <summary>The pair turns round on the spot in a switch (the new one in control ends up with his back to the middle).</summary>
        bool SwitchStep(ClinchState cl, FighterState dom, FighterState other)
        {
            if (cl.switchT < 0f) return false;
            cl.switchT += Dt;
            float k = CombatGeometry.Smooth(cl.switchT / SwitchSeconds);
            // from: other (now the one on the fence) was where the dominant now stands; turn the axis half way round
            Vector3 axis = Quaternion.AngleAxis(180f * k, Vector3.up) * cl.switchFrom;
            dom.pos = cl.switchMid - axis * .29f; other.pos = cl.switchMid + axis * .29f;
            dom.vel = other.vel = Vector3.zero;
            FaceOpponent(dom, 900); FaceOpponent(other, 900);
            if (cl.switchT >= SwitchSeconds) cl.switchT = -1f;
            return true;
        }

        /// <summary>GRAB with LEVEL on top while he walks up the fence: from halfway up, his back is there to take.</summary>
        void TakeBackOnFence(FighterState s, FighterState o)
        {
            var g = ground;
            s.grappleCooldown = 1.3f;
            s.stamina = Mathf.Max(0, s.stamina - 8);
            float up = Mathf.Clamp01((g.timer - g.posTime) / WallWalkSeconds);
            float chance = (.15f + .45f * up) * s.style.ground / Mathf.Max(.4f, o.style.ground) + (o.stamina < 25 ? .15f : 0f);
            if (Teaching || Rand < Mathf.Clamp(chance, .08f, .85f))
            {
                g.was = GroundPosition.WallWalk; g.position = GroundPosition.Back; g.posTime = g.timer; g.lastStrike = g.timer; g.escape = 10f;
                g.backTime = g.timer; g.turnAway = -1;
                s.upright = o.upright = 0f;
                Emit(FightEventType.Callout, s.index, o.index, text: "TAKES HIS BACK ON THE FENCE!");
                return;
            }
            Emit(FightEventType.Callout, o.index, s.index, text: "TURNS INTO HIM");
        }

        /// <summary>Backed onto the fence (as close as this, m) a slip to the side becomes a pivot along it.</summary>
        public const float PivotFrom = .6f, PivotSpeed = 2.6f, PivotSeconds = .28f;

        void StartPivot(FighterState s, FighterState o, int side)
        {
            s.pivot = Vector3.zero;
            if (side != -1 && side != 1 || WallDistance(s.pos) > PivotFrom) return;
            Vector3 n = WallNormal(NearestWall017(s.pos));
            Vector3 along = CombatGeometry.RightOf(n); // along the fence
            Vector3 want = s.Right * side;
            if (Vector3.Dot(along, want) < 0f) along = -along;
            s.pivot = (along * .9f - n * .45f).normalized * PivotSpeed;
            s.stats.pivots++;
            Emit(FightEventType.Callout, s.index, o.index, text: "PIVOTS OFF THE FENCE");
        }

        void PivotStep(FighterState s)
        {
            if (s.pivot == Vector3.zero) return;
            if (s.mode != FighterMode.Slip || s.modeTime > PivotSeconds) { s.pivot = Vector3.zero; return; }
            s.pos = ClampInside(s.pos + s.pivot * Dt, CageApothem - .45f);
        }

        static int NearestWall017(Vector3 p)
        {
            int side = 0; float most = float.MinValue;
            for (int i = 0; i < 8; i++) { float d = Vector3.Dot(CombatGeometry.Flat(p), WallNormal(i)); if (d > most) { most = d; side = i; } }
            return side;
        }

        /// <summary>A shot that drives the man straight back into the fence behind him.</summary>
        bool ShotIntoFence(FighterState s, FighterState o)
        {
            if (WallDistance(o.pos) > .75f) return false;
            Vector3 n = WallNormal(NearestWall017(o.pos)), drive = CombatGeometry.Flat(o.pos - s.pos).normalized;
            return Vector3.Dot(drive, n) > .5f;
        }

        /// <summary>Ground and pound on a head that has the fence behind it.</summary>
        float AgainstFenceMult(FighterState o)
        {
            var g = ground;
            if (g == null || o.role != GrappleRole.Bottom || g.position == GroundPosition.WallWalk) return 1f;
            Vector3 head = o.pos + g.axis * (.58f * o.Scale);
            if (WallDistance(head) > .45f) return 1f;
            if (g.timer - g.fenceCall > 8f) { g.fenceCall = g.timer; Emit(FightEventType.Callout, -1, o.index, text: "NOWHERE TO GO!"); }
            return 1.2f;
        }

        /// <summary>The one on the fence or the pair moving along it: which way along the cage (+1/-1) a BREAK with MOVE sideways circles him.</summary>
        static Vector3 AlongFence(Vector3 at, Vector3 axis, float sideways)
        {
            Vector3 along = CombatGeometry.RightOf(axis);
            return along * Mathf.Sign(sideways);
        }
    }
}
