using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>Exactly one mode at a time: the state machine never allows e.g. KO + clinch + attack together.</summary>
    public enum FighterMode
    {
        Neutral, Attack, Slip, Check, Hitstun, Blockstun, ClinchEntry, Clinch, Shoot, Sprawl, Stuffed,
        Takedown, Ground, Knockdown, GetUp, KO, Victory,
        Submission, // Build 008: both fighters, for as long as a hold lasts (FightSim.hold has the grip battle)
        OnBack // Build 012: on the back with the feet up and the other one standing (he stood up out of the guard): up-kicks, or the stand-up
    }

    /// <summary>Build 008: the five holds; Build 012: and the arm-triangle and the americana from side control. None = no hold.</summary>
    public enum SubHold { None, RearNaked, Armbar, Triangle, Kimura, Guillotine, ArmTriangle, Americana, Darce, Brabo } // Build 016: D'Arce, Brabo

    public enum GuardLevel { None, High, Low }
    public enum GrappleRole { None, Dominant, Controlled, Top, Bottom }
    public enum ActionRequest { None, Jab, Cross, Hook, Uppercut, Kick, LowKick, Grapple, Slip, Check }

    /// <summary>Abstract per-tick input. Player (keyboard/touch/pad) and CPU both produce this, so they share every rule.</summary>
    public struct FighterCommand
    {
        public Vector2 move;     // x = circle right(+)/left(-), y = advance(+)/retreat(-), relative to the opponent
        public bool block;       // held
        public bool level;       // held: punches go to the body, the kick goes to the head, block becomes a body guard
        public bool jab, cross, hook, uppercut, kick, lowKick, grapple, slip, switchStance; // edges
        public int slipSide;     // -1 left, +1 right, 0 = lead side / pull back when retreating
        // Build 007: punch buttons held (not edges). Holding the button that threw a punch loads it into a power shot.
        public bool jabHeld, crossHeld, hookHeld, uppercutHeld;
        // Build 007 sway: a flick that picks the slip's direction (-1, +1, 2 = pull back) after it started (one tick, like an edge)
        public int slipSteer;
        // Build 010: the level change before a shot (the CPU's tell, which a knee can answer). A player's LEVEL doesn't dip: on a phone it
        // is latched on for body shots
        public bool dip;
        // Build 018: a swipe (1 up, 2 right, 3 down, 4 left; one tick, like an edge) for the TRACE grip battle
        public int flick;

        public bool AnyStrike => jab || cross || hook || uppercut || kick || lowKick;

        public void Merge(in FighterCommand o)
        {
            move = o.move; block = o.block; level = o.level;
            jabHeld = o.jabHeld; crossHeld = o.crossHeld; hookHeld = o.hookHeld; uppercutHeld = o.uppercutHeld;
            jab |= o.jab; cross |= o.cross; hook |= o.hook; uppercut |= o.uppercut; kick |= o.kick; lowKick |= o.lowKick;
            grapple |= o.grapple; slip |= o.slip; switchStance |= o.switchStance;
            if (o.slip) slipSide = o.slipSide;
            if (o.slipSteer != 0) slipSteer = o.slipSteer;
            if (o.flick != 0) flick = o.flick;
        }

        public void ClearEdges()
        {
            jab = cross = hook = uppercut = kick = lowKick = grapple = slip = switchStance = false;
            slipSteer = 0; flick = 0;
        }
    }

    public struct FightStats
    {
        public int thrown, landed, blocked, evaded, counters, checks, knockdowns, takedowns, takedownAttempts, sprawls, pivots;
        public int bestCombo, combo, feints, clinchStrikes, groundStrikes, headLanded, bodyLanded, legLanded;
        public int subAttempts, subs, backTakes; // Build 008
        public int specials, specialsLanded, flashDowns, signatures; // Build 010: flying knees, superman punches, spinning back fists, knees to the shot; flash knockdowns scored
        public int teepStops; // Build 019: teeps that stopped a rush, a leap or a shot
        public int lessonThrown, lessonLanded; // Build 013: the move of a career lesson (FightSim.lessonMove): thrown or put on, landed or tapped
        public int legsGone; // Build 016: times this fighter's kicks took the other's leg away
        public float damage, controlTime;
        public float Accuracy => thrown > 0 ? (float)landed / thrown : 0f;
    }

    public sealed class FighterState
    {
        public int index;
        public FighterDef def;
        public StyleDef style;
        public Stance stance;

        public Vector3 pos, vel;     // y always 0 except presentation
        public float yaw;            // radians, 0 = +Z
        public float hp = 100, stamina = 100, maxStamina = 100;
        public float legDamage, bodyDamage, daze;
        public int knockdownsThisRound, knockdownsTotal;

        public FighterMode mode;
        public float modeTime, modeDuration;

        // current strike
        public MoveDef move;
        public int moveInstance;
        public float moveTime, moveScale = 1;
        public bool hitConsumed, moveContact;
        public Vector3 aimDir;
        public float aimHeight;
        public float reachLimit = 99f;
        public Vector3 tipPrev;
        public bool tipValid;
        public MoveDef lastMove;
        public float comboWindow;

        public ActionRequest buffer;
        public bool bufferLevel;
        public float bufferTime;

        public GuardLevel guard;
        public bool blockHeld;
        public int slipSide;         // -1/+1 lateral, 2 = pull back
        public float counterWindow;  // after a successful slip/block/check
        public float hitReactYaw;    // presentation hint: direction the last hit came from
        public float lastHitTime = -10;
        public StrikeLevel lastHitLevel;
        public bool lastHitBlocked;

        public GrappleRole role;
        public float grappleCooldown;
        public int groundUnanswered;
        public float groundUnansweredTimer;
        // Build 007: which hand (-1 left, +1 right) throws the current ground strike, and whether it goes to the body
        public int strikeHand;
        public bool strikeBody;
        /// <summary>Build 012: how far up the fence he has walked (0 lying, 1 on his feet); for the camera. Both of the pair get it.</summary>
        public float upright;
        /// <summary>Build 017, for the poses: in the clinch the underhooks this fighter has (0..2), leaning on the man on the fence, a double leg
        /// going in against the cage (both of the pair get it).</summary>
        public int clinchHooks;
        public bool cageLean, cageShot;
        /// <summary>Build 017: a slip off the fence turns into a pivot along it: the way (per second, flat), while the slip lasts.</summary>
        public Vector3 pivot;
        /// <summary>Build 007: how the fighter left the mat (Top or Bottom; None = was on their feet), for as long as the KO or the
        /// GetUp that followed lasts. A fighter stopped on the mat stays down where they are, the other one rises off the knees or the back.</summary>
        public GrappleRole offMat;
        /// <summary>Build 007: taken down while already on the canvas (a pounce after a knockdown), so no second fall is played.</summary>
        public bool downed;
        /// <summary>Build 007: the takedown is a reversal on the mat (a sweep, or a bridge and roll): both stay down and turn over.</summary>
        public bool rolling;
        // Build 007 power punches: the button that threw the current strike, whether it is still held, how long it has been
        // held (-1 = not loading), the power the shot carries (0 = ordinary, .35..1 = loaded) and windup time owed (+) or
        // recovery drag (-) from the charge
        public ActionRequest moveButton;
        public bool strikeHeldNow;
        public float chargeHold = -1f, power, chargeLag;
        public bool Charging => move != null && chargeHold >= FightSim.PowerThreshold && strikeHeldNow && moveTime < Startup;
        // Build 008 submissions. Both fighters carry the hold they are in, so the replay and the poses need nothing else: which hold, who
        // has it on, how deep it is cranked and how far it has been peeled (0..1), seconds since the tap (-1 = no tap), the arm it goes
        // after (+1 the defender's right, -1 the left), and after a hold that failed, how long before the next one.
        public SubHold hold;
        public int holdBy = -1;
        public float holdDepth, holdPeel, holdTap = -1f;
        public int holdSide = 1;
        public float subCooldown;
        // Build 010: rushing in (seconds the stick has been held full forward), the height a jumping strike carries the body (m), the level
        // dip (0..1, LEVEL held on its own: the tell before a shot, or a body shot coming), the moment after a kick or hook missed when HOOK
        // spins into the back fist, when the last flying knee was thrown (one straight after it is slower and weaker) and what the current
        // strike is worth for that, how worn down the guard is by shots that switch between head and body, and a leaping strike that missed
        // (he stumbles out of it)
        public float rush, air, crouch, spinWindow, lastKneeTime = -10f, repeatMult = 1f, guardWear;
        /// <summary>Build 010: how much longer the rush holds once the stick comes back (a thumb lets go a frame before the other presses).</summary>
        public float rushHold;
        public float feintWindow; // Build 019: a moment after a feint in which KICK is the question mark kick
        public bool stumbling;
        /// <summary>Build 011: the marks on the face (shared with the recorded ticks of the replay, like the stats), and how far the
        /// current slip moves the head (a slip against a shot from the side of a closing eye can start late).</summary>
        public FaceDamage face;
        public float slipReach = 1f;
        public bool InHold => mode == FighterMode.Submission && hold != SubHold.None;
        public bool HoldAttacker => hold != SubHold.None && holdBy == index;

        public FightStats stats;
        public float roundDamageDealt;
        public int roundSigLanded, roundKnockdownsScored, roundTakedowns;
        public float roundControl;

        public bool IsDown => mode == FighterMode.Knockdown || mode == FighterMode.KO;
        public bool Alive => mode != FighterMode.KO;
        public float LeadSide => stance == Stance.Orthodox ? -1f : 1f; // local x of the lead hand/foot
        public Vector3 Forward => new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
        public Vector3 Right => new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));
        public float Scale => def != null ? def.height / 1.80f : 1f;

        public float MoveProgress => move != null ? Mathf.Clamp01(moveTime / (move.Total * moveScale)) : 0f;
        public float Startup => move != null ? move.startup * moveScale : 0;
        public float ActiveEnd => move != null ? (move.startup + move.active) * moveScale : 0;
        public float TotalTime => move != null ? move.Total * moveScale : 0;
        public bool InStartup => move != null && moveTime < Startup;
        public bool InActive => move != null && moveTime >= Startup && moveTime < ActiveEnd;
        public bool InRecovery => move != null && moveTime >= ActiveEnd;

        public void CopyFrom(FighterState o)
        {
            index = o.index; def = o.def; style = o.style; stance = o.stance;
            pos = o.pos; vel = o.vel; yaw = o.yaw; hp = o.hp; stamina = o.stamina; maxStamina = o.maxStamina;
            legDamage = o.legDamage; bodyDamage = o.bodyDamage; daze = o.daze;
            knockdownsThisRound = o.knockdownsThisRound; knockdownsTotal = o.knockdownsTotal;
            mode = o.mode; modeTime = o.modeTime; modeDuration = o.modeDuration;
            move = o.move; moveInstance = o.moveInstance; moveTime = o.moveTime; moveScale = o.moveScale;
            hitConsumed = o.hitConsumed; moveContact = o.moveContact; aimDir = o.aimDir; aimHeight = o.aimHeight; reachLimit = o.reachLimit;
            tipPrev = o.tipPrev; tipValid = o.tipValid; lastMove = o.lastMove; comboWindow = o.comboWindow;
            buffer = o.buffer; bufferLevel = o.bufferLevel; bufferTime = o.bufferTime;
            guard = o.guard; blockHeld = o.blockHeld; slipSide = o.slipSide; counterWindow = o.counterWindow; hitReactYaw = o.hitReactYaw;
            lastHitTime = o.lastHitTime; lastHitLevel = o.lastHitLevel; lastHitBlocked = o.lastHitBlocked;
            role = o.role; grappleCooldown = o.grappleCooldown; groundUnanswered = o.groundUnanswered; groundUnansweredTimer = o.groundUnansweredTimer;
            strikeHand = o.strikeHand; strikeBody = o.strikeBody; upright = o.upright; clinchHooks = o.clinchHooks; cageLean = o.cageLean; cageShot = o.cageShot; pivot = o.pivot; offMat = o.offMat; downed = o.downed; rolling = o.rolling;
            moveButton = o.moveButton; strikeHeldNow = o.strikeHeldNow; chargeHold = o.chargeHold; power = o.power; chargeLag = o.chargeLag;
            hold = o.hold; holdBy = o.holdBy; holdDepth = o.holdDepth; holdPeel = o.holdPeel; holdTap = o.holdTap; holdSide = o.holdSide; subCooldown = o.subCooldown;
            rush = o.rush; rushHold = o.rushHold; feintWindow = o.feintWindow; air = o.air; crouch = o.crouch; spinWindow = o.spinWindow; lastKneeTime = o.lastKneeTime; repeatMult = o.repeatMult;
            guardWear = o.guardWear; stumbling = o.stumbling;
            face = o.face; slipReach = o.slipReach; // Build 011
            stats = o.stats; roundDamageDealt = o.roundDamageDealt; roundSigLanded = o.roundSigLanded;
            roundKnockdownsScored = o.roundKnockdownsScored; roundTakedowns = o.roundTakedowns; roundControl = o.roundControl;
        }
    }

    public enum FightEventType
    {
        Hit, Blocked, Whiff, Evaded, Checked, Counter, Feint, Knockdown, KO, TKO, ClinchStart, ClinchBreak, ClinchReversal,
        TakedownAttempt, TakedownLanded, Sprawled, GroundPass, Sweep, StandUp, RoundStart, RoundEnd, FightEnd, Callout, Bell, StanceSwitch,
        PowerShot, Parry, // Build 007: a loaded punch is released; a block timed into the punch knocks it away
        // Build 008: a hold goes on, a tap in the gold cranks it (attacker) or peels it (defender), a tap off the gold slips, the hold
        // is escaped or survived, the defender taps, a mounted fighter turns away, and the top fighter takes the back
        SubAttempt, SubCrank, SubDefend, SubSlip, SubEscape, SubTap, TurnAway, BackTake,
        Cut, // Build 011: a cut opens on the defender's face
        Recover, // Build 012: the one underneath gets back a step (to half guard, to the guard) or walks up the fence
        DoctorCheck, DoctorVerdict // Build 014: the referee calls the doctor in (defender: whose face), and the doctor's verdict
    }

    public struct FightEvent
    {
        public FightEventType type;
        public int attacker, defender;
        public MoveDef move;
        public float damage;
        public Vector3 point;
        public bool counter;
        public string text;
    }
}
