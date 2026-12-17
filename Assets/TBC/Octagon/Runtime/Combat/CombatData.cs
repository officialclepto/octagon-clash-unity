using System;
using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    public enum Limb { LeadHand, RearHand, LeadLeg, RearLeg }
    public enum StrikeLevel { Head, Body, Leg }
    public enum StrikePath { Straight, Hook, Uppercut, Roundhouse, LowKick, Knee, Elbow, ShortPunch, GroundPunch, GroundElbow }
    public enum MoveContext { Stand, Clinch, Ground }
    public enum Stance { Orthodox, Southpaw }

    /// <summary>One strike. All times are seconds and are converted to 60 Hz ticks by the simulation.</summary>
    [Serializable]
    public sealed class MoveDef
    {
        public string id = "jab";
        public string name = "JAB";
        public string limb = "LeadHand";
        public string level = "Head";
        public string path = "Straight";
        public string context = "Stand";
        public float startup = .10f, active = .05f, recovery = .17f;
        public float damage = 4f, stamina = 3f;
        public float reach = .74f;      // limb extension from shoulder/hip at full extension (m)
        public float radius = .06f;     // strike sphere radius used by the trace gate
        public float lunge = .12f;      // forward body travel during startup (m)
        public float hitstun = .22f, blockstun = .14f, push = .10f;
        public float counterMult = 1.5f;
        public float daze = 6f;         // contribution to knockdown meter on clean head contact
        public string[] chainsTo = Array.Empty<string>();

        [NonSerialized] public Limb Limb;
        [NonSerialized] public StrikeLevel Level;
        [NonSerialized] public StrikePath Path;
        [NonSerialized] public MoveContext Context;
        public float Total => startup + active + recovery;
        public bool IsKick => Limb == Limb.LeadLeg || Limb == Limb.RearLeg;

        public void Compile()
        {
            Limb = Parse(limb, Limb.LeadHand);
            Level = Parse(level, StrikeLevel.Head);
            Path = Parse(path, StrikePath.Straight);
            Context = Parse(context, MoveContext.Stand);
            chainsTo ??= Array.Empty<string>();
        }

        static T Parse<T>(string s, T fallback) where T : struct
            => Enum.TryParse(s, true, out T v) ? v : fallback;
    }

    [Serializable]
    public sealed class StyleDef
    {
        public string id = "balanced", name = "Balanced", desc = "";
        public float punchPower = 1, kickPower = 1, punchSpeed = 1, kickSpeed = 1;
        public float clinch = 1, takedown = 1, sprawl = 1, ground = 1, footSpeed = 1;
        public float preferredRange = 1.25f;
        // CPU personality weights (0..1)
        public float aggression = .5f, kickBias = .3f, grappleBias = .15f, counterBias = .4f, feintBias = .1f, bodyBias = .25f;
    }

    [Serializable]
    public sealed class FighterDef
    {
        public string id = "clepto", name = "CLEPTO", nickname = "", style = "balanced", stance = "Orthodox";
        public string resource = "Characters/Clepto";
        public float height = 1.80f;
        public float power = 1, speed = 1, chin = 1, cardio = 1, reach = 1;
        public Color skin = new Color(.55f, .38f, .28f), shorts = new Color(.70f, .08f, .14f), gloves = new Color(.08f, .08f, .09f);
        public bool cleptoLook;
        public bool placeholderIdentity = true; // generic mannequin, not a real person's likeness
        [NonSerialized] public Stance Stance;
        [NonSerialized] public StyleDef Style;
    }

    [Serializable]
    public sealed class RulesDef
    {
        public float roundSeconds = 90f;
        public int rounds = 3;
        public float breakSeconds = 6f;
        public float knockdownSeconds = 2.6f;
        public int knockdownsForTko = 3;
        public float clinchRefBreak = 12f;
        public float groundRefStandUp = 9f;
        public float damageScale = .19f;     // health lost per point of move damage (daze/knockdowns are separate)
        public int groundUnansweredForTko = 10;
    }

    [Serializable]
    public sealed class CombatData
    {
        public int version = 2;
        public MoveDef[] moves;
        public StyleDef[] styles;
        public FighterDef[] fighters;
        public RulesDef rules = new RulesDef();

        [NonSerialized] readonly Dictionary<string, MoveDef> moveMap = new Dictionary<string, MoveDef>();
        [NonSerialized] readonly Dictionary<string, StyleDef> styleMap = new Dictionary<string, StyleDef>();

        public const string ResourcePath = "Octagon/CombatData";

        public MoveDef Move(string id) => id != null && moveMap.TryGetValue(id, out var m) ? m : null;
        public StyleDef Style(string id) => id != null && styleMap.TryGetValue(id, out var s) ? s : styles[0];
        public FighterDef Fighter(string id)
        {
            foreach (var f in fighters) if (f.id == id) return f;
            return fighters[0];
        }

        public static CombatData Load()
        {
            CombatData data = null;
            var text = Resources.Load<TextAsset>(ResourcePath);
            if (text != null)
            {
                try { data = JsonUtility.FromJson<CombatData>(text.text); }
                catch (Exception e) { Debug.LogWarning("Octagon: CombatData.json could not be parsed, using built-in defaults. " + e.Message); }
            }
            if (data == null || data.moves == null || data.moves.Length == 0 || data.fighters == null || data.styles == null)
                data = CreateDefault();
            data.Compile();
            return data;
        }

        public void Compile()
        {
            moveMap.Clear(); styleMap.Clear();
            foreach (var m in moves) { m.Compile(); moveMap[m.id] = m; }
            foreach (var s in styles) styleMap[s.id] = s;
            foreach (var f in fighters)
            {
                f.Stance = f.stance != null && f.stance.ToLowerInvariant().StartsWith("south") ? Stance.Southpaw : Stance.Orthodox;
                f.Style = Style(f.style);
            }
            rules ??= new RulesDef();
        }

        static MoveDef M(string id, string name, string limb, string level, string path, float su, float ac, float rc,
            float dmg, float st, float reach, float hitstun, float blockstun, float lunge, float daze, params string[] chains)
        {
            return new MoveDef
            {
                id = id, name = name, limb = limb, level = level, path = path, startup = su, active = ac, recovery = rc,
                damage = dmg, stamina = st, reach = reach, hitstun = hitstun, blockstun = blockstun, lunge = lunge,
                daze = daze, chainsTo = chains, push = .06f + dmg * .012f,
                radius = path == "Roundhouse" || path == "LowKick" ? .08f : .05f
            };
        }

        /// <summary>Reference values. Build001 timing table (jab .34, cross .40, hook .50, upper .58, kick .66) is the starting point;
        /// every move now has explicit windup/active/recovery so recovery is readable and punishable.</summary>
        public static CombatData CreateDefault()
        {
            var moves = new List<MoveDef>
            {
                // Standing punches. Reach is from the shoulder; lunge is the step that carries the body in.
                M("jab", "JAB", "LeadHand", "Head", "Straight", .09f, .05f, .18f, 3.5f, 3, .70f, .20f, .13f, .16f, 4,
                    "jab", "cross", "hook", "body_cross", "low_kick", "body_kick"),
                M("cross", "CROSS", "RearHand", "Head", "Straight", .12f, .05f, .23f, 7f, 5, .74f, .30f, .18f, .14f, 9,
                    "hook", "body_hook", "low_kick", "body_kick", "head_kick"),
                M("hook", "LEAD HOOK", "LeadHand", "Head", "Hook", .15f, .06f, .29f, 8.5f, 7, .60f, .36f, .20f, .08f, 13,
                    "cross", "uppercut", "body_kick", "low_kick"),
                M("uppercut", "REAR UPPERCUT", "RearHand", "Head", "Uppercut", .17f, .06f, .33f, 9.5f, 8, .56f, .40f, .22f, .06f, 15,
                    "hook", "cross"),
                M("body_jab", "BODY JAB", "LeadHand", "Body", "Straight", .10f, .05f, .20f, 3.5f, 3, .70f, .20f, .13f, .18f, 0,
                    "cross", "hook", "jab"),
                M("body_cross", "BODY CROSS", "RearHand", "Body", "Straight", .13f, .05f, .25f, 6f, 5, .74f, .28f, .17f, .18f, 0,
                    "hook", "uppercut", "head_kick"),
                M("body_hook", "LIVER HOOK", "LeadHand", "Body", "Hook", .15f, .06f, .30f, 7.5f, 7, .58f, .34f, .20f, .10f, 0,
                    "hook", "uppercut", "cross"),
                M("rear_body_hook", "REAR BODY HOOK", "RearHand", "Body", "Hook", .16f, .06f, .31f, 8f, 7, .58f, .34f, .20f, .10f, 0,
                    "hook", "cross"),
                // Kicks. Low kick targets the lead leg, can be checked, and slows the target.
                M("low_kick", "LOW KICK", "RearLeg", "Leg", "LowKick", .18f, .07f, .33f, 5.5f, 7, .98f, .28f, .16f, .10f, 0,
                    "cross", "jab"),
                M("body_kick", "BODY KICK", "RearLeg", "Body", "Roundhouse", .24f, .07f, .40f, 9f, 10, 1.02f, .38f, .24f, .12f, 0,
                    "cross"),
                M("head_kick", "HEAD KICK", "RearLeg", "Head", "Roundhouse", .30f, .07f, .45f, 16f, 14, 1.04f, .60f, .30f, .12f, 38),
                // Clinch strikes (auto-aligned pair; resolved by timing and defence, not range).
                M("clinch_knee", "CLINCH KNEE", "RearLeg", "Body", "Knee", .20f, .06f, .30f, 6.5f, 7, .55f, .34f, .20f, 0, 0),
                M("clinch_elbow", "ELBOW", "LeadHand", "Head", "Elbow", .15f, .06f, .28f, 6f, 7, .42f, .34f, .20f, 0, 10),
                M("short_punch", "SHORT PUNCH", "RearHand", "Head", "ShortPunch", .10f, .05f, .18f, 3f, 3, .40f, .18f, .12f, 0, 4),
                // Ground strikes.
                M("ground_punch", "GROUND PUNCH", "RearHand", "Head", "GroundPunch", .13f, .05f, .26f, 2.4f, 3, .62f, .20f, .12f, 0, 3),
                M("ground_elbow", "GROUND ELBOW", "LeadHand", "Head", "GroundElbow", .20f, .06f, .34f, 4.2f, 6, .50f, .30f, .16f, 0, 7),
            };
            foreach (var m in moves)
            {
                if (m.path == "Knee" || m.path == "Elbow" || m.path == "ShortPunch") m.context = "Clinch";
                if (m.path == "GroundPunch" || m.path == "GroundElbow") m.context = "Ground";
            }

            var styles = new[]
            {
                new StyleDef { id = "balanced", name = "Balanced", desc = "Complete mixed martial artist. No glaring holes.",
                    preferredRange = 1.25f, aggression = .55f, kickBias = .30f, grappleBias = .16f, counterBias = .45f, feintBias = .12f, bodyBias = .25f },
                new StyleDef { id = "boxer", name = "Boxer", desc = "Fast heavy hands and slips. Weak kicks and takedown defence.",
                    punchPower = 1.18f, punchSpeed = 1.10f, kickPower = .70f, kickSpeed = .88f, takedown = .55f, sprawl = .80f, clinch = .85f, ground = .75f, footSpeed = 1.06f,
                    preferredRange = 1.12f, aggression = .62f, kickBias = .05f, grappleBias = .02f, counterBias = .65f, feintBias = .20f, bodyBias = .32f },
                new StyleDef { id = "muaythai", name = "Muay Thai", desc = "Punishing kicks, knees and elbows. Dominant in the clinch.",
                    punchPower = .96f, kickPower = 1.25f, kickSpeed = 1.08f, clinch = 1.35f, takedown = .70f, sprawl = 1.05f, ground = .85f,
                    preferredRange = 1.40f, aggression = .58f, kickBias = .55f, grappleBias = .22f, counterBias = .40f, feintBias = .08f, bodyBias = .35f },
                new StyleDef { id = "wrestler", name = "Wrestler", desc = "Level changes, chain takedowns and heavy top control.",
                    punchPower = .95f, punchSpeed = .96f, kickPower = .85f, kickSpeed = .92f, clinch = 1.20f, takedown = 1.55f, sprawl = 1.45f, ground = 1.45f, footSpeed = .98f,
                    preferredRange = 1.30f, aggression = .60f, kickBias = .10f, grappleBias = .60f, counterBias = .30f, feintBias = .10f, bodyBias = .20f },
            };

            var fighters = new[]
            {
                new FighterDef { id = "clepto", name = "CLEPTO", nickname = "Balanced striker", style = "balanced", stance = "Orthodox",
                    resource = "Characters/Clepto", height = 1.80f, power = 1.02f, speed = 1.06f, chin = 1.0f, cardio = 1.02f, reach = 1.0f,
                    skin = new Color(.45f, .30f, .22f), shorts = new Color(.72f, .08f, .14f), gloves = new Color(.07f, .07f, .08f),
                    cleptoLook = true, placeholderIdentity = false },
                new FighterDef { id = "tp", name = "TP", nickname = "Boxer", style = "boxer", stance = "Orthodox",
                    resource = "Characters/TP", height = 1.78f, power = 1.06f, speed = 1.0f, chin = 1.08f, cardio = .98f, reach = .98f,
                    skin = new Color(.50f, .34f, .25f), shorts = new Color(.13f, .29f, .68f), gloves = new Color(.85f, .85f, .88f), placeholderIdentity = false },
                new FighterDef { id = "sparring_mt", name = "NAK MUAY", nickname = "Training partner · Muay Thai", style = "muaythai", stance = "Southpaw",
                    resource = "Characters/SparringMuayThai", height = 1.82f, power = 1.0f, speed = .98f, chin = 1.0f, cardio = 1.05f, reach = 1.04f,
                    skin = new Color(.78f, .60f, .46f), shorts = new Color(.95f, .62f, .12f), gloves = new Color(.62f, .05f, .08f) },
                new FighterDef { id = "sparring_wr", name = "GRAPPLER", nickname = "Training partner · Wrestler", style = "wrestler", stance = "Orthodox",
                    resource = "Characters/SparringWrestler", height = 1.77f, power = 1.03f, speed = .97f, chin = 1.05f, cardio = 1.08f, reach = .96f,
                    skin = new Color(.66f, .47f, .36f), shorts = new Color(.12f, .48f, .32f), gloves = new Color(.10f, .10f, .12f) },
            };

            return new CombatData { moves = moves.ToArray(), styles = styles, fighters = fighters, rules = new RulesDef() };
        }
    }
}
