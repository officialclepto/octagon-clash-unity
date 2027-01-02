using System;
using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    public enum Limb { LeadHand, RearHand, LeadLeg, RearLeg }
    public enum StrikeLevel { Head, Body, Leg }
    public enum StrikePath { Straight, Hook, Uppercut, Roundhouse, LowKick, Knee, Elbow, ShortPunch, GroundPunch, GroundElbow,
        Spin, // Build 010: the spinning back fist
        UpKick, // Build 012: off the back at one standing over
        Push } // Build 019: the teep, the sole driven straight into the body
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
        // Build 008: submission skill (it widens the gold of the grip battle, against the other one's ground game) and how often the CPU
        // goes for a hold (0..1)
        public float submission = 1f, subBias = .2f;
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
        // Babylon roster profile (owner data) and the owner's model in Resources/Octagon/AnimLibrary
        public string model = "", portrait = "";
        public string fullName = "", hometown = "Port Huron, MI", record = "", weightClass = "", heightText = "", weightText = "";
        public bool champion, trainingPartner;
        // Build 007 create-a-fighter look (created and career bodies): hair style and colour, shorts trim and pattern
        public int hairStyle, shortsStyle;
        public Color hair = new Color(.035f, .03f, .028f), shortsTrim = new Color(.93f, .93f, .92f);
        public bool paintShorts;
        public int skinTone; // Build 016: FighterLook.SkinTones (0: the body's own)
        // Build 009: the fighter of a finished career (CareerLegends), made at the start of the game and never in CombatData.json
        [NonSerialized] public bool fromCareer;
        [NonSerialized] public string honors = "";
        // Build 013: the career's moves and face. moveLevels: the level of each learnable move (MoveBook order; null = all at level 2, as
        // before); startFace: the marks a fighter brings into the fight (a cut still healing, a swollen eye, scar tissue; null = none)
        [NonSerialized] public int[] moveLevels;
        [NonSerialized] public FaceDamage startFace;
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
        public float lightsOutHp = 86f;      // Build 007: below this health a big clean shot on a rocked fighter is a knockout, not a knockdown
        public float lightsOutDaze = 45f;    // how badly hurt they must be when that shot lands (a knockdown comes at 100)
        public float lightsOutCounter = 6f;  // the damage a counter needs to count as a big shot (loaded punches and head kicks always do)
        public float clinchRefBreak = 12f;
        public float groundRefStandUp = 9f;
        public float damageScale = .19f;     // health lost per point of move damage (daze/knockdowns are separate)
        public int groundUnansweredForTko = 10;
        // Build 010 flash knockouts: the chance that a clean shot to the head timed to perfection (a counter into the very start of his
        // strike or straight off a slip, parry or block) switches the lights off on the spot: a punch, a kick or knee, a leap or spin that
        // lands, a knee into a takedown. A loaded punch has half. Fatigue, damage and earlier knockdowns raise it, never above flashCap;
        // the same chance again drops him instead. A fight has many well-timed shots: at these odds about one fight in twenty ends in one
        // (the plan: 3 to 8 %; at 4 % a punch and 8 % a kick it was every other fight).
        public float flashPunch = .004f, flashKick = .008f, flashSpecial = .04f, flashShotKnee = .12f, flashCap = .20f;
        // Build 012: an up-kick that meets a fighter diving in (a third of it on one who only leans in to strike)
        public float flashUpKick = .10f;
    }

    [Serializable]
    public sealed class CombatData
    {
        public const int CurrentVersion = 10; // 10 = Build 019 the question mark kick; 9 = Build 019 the teep; 8 = Build 017 knee to the thigh in the clinch; 7 = Build 016 calf kick and spinning back kick; 3 = Build 003 Babylon roster, 4 = Build 008 submissions, 5 = Build 010 flying knees and clinch uppercuts, 6 = Build 012 knees in side control and up-kicks
        public int version = CurrentVersion;
        public MoveDef[] moves;
        public StyleDef[] styles;
        public FighterDef[] fighters;
        public RulesDef rules = new RulesDef();

        [NonSerialized] readonly Dictionary<string, MoveDef> moveMap = new Dictionary<string, MoveDef>();
        [NonSerialized] readonly Dictionary<string, StyleDef> styleMap = new Dictionary<string, StyleDef>();
        [NonSerialized] readonly Dictionary<string, FighterDef> runtimeFighters = new Dictionary<string, FighterDef>();

        public const string ResourcePath = "Octagon/CombatData";

        public MoveDef Move(string id) => id != null && moveMap.TryGetValue(id, out var m) ? m : null;
        public StyleDef Style(string id) => id != null && styleMap.TryGetValue(id, out var s) ? s : styles[0];
        public FighterDef Fighter(string id)
        {
            if (id != null && runtimeFighters.TryGetValue(id, out var r)) return r;
            foreach (var f in fighters) if (f.id == id) return f;
            return fighters[0];
        }

        /// <summary>Career fighters (created or generated) are fought under fixed ids such as "career_me". They are found by
        /// <see cref="Fighter"/> but are not in the roster: only a finished career brings its fighter there (<see cref="SignFighter"/>).</summary>
        public void SetRuntimeFighter(FighterDef def, StyleDef style)
        {
            if (def == null) return;
            if (style != null) { styleMap[style.id] = style; def.style = style.id; }
            def.Stance = def.stance != null && def.stance.ToLowerInvariant().StartsWith("south") ? Stance.Southpaw : Stance.Orthodox;
            def.Style = style ?? Style(def.style);
            runtimeFighters[def.id] = def;
        }

        public bool HasRuntimeFighter(string id) => id != null && runtimeFighters.ContainsKey(id);

        /// <summary>Build 009: a finished career's fighter joins the fighters to choose from, after the ones that are there.</summary>
        public void SignFighter(FighterDef def, StyleDef style)
        {
            SetRuntimeFighter(def, style);
            int i = Array.FindIndex(fighters, f => f.id == def.id);
            if (i < 0) { i = fighters.Length; Array.Resize(ref fighters, i + 1); }
            fighters[i] = def;
        }

        public void ReleaseFighter(string id)
        {
            runtimeFighters.Remove(id);
            fighters = Array.FindAll(fighters, f => f.id != id);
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
            if (data != null && data.version < CurrentVersion)
            {
                Debug.LogWarning("Octagon: CombatData.json is version " + data.version + " (older roster). Using built-in version " + CurrentVersion + " data. Run Octagon Clash > Setup > Generate Native Scene & Assets to update the file.");
                data = null;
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
                    "jab", "cross", "hook", "body_cross", "body_hook", "low_kick", "body_kick"), // Build 010: and the jab to the liver (Clepto's)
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
                // Build 010. Rushing in (the stick held full forward): KICK leaps into a flying knee, CROSS into a superman punch. KICK as
                // the other one shoots (or dips for it): a knee into the takedown. HOOK straight after a kick or hook missed: the spinning
                // back fist. The leaps cover the ground themselves (the simulation carries them up to 1.7 m); a miss leaves him stumbling.
                M("flying_knee", "FLYING KNEE", "LeadLeg", "Head", "Knee", .30f, .08f, .42f, 13f, 12, .62f, .55f, .30f, .95f, 34),
                M("shot_knee", "KNEE", "RearLeg", "Head", "Knee", .13f, .07f, .30f, 11f, 8, .55f, .50f, .26f, .12f, 30),
                M("superman_punch", "SUPERMAN PUNCH", "RearHand", "Head", "Straight", .24f, .06f, .32f, 10f, 10, .76f, .42f, .22f, .70f, 22,
                    "hook", "low_kick"),
                M("spinning_backfist", "SPINNING BACK FIST", "RearHand", "Head", "Spin", .30f, .06f, .32f, 9f, 9, .80f, .44f, .22f, .18f, 20),
                // Build 010 clinch: the uppercut inside the tie (either fighter) and, with LEVEL, the knee to the head (the one in control)
                M("clinch_uppercut", "CLINCH UPPERCUT", "RearHand", "Head", "Uppercut", .13f, .05f, .24f, 6f, 6, .42f, .30f, .18f, 0, 10),
                M("clinch_head_knee", "KNEE TO THE HEAD", "RearLeg", "Head", "Knee", .24f, .06f, .34f, 10f, 10, .55f, .40f, .22f, 0, 20),
                // Build 012: from side control LOW KICK drives a knee into the ribs; on the back with the other one standing, KICK is the up-kick
                M("ground_knee", "KNEE TO THE BODY", "RearLeg", "Body", "Knee", .22f, .06f, .32f, 5.5f, 7, .50f, .30f, .18f, 0, 0),
                M("up_kick", "UP-KICK", "RearLeg", "Head", "UpKick", .15f, .07f, .38f, 11f, 9, 1.0f, .50f, .26f, 0, 32),
                // Build 016: LEVEL + LOW KICK is the calf kick (quicker and shorter than the low kick, the leg goes sooner, and half of
                // them slip under a check); KICK straight after a miss is the spinning back kick (the heel driven into the body)
                M("calf_kick", "CALF KICK", "RearLeg", "Leg", "LowKick", .15f, .06f, .28f, 4.5f, 5, .92f, .26f, .14f, .08f, 0,
                    "cross", "jab"),
                M("spinning_back_kick", "SPINNING BACK KICK", "RearLeg", "Body", "Roundhouse", .32f, .07f, .42f, 13f, 12, 1.08f, .52f, .26f, .16f, 0),
                // Build 017: in control of the clinch LOW is a knee into the thigh (the leg, and the stamina to stand on it)
                M("clinch_thigh_knee", "KNEE TO THE THIGH", "RearLeg", "Leg", "Knee", .16f, .05f, .26f, 4f, 5, .50f, .26f, .14f, 0, 0),
                // Build 019: KICK with the stick held back is the teep: the lead foot's sole straight into the belly. It pushes him back to
                // kicking range and stops a rush, a leap or a shot dead
                M("teep", "TEEP", "LeadLeg", "Body", "Push", .19f, .07f, .30f, 5f, 7, 1.0f, .30f, .20f, .04f, 0,
                    "jab", "cross", "low_kick"),
                // Build 019: KICK straight after a feint is the question mark kick: it chambers like the body kick and turns over to the head
                M("question_mark_kick", "QUESTION MARK KICK", "RearLeg", "Head", "Roundhouse", .28f, .07f, .45f, 13f, 13, 1.02f, .55f, .28f, .12f, 32),
            };
            foreach (var m in moves)
            {
                if (m.id.StartsWith("clinch_") || m.id == "short_punch") m.context = "Clinch";
                if (m.path == "GroundPunch" || m.path == "GroundElbow" || m.id == "ground_knee" || m.id == "up_kick") m.context = "Ground"; // Build 012: resolved by the position, not traced
                if (m.id == "flying_knee" || m.id == "shot_knee") m.radius = .08f; // the kneecap is a big striking surface
                if (m.id == "teep") { m.radius = .09f; m.push = .50f; } // Build 019: the whole sole, and it is a push
            }

            var styles = new[]
            {
                new StyleDef { id = "balanced", name = "Balanced", desc = "Complete mixed martial artist. No glaring holes.",
                    preferredRange = 1.25f, aggression = .55f, kickBias = .30f, grappleBias = .16f, counterBias = .45f, feintBias = .12f, bodyBias = .25f,
                    submission = 1.15f, subBias = .55f }, // attacks off the back: triangles and kimuras, armbars from the mount
                new StyleDef { id = "boxer", name = "Boxer", desc = "Fast heavy hands and slips. Weak kicks and takedown defence.",
                    punchPower = 1.18f, punchSpeed = 1.10f, kickPower = .70f, kickSpeed = .88f, takedown = .55f, sprawl = .80f, clinch = .85f, ground = .75f, footSpeed = 1.06f,
                    preferredRange = 1.12f, aggression = .62f, kickBias = .05f, grappleBias = .02f, counterBias = .65f, feintBias = .20f, bodyBias = .32f,
                    submission = .55f, subBias = .05f },  // almost never
                new StyleDef { id = "muaythai", name = "Muay Thai", desc = "Punishing kicks, knees and elbows. Dominant in the clinch.",
                    punchPower = .96f, kickPower = 1.05f, /* Build 019 fairness audit: 1.25 won 68%, 1.12 with the teep 65% */ kickSpeed = 1.08f, clinch = 1.35f, takedown = .70f, sprawl = 1.05f, ground = .85f,
                    preferredRange = 1.40f, aggression = .58f, kickBias = .55f, grappleBias = .22f, counterBias = .40f, feintBias = .08f, bodyBias = .35f,
                    submission = .80f, subBias = .20f },  // the odd guillotine out of the clinch
                new StyleDef { id = "wrestler", name = "Wrestler", desc = "Level changes, chain takedowns and heavy top control.",
                    punchPower = .95f, punchSpeed = .96f, kickPower = .85f, kickSpeed = .92f, clinch = 1.20f, takedown = 1.55f, sprawl = 1.45f, ground = 1.45f, footSpeed = .98f,
                    preferredRange = 1.30f, aggression = .60f, kickBias = .10f, grappleBias = .60f, counterBias = .30f, feintBias = .10f, bodyBias = .20f,
                    submission = 1.05f, subBias = .50f }, // takes the back and chokes
            };

            FighterDef P(string id, string name, string full, string nick, string model, string style, string stance, string ht, float h, string wt, string cls,
                string rec, float pow, float spd, float chin, float cardio, float reach, Color shorts, bool partner = false)
                => new FighterDef
                {
                    id = id, name = name, fullName = full, nickname = nick, model = model, portrait = model, style = style, stance = stance,
                    resource = "Octagon/Characters/" + model, height = h, heightText = ht, weightText = wt, weightClass = cls, record = rec,
                    power = pow, speed = spd, chin = chin, cardio = cardio, reach = reach, shorts = shorts,
                    skin = new Color(.62f, .45f, .35f), gloves = new Color(.07f, .07f, .08f), placeholderIdentity = partner, trainingPartner = partner
                };
            Color red = new Color(.72f, .08f, .14f), blue = new Color(.13f, .29f, .68f), gold = new Color(.85f, .62f, .12f), green = new Color(.12f, .48f, .32f);
            // Babylon build roster (www/index.html PROF): names, nicknames, hometown, height/weight, records and stat multipliers.
            var fighters = new[]
            {
                P("clepto", "CLEPTO", "CHRIS HOFFMAN", "\"Cash Out\"", "clepto", "balanced", "Orthodox", "5'11\"", 1.80f, "125 lb", "Flyweight", "", 1.0f, 1.06f, .98f, 1.06f, 1.0f, red),
                P("tp", "TP", "TP", "\"Tone\"", "tp", "boxer", "Orthodox", "6'4\"", 1.93f, "235 lb", "Heavyweight", "", 1.12f, .95f, 1.08f, .96f, 1.04f, blue),
                P("sparring_mt", "NAK MUAY", "TRAINING PARTNER", "Muay Thai", "cf_lean", "muaythai", "Southpaw", "5'11\"", 1.80f, "165 lb", "Training partner", "", 1.0f, .98f, 1.0f, 1.05f, 1.04f, gold, true),
                P("sparring_wr", "GRAPPLER", "TRAINING PARTNER", "Wrestler", "cf_heavy", "wrestler", "Orthodox", "5'10\"", 1.77f, "205 lb", "Training partner", "", 1.03f, .97f, 1.05f, 1.08f, .96f, green, true),
                P("ben", "BEN KENNY", "BEN KENNY", "Middleweight Champion", "ben", "balanced", "Orthodox", "6'0\"", 1.83f, "185 lb", "Middleweight", "", 1.06f, 1.04f, 1.06f, 1.06f, 1.03f, red),
                P("shane", "SHANE KENNY", "SHANE KENNY", "Kickboxer", "shane", "muaythai", "Southpaw", "6'0\"", 1.83f, "145 lb", "Featherweight", "1-1-1", 1.02f, 1.06f, 1.0f, 1.05f, 1.04f, blue),
                P("hayden", "HAYDEN SMITH", "HAYDEN SMITH", "Speed striker", "hayden", "boxer", "Southpaw", "5'4\"", 1.63f, "125 lb", "Flyweight", "1-1", 1.00f /* Build 019 fairness audit: .92 won 17% */, 1.12f, .96f, 1.10f, .94f, red),
                P("joseph", "JOSEPH HAYDEN", "JOSEPH HAYDEN", "Pressure fighter", "joseph", "balanced", "Orthodox", "5'7\"", 1.70f, "135 lb", "Bantamweight", "1-2", 1.0f, 1.04f, .98f, 1.0f, .97f, blue),
                P("blake", "BLAKE BENNETT", "BLAKE BENNETT", "Wrestler", "blake", "wrestler", "Orthodox", "5'8\"", 1.73f, "135 lb", "Bantamweight", "3-3", .98f, 1.06f, 1.02f, 1.08f, .98f, green),
                P("james", "JAMES SARGENT", "JAMES SARGENT", "Power striker", "james", "boxer", "Orthodox", "6'1\"", 1.85f, "185 lb", "Middleweight", "1-1", 1.10f, 1.0f, 1.05f, 1.0f, 1.04f, red),
                P("justus", "JUSTUS HORNBUCKLE", "JUSTUS HORNBUCKLE", "Knockout artist", "justus", "boxer", "Orthodox", "6'2\"", 1.88f, "250 lb", "Heavyweight", "2-0", 1.18f, .92f, 1.12f, .95f, 1.06f, blue),
                P("sparring_ath", "ATHLETE", "TRAINING PARTNER", "All-rounder", "cf_ath", "balanced", "Orthodox", "6'0\"", 1.83f, "170 lb", "Training partner", "", 1.0f, 1.02f, 1.02f, 1.02f, 1.0f, gold, true),
                P("sparring_mid", "ROOKIE", "TRAINING PARTNER", "Prospect", "cf_mid", "balanced", "Orthodox", "5'9\"", 1.75f, "160 lb", "Training partner", "", .96f, 1.0f, .98f, 1.0f, .98f, blue, true),
                P("sparring_fem", "STRIKER", "TRAINING PARTNER", "Boxer", "cf_fem", "boxer", "Orthodox", "5'6\"", 1.68f, "125 lb", "Training partner", "", .94f, 1.08f, .96f, 1.06f, .95f, red, true),
            };
            fighters[0].cleptoLook = true; fighters[0].record = "";
            fighters[4].champion = true;

            return new CombatData { moves = moves.ToArray(), styles = styles, fighters = fighters, rules = new RulesDef() };
        }
    }
}
