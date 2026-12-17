using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>Exactly one mode at a time: the state machine never allows e.g. KO + clinch + attack together.</summary>
    public enum FighterMode
    {
        Neutral, Attack, Slip, Check, Hitstun, Blockstun, ClinchEntry, Clinch, Shoot, Sprawl, Stuffed,
        Takedown, Ground, Knockdown, GetUp, KO, Victory
    }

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

        public bool AnyStrike => jab || cross || hook || uppercut || kick || lowKick;

        public void Merge(in FighterCommand o)
        {
            move = o.move; block = o.block; level = o.level;
            jab |= o.jab; cross |= o.cross; hook |= o.hook; uppercut |= o.uppercut; kick |= o.kick; lowKick |= o.lowKick;
            grapple |= o.grapple; slip |= o.slip; switchStance |= o.switchStance;
            if (o.slip) slipSide = o.slipSide;
        }

        public void ClearEdges()
        {
            jab = cross = hook = uppercut = kick = lowKick = grapple = slip = switchStance = false;
        }
    }

    public struct FightStats
    {
        public int thrown, landed, blocked, evaded, counters, checks, knockdowns, takedowns, takedownAttempts, sprawls;
        public int bestCombo, combo, feints, clinchStrikes, groundStrikes, headLanded, bodyLanded, legLanded;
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
            stats = o.stats; roundDamageDealt = o.roundDamageDealt; roundSigLanded = o.roundSigLanded;
            roundKnockdownsScored = o.roundKnockdownsScored; roundTakedowns = o.roundTakedowns; roundControl = o.roundControl;
        }
    }

    public enum FightEventType
    {
        Hit, Blocked, Whiff, Evaded, Checked, Counter, Feint, Knockdown, KO, TKO, ClinchStart, ClinchBreak, ClinchReversal,
        TakedownAttempt, TakedownLanded, Sprawled, GroundPass, Sweep, StandUp, RoundStart, RoundEnd, FightEnd, Callout, Bell, StanceSwitch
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
