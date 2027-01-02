using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TBC.Octagon.Editor
{
    /// <summary>Build 005 checks: career mode, swipe gestures, haptics, touch layouts, post effects, phone script compiles.</summary>
    public static partial class OctagonCI
    {
        static string CareerTestSave => Path.GetFullPath(OutDir + "/career_ci.json");

        static CareerCreateSpec TestSpec(string style = "boxer", string model = "cf_ath", string weight = "Lightweight")
        {
            var spec = new CareerCreateSpec { first = "Test", last = "Prospect", nickname = "The Test", model = model, weightClass = weight, style = style };
            spec.alloc[(int)CareerAttr.Punching] = 5; spec.alloc[(int)CareerAttr.Cardio] = 5; spec.alloc[(int)CareerAttr.Chin] = 5;
            return spec;
        }

        static bool CareerInvariants(CareerEngine c, out string why)
        {
            var S = c.S;
            why = "";
            foreach (var v in S.me.a) if (v < 1 || v > CareerData.MaxAttr) { why = "attribute out of range " + v; return false; }
            if (S.fatigue < 0 || S.fatigue > 100) { why = "fatigue " + S.fatigue; return false; }
            if (S.hype < 0 || S.hype > 100) { why = "hype " + S.hype; return false; }
            if (S.money < 0 || S.followers < 0 || S.energy < 0 || S.points < 0) { why = $"negative money/followers/energy/points {S.money}/{S.followers}/{S.energy}/{S.points}"; return false; }
            var seen = new HashSet<string>();
            foreach (var id in S.ranking) if (!seen.Add(id)) { why = "duplicate in ranking " + id; return false; }
            if (S.phase == CareerPhase.Pro && !S.ranking.Contains(CareerEngine.MeId)) { why = "pro but not in the division"; return false; }
            if (S.hasFight && c.Opponent == null) { why = "booked fight without an opponent " + S.fight.opp; return false; }
            if (S.champion && (S.ranking.Count == 0 || S.ranking[0] != CareerEngine.MeId)) { why = "champion flag without rank 0"; return false; }
            return true;
        }

        /// <summary>Career rules and the whole-career autopilot only (about a second). Batch: -executeMethod TBC.Octagon.Editor.OctagonCI.RunCareerBalance</summary>
        [MenuItem("Octagon Clash/Verify/Career balance (autopilot careers)", priority = 102)]
        public static void RunCareerBalance()
        {
            report.Clear(); failures = passes = 0;
            Directory.CreateDirectory(OutDir);
            CareerEngine.SavePathOverride = CareerTestSave;
            try { CareerTests(); }
            catch (Exception e) { Fail("exception: " + e); }
            finally { CareerEngine.DeleteSave(); CareerEngine.SavePathOverride = null; }
            Finish(Application.isBatchMode);
        }

        static void RunBuild005Tests()
        {
            Directory.CreateDirectory(OutDir);
            CareerEngine.SavePathOverride = CareerTestSave;
            try { CareerTests(); }
            finally { CareerEngine.DeleteSave(); CareerEngine.SavePathOverride = null; }
            SwipeTests();
            HapticsTests();
            PluginAndProfileTests();
            MobileTestFixes();
            PhoneScriptCompile();
        }

        // ------------------------------------------------------------------ fixes before the first phone test
        /// <summary>Build 015: a bone's name as a Mixamo rig has it (these checks were written for those), through the model's humanoid map.
        /// The rebuilt fighters' bones carry Unity's own names (Chest, LeftUpperArm, LeftLowerArm, Left Index Proximal...).</summary>
        static string MixamoName(string bone, Dictionary<string, string> human)
        {
            if (human == null || !human.TryGetValue(bone, out var h)) return bone;
            if (h == "Chest") return "Spine1";
            if (h == "UpperChest") return "Spine2";
            string side = h.StartsWith("Left") ? "Left" : h.StartsWith("Right") ? "Right" : "";
            string r = h.Substring(side.Length).Replace(" ", "");
            switch (r)
            {
                case "UpperArm": return side + "Arm";
                case "LowerArm": return side + "ForeArm";
                case "UpperLeg": return side + "UpLeg";
                case "LowerLeg": return side + "Leg";
                case "Toes": return side + "ToeBase";
            }
            if (r.StartsWith("Thumb") || r.StartsWith("Index") || r.StartsWith("Middle") || r.StartsWith("Ring") || r.StartsWith("Little")) return side + "Hand" + r;
            return side + r;
        }

        static bool IsArmBone(string name)
        {
            int c = name.LastIndexOf(':');
            string n = c >= 0 ? name.Substring(c + 1) : name;
            foreach (var side in new[] { "Left", "Right" })
                if (n.StartsWith(side + "Arm") || n.StartsWith(side + "ForeArm") || n.StartsWith(side + "Hand")) return true;
            return false;
        }

        /// <summary>Arm chain part of a bone: 1 upper arm, 2 forearm or hand; side +1 left, -1 right. Legs and hips are part 3, the rest 0.</summary>
        static (int part, int side) ArmPart(string name)
        {
            int c = name.LastIndexOf(':');
            string n = c >= 0 ? name.Substring(c + 1) : name;
            int side = n.StartsWith("Left") ? 1 : n.StartsWith("Right") ? -1 : 0;
            string r = side > 0 ? n.Substring(4) : side < 0 ? n.Substring(5) : n;
            if (side != 0 && r == "Arm") return (1, side);
            if (side != 0 && (r == "ForeArm" || r.StartsWith("Hand"))) return (2, side);
            if (n.StartsWith("Hips") || (side != 0 && (r.StartsWith("UpLeg") || r.StartsWith("Leg") || r.StartsWith("Foot") || r.StartsWith("Toe")))) return (3, side);
            return (0, side);
        }

        static void MobileTestFixes()
        {
            // shorts: some Babylon bodies had thigh/shorts vertices weighted to the arms, so raising the guard dragged flaps of shorts
            {
                int models = 0, bad = 0, badHands = 0; var sb = new StringBuilder(); var sbHands = new StringBuilder();
                foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/TBC/Octagon/Art/Fighters" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    var smr = go != null ? go.GetComponentInChildren<SkinnedMeshRenderer>() : null;
                    if (smr == null || smr.sharedMesh == null) continue;
                    var mesh = smr.sharedMesh; var bones = smr.bones; var bind = mesh.bindposes;
                    Dictionary<string, string> human = null;
                    if (AssetImporter.GetAtPath(path) is ModelImporter mi && mi.animationType == ModelImporterAnimationType.Human)
                    {
                        human = new Dictionary<string, string>();
                        foreach (var hb in mi.humanDescription.human) human[hb.boneName] = hb.humanName;
                    }
                    string Named(Transform b) => b == null ? "" : MixamoName(b.name, human);
                    int hips = Array.FindIndex(bones, b => b != null && Named(b).EndsWith("Hips"));
                    int spine1 = Array.FindIndex(bones, b => b != null && Named(b).EndsWith("Spine1"));
                    int head = Array.FindIndex(bones, b => b != null && Named(b).EndsWith("Head"));
                    if (hips < 0 || spine1 < 0 || head < 0) { Fail($"fighter rig missing hips/spine/head: {path}"); continue; }
                    Vector3 At(int i) => bind[i].inverse.MultiplyPoint3x4(Vector3.zero);
                    Vector3 up = (At(head) - At(hips)).normalized; float top = Vector3.Dot(At(spine1), up);
                    var arm = new bool[bones.Length];
                    for (int i = 0; i < bones.Length; i++) arm[i] = bones[i] != null && IsArmBone(Named(bones[i]));
                    var part = new (int part, int side)[bones.Length];
                    for (int i = 0; i < bones.Length; i++) part[i] = bones[i] != null ? ArmPart(Named(bones[i])) : (0, 0);
                    var verts = mesh.vertices; var w = mesh.boneWeights;
                    int n = 0, nh = 0;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        var bw = w[v];
                        int dom = bw.boneIndex0; float dw = bw.weight0;
                        if (bw.weight1 > dw) { dom = bw.boneIndex1; dw = bw.weight1; }
                        if (bw.weight2 > dw) { dom = bw.boneIndex2; dw = bw.weight2; }
                        if (bw.weight3 > dw) { dom = bw.boneIndex3; dw = bw.weight3; }
                        if (arm[dom])
                        {
                            // hands: forearm and hand vertices follow only their own arm; upper arms never follow the hips or legs
                            var (dp, ds) = part[dom];
                            float Foreign(int b, float wt) => wt <= 0 ? 0 : dp == 2 ? (part[b].part is 1 or 2 && part[b].side == ds ? 0 : wt)
                                : part[b].part == 3 || (part[b].part is 1 or 2 && part[b].side != ds) ? wt : 0;
                            if (Foreign(bw.boneIndex0, bw.weight0) + Foreign(bw.boneIndex1, bw.weight1) + Foreign(bw.boneIndex2, bw.weight2) + Foreign(bw.boneIndex3, bw.weight3) > .01f) nh++;
                            continue;
                        }
                        if (Vector3.Dot(verts[v], up) >= top) continue;
                        float armW = (arm[bw.boneIndex0] ? bw.weight0 : 0) + (arm[bw.boneIndex1] ? bw.weight1 : 0) + (arm[bw.boneIndex2] ? bw.weight2 : 0) + (arm[bw.boneIndex3] ? bw.weight3 : 0);
                        if (armW > .01f) n++;
                    }
                    models++; bad += n; badHands += nh;
                    if (n > 0) sb.Append($"{Path.GetFileNameWithoutExtension(path)} {n}  ");
                    if (nh > 0) sbHands.Append($"{Path.GetFileNameWithoutExtension(path)} {nh}  ");
                }
                Check(models >= 16 && bad == 0, $"shorts fix: no thigh or shorts vertex follows the arms on any of the {models} fighter bodies{(bad > 0 ? " (bad: " + sb + ")" : "")}");
                Check(models >= 16 && badHands == 0, $"hands fix: no hand or forearm vertex follows the thighs, hips or torso, and no upper arm follows the hips or legs, on any of the {models} fighter bodies{(badHands > 0 ? " (bad: " + sbHands + ")" : "")}");
            }
            // skin gloss: .85 x the gloss map (x1.2 with sweat) read as plastic
            {
                float maxSkin = 0, belt = 0; int mats = 0;
                foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/TBC/Octagon/Art/Fighters" }))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                    if (m == null || !m.HasProperty("_Smoothness")) continue;
                    if (m.name.StartsWith("belt")) belt = m.GetFloat("_Smoothness");
                    else { maxSkin = Mathf.Max(maxSkin, m.GetFloat("_Smoothness")); mats++; }
                }
                Check(mats >= 16 && maxSkin <= .65f && belt >= .8f, $"fighter skin less plastic: gloss multiplier {maxSkin:0.00} on {mats} bodies (belt stays {belt:0.00})");
            }
            // portraits: graded (no longer overexposed)
            {
                float maxLum = 0; int count = 0; string brightest = "";
                foreach (var f in Directory.GetFiles("Assets/TBC/Octagon/Resources/Octagon/UI/Portraits", "*.png"))
                {
                    var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(f));
                    double lum = 0; int n = 0;
                    foreach (var c in t.GetPixels32()) if (c.a > 200) { lum += (.2126 * c.r + .7152 * c.g + .0722 * c.b) / 255.0; n++; }
                    UnityEngine.Object.DestroyImmediate(t);
                    float mean = (float)(lum / Math.Max(1, n)); count++;
                    if (mean > maxLum) { maxLum = mean; brightest = Path.GetFileNameWithoutExtension(f); }
                }
                Check(count >= 15 && maxLum < .6f, $"portraits graded: {count} portraits, brightest mean {maxLum:0.00} ({brightest})"); // Build 008: Clepto has one look (15)
            }
            // menu theme
            {
                const string path = "Assets/TBC/Octagon/Resources/Octagon/Audio/theme.ogg";
                var ai = AssetImporter.GetAtPath(path) as AudioImporter;
                var clip = Resources.Load<AudioClip>(MenuMusic.ClipPath);
                var st = ai != null ? ai.defaultSampleSettings : default;
                Check(ai != null && clip != null && clip.length > 120f && st.loadType == AudioClipLoadType.Streaming && st.compressionFormat == AudioCompressionFormat.Vorbis,
                    $"menu theme: Holiday Havoc (instrumental) {(clip != null ? clip.length : 0):0} s, {(ai != null ? st.loadType + " " + st.compressionFormat : "missing")}");
            }
        }

        static void CareerTests()
        {
            var data = CombatData.Load();
            var spec = TestSpec();
            var c = CareerEngine.Create(spec, 1234, data.fighters);
            var S = c.S;
            var tmpl = CareerData.Template("boxer");
            Check(S.phase == CareerPhase.HouseEntry && S.hasFight && S.fight.house && c.Opponent != null,
                $"career: a new fighter enters the {CareerEngine.HouseShow} with an entry fight booked vs {c.Opponent?.FullName}");
            Check(S.me.a[(int)CareerAttr.Punching] == tmpl[0] + 5 && S.me.a[(int)CareerAttr.Kicking] == tmpl[2],
                $"career: create-a-fighter = style template + allocated points (punching {S.me.a[0]} = {tmpl[0]} + 5)");
            Check(S.ranking.Count >= 16 && S.world.Count >= S.ranking.Count, $"career: a full {c.Division} division is generated ({S.ranking.Count} ranked, {S.world.Count} fighters in the world)");
            var c2 = CareerEngine.Create(TestSpec(), 1234, data.fighters);
            Check(JsonUtility.ToJson(c.S) == JsonUtility.ToJson(c2.S), "career: creation is repeatable from a seed (saves and tests are deterministic)");
            var w = CareerEngine.Create(TestSpec("wrestler", "cf_fem", "Strawweight"), 99, data.fighters);
            Check(w.S.women && w.LimitLbs == 115 && w.S.me.model == "cf_fem", $"career: women's division ({w.Division}, {w.LimitLbs} lbs)");

            // fight engine bridge: career fighters play in the real fight sim
            {
                var me = c.ToDef(S.me, "career_me", data, true);
                bool inRange = me.power >= .79f && me.power <= 1.23f && me.speed >= .89f && me.speed <= 1.11f && me.chin >= .7f && me.cardio >= .7f;
                Check(inRange, $"career: attributes become fight multipliers (power {me.power:0.00} speed {me.speed:0.00} chin {me.chin:0.00} cardio {me.cardio:0.00})");
                c.RegisterForFight(data, "career_me", "career_opp");
                Check(data.HasRuntimeFighter("career_me") && data.HasRuntimeFighter("career_opp") && data.Fighter("career_me") != null,
                    "career: the player and the opponent are registered as runtime fighters");
                var sim = new FightSim(data, new FightConfig { fighterA = "career_me", fighterB = "career_opp", rounds = 1, roundSeconds = 60, seed = 5, difficulty = Difficulty.Normal });
                sim.phase = FightPhase.Fighting;
                var ba = new CpuBrain(0, Difficulty.Normal, 6); var bb = new CpuBrain(1, Difficulty.Normal, 7);
                bool nan = false; int thrown = 0;
                for (int t = 0; t < 60 * 60 && sim.phase != FightPhase.Over; t++)
                {
                    sim.Tick(ba.Finalize(ba.Think(sim)), bb.Finalize(bb.Think(sim)));
                    ba.PostTick(sim); bb.PostTick(sim); sim.events.Clear();
                    if (float.IsNaN(sim.f[0].pos.x) || float.IsNaN(sim.f[1].hp)) nan = true;
                }
                thrown = sim.f[0].stats.thrown + sim.f[1].stats.thrown;
                Check(!nan && thrown > 20 && string.Equals(sim.f[0].def.fullName, S.me.FullName, StringComparison.OrdinalIgnoreCase), $"career: a 60 s bout between career fighters runs cleanly ({thrown} strikes thrown, {sim.f[0].def.fullName} vs {sim.f[1].def.fullName})");
            }

            // training
            {
                var t = CareerEngine.Create(TestSpec(), 7, data.fighters);
                float xp0 = 0; foreach (var x in t.S.xp) xp0 += x;
                int e0 = t.S.energy; float f0 = t.S.fatigue;
                t.Train(CareerSession.Boxing, 1.1f);
                float xp1 = 0; foreach (var x in t.S.xp) xp1 += x;
                Check(t.S.energy == e0 - 1 && xp1 > xp0 && t.S.fatigue > f0, $"career: a training session spends energy, adds XP and fatigue (energy {e0}->{t.S.energy}, fatigue {f0:0}->{t.S.fatigue:0})");
                var q = CareerEngine.Create(TestSpec(), 7, data.fighters);
                q.Train(CareerSession.Boxing, 1.2f); var played = q.S.xp[(int)CareerAttr.Punching];
                var r = CareerEngine.Create(TestSpec(), 7, data.fighters);
                r.Train(CareerSession.Boxing); var quick = r.S.xp[(int)CareerAttr.Punching];
                Check(played > quick, $"career: a great played drill beats a quick session ({played:0.0} vs {quick:0.0} punching XP)");
                for (int g = 0; g < 10 && t.S.energy > 0; g++) t.Train(CareerSession.Conditioning);
                Check(!t.CanTrain(CareerSession.Boxing, out string why) && why.Length > 0, "career: no energy left = no more sessions this week (" + why + ")");
                t.S.points = 3; int p0 = t.S.me.a[(int)CareerAttr.Kicking];
                Check(t.Spend(CareerAttr.Kicking) && t.S.me.a[(int)CareerAttr.Kicking] == p0 + 1 && t.S.points == 2, "career: skill points raise an attribute");
            }

            // every story event and choice applies cleanly
            {
                string baseJson = JsonUtility.ToJson(c.S);
                int applied = 0; var problems = new List<string>();
                foreach (var e in CareerEvents.All)
                    for (int i = 0; i < e.choices.Length; i++)
                    {
                        var copy = new CareerEngine(JsonUtility.FromJson<CareerSave>(baseJson));
                        copy.S.pendingEvent = e.id;
                        try
                        {
                            string text = copy.Fill(e.text);
                            string line = copy.Choose(i);
                            if (text.Contains("{") || line.Contains("{")) problems.Add(e.id + " leaves a {placeholder}");
                            if (!string.IsNullOrEmpty(copy.S.pendingEvent)) problems.Add(e.id + " stays pending");
                            if (!CareerInvariants(copy, out string why) && !copy.Retired) problems.Add(e.id + "/" + i + ": " + why);
                            if (e.choices[i].retire != copy.Retired) problems.Add(e.id + "/" + i + " retire mismatch");
                            applied++;
                        }
                        catch (Exception ex) { problems.Add(e.id + "/" + i + ": " + ex.GetType().Name + " " + ex.Message); }
                    }
                Check(problems.Count == 0 && CareerEvents.All.Length >= 20, $"career: {CareerEvents.All.Length} story events, {applied} choices apply cleanly" + (problems.Count > 0 ? " — " + string.Join("; ", problems) : ""));
                var coach = new CareerEngine(JsonUtility.FromJson<CareerSave>(baseJson));
                coach.S.pendingEvent = "coach_pick"; coach.Choose(0);
                var coach2 = new CareerEngine(JsonUtility.FromJson<CareerSave>(baseJson));
                coach2.S.pendingEvent = "coach_pick"; coach2.Choose(1);
                Check((coach.S.coach == "grappling" || coach.S.coach == "striking") && coach.S.coach != coach2.S.coach, $"career: Fight House team pick sets the coach ({coach.S.coach} / {coach2.S.coach})");
            }

            // a whole career on autopilot: train, spend points, answer story events, take offers, fight
            foreach (int seed in new[] { 11, 12, 13 })
            {
                var a = CareerEngine.Create(TestSpec(seed == 12 ? "wrestler" : seed == 13 ? "muaythai" : "boxer"), seed, data.fighters);
                var phases = new List<CareerPhase> { a.S.phase };
                int weeks = 0, fights = 0, bestRank = 99, titleFights = 0, peakOvr = 0, peakAge = 0, firstTitleAge = 0;
                string broken = "";
                var plan = new[] { CareerSession.Boxing, CareerSession.Wrestling, CareerSession.Sparring, CareerSession.JiuJitsu, CareerSession.Kickboxing, CareerSession.Conditioning };
                try
                {
                    while (!a.Retired && weeks < 52 * 22)
                    {
                        var ev = a.PendingEvent;
                        if (ev != null)
                        {
                            int pick = 0;
                            if (ev.id == "retire_call") for (int i = 0; i < ev.choices.Length; i++) if (ev.choices[i].retire == (a.S.me.age >= 38)) pick = i;
                            a.Choose(pick);
                            if (a.Retired) break;
                        }
                        if (a.FightWeek)
                        {
                            if (a.S.fight.title) titleFights++;
                            if (a.CanTrain(CareerSession.WeightCut, out _)) a.Train(CareerSession.WeightCut);
                            a.WeighIn();
                            a.ApplyResult(a.SimulateFight());
                            fights++;
                        }
                        else
                        {
                            for (int k = 0; k < 3; k++)
                            {
                                var s = a.S.fatigue > 60 ? CareerSession.Recovery : plan[(weeks + k) % plan.Length];
                                if (a.CanTrain(s, out _)) a.Train(s, .9f);
                                else if (a.CanTrain(CareerSession.Recovery, out _)) a.Train(CareerSession.Recovery);
                            }
                            for (int guard = 0; guard < 20 && a.S.points > 0; guard++)
                            {
                                int low = 0; for (int i = 1; i < CareerData.AttrCount; i++) if (a.S.me.a[i] < a.S.me.a[low]) low = i;
                                if (!a.Spend((CareerAttr)low)) break;
                            }
                            if (a.S.phase == CareerPhase.Pro && !a.S.hasFight && a.S.offers.Count > 0)
                            {
                                int title = a.S.offers.FindIndex(o => o.title);
                                a.Accept(title >= 0 ? title : a.RandInt(0, a.S.offers.Count)); // title shots always, otherwise any offer
                            }
                            if (a.PendingEvent == null) a.EndWeek();
                        }
                        weeks++;
                        if (phases[phases.Count - 1] != a.S.phase) phases.Add(a.S.phase);
                        if (a.S.me.Overall > peakOvr) { peakOvr = a.S.me.Overall; peakAge = a.S.me.age; }
                        if (a.S.champion && firstTitleAge == 0) firstTitleAge = a.S.me.age;
                        if (a.S.phase == CareerPhase.Pro) bestRank = Mathf.Min(bestRank, a.RankOf(CareerEngine.MeId));
                        if (!a.Retired && !CareerInvariants(a, out string why)) { broken = $"week {a.S.week}: {why}"; break; }
                    }
                }
                catch (Exception ex) { broken = ex.ToString(); }
                var m = a.S.me;
                Info($"career autopilot seed {seed} ({m.style}): {weeks} turns, {fights} fights, record {m.Record} ({m.finishes} finishes), phases {string.Join(" > ", phases)}, " +
                     $"best rank {(bestRank == 0 ? "CHAMPION" : "#" + bestRank)}, title fights {titleFights}, titles won {a.S.titleWins} (first at {firstTitleAge}), defenses {a.S.defenses}, peak OVR {peakOvr} at {peakAge}, final OVR {m.Overall}, " +
                     $"age {m.age}, ${a.S.money:N0}, {a.S.followers:N0} followers ({a.Stardom}), legacy {a.S.legacy}");
                Check(broken.Length == 0, $"career autopilot seed {seed}: no rule breaks over a whole career" + (broken.Length > 0 ? " — " + broken : ""));
                Check(phases.Contains(CareerPhase.Pro) && fights >= 10 && m.wins > 0, $"career autopilot seed {seed}: reaches the pro division and builds a record ({m.Record})");
                Check(fights <= 90 && a.S.defenses <= 25 && peakOvr <= 95, $"career autopilot seed {seed}: a believable career ({fights} fights, {a.S.defenses} defenses, peak OVR {peakOvr})");
            }

            // sim camp and time off between pro fights
            {
                var sc = CareerEngine.Create(TestSpec(), 21, data.fighters);
                int w0 = sc.S.week;
                var lines = sc.AutoCamp();
                bool stopped = sc.FightWeek || sc.PendingEvent != null;
                Check(stopped && sc.S.week > w0 && lines.Count >= 2, $"career: SIM CAMP trains through the weeks and stops at fight week or a story ({string.Join(" | ", lines)})");
                var pro = CareerEngine.Create(TestSpec(), 22, data.fighters);
                pro.S.phase = CareerPhase.Pro; pro.S.ranking.Insert(10, CareerEngine.MeId); pro.S.hasFight = false; pro.S.offers.Clear();
                pro.MakeOffers(); pro.Accept(0);
                while (!pro.FightWeek) { pro.S.pendingEvent = ""; pro.EndWeek(); }
                pro.ApplyResult(new CareerOutcome { winner = 1, method = FightMethod.KO, round = 1, time = 60, played = false });
                int rest = pro.S.restWeeks;
                bool noOffers = pro.S.offers.Count == 0;
                for (int k = 0; k < rest; k++) { pro.S.pendingEvent = ""; pro.EndWeek(); }
                Check(rest >= 8 && noOffers && pro.S.offers.Count > 0, $"career: a KO loss means a medical suspension ({rest} weeks) before new offers arrive ({pro.S.offers.Count} after)");
            }

            // save / load
            {
                c.Save();
                var l = CareerEngine.Load();
                Check(l != null && JsonUtility.ToJson(l.S) == JsonUtility.ToJson(c.S), "career: save and load round-trip the whole career");
                // Build 008: a Build 007 save has eleven skills; it loads with SUBMISSIONS worked out from the ground game
                {
                    var old = JsonUtility.FromJson<CareerSave>(JsonUtility.ToJson(c.S));
                    int[] Cut(int[] a) { var b = new int[11]; Array.Copy(a, b, 11); return b; }
                    old.me.a = Cut(old.me.a); foreach (var wf in old.world) wf.a = Cut(wf.a);
                    old.xp = new float[11]; old.version = 1;
                    File.WriteAllText(CareerEngine.SavePath, JsonUtility.ToJson(old));
                    var m = CareerEngine.Load();
                    bool ok = m != null && m.S.version >= 2 && m.S.me.a.Length == CareerData.AttrCount && m.S.xp.Length == CareerData.AttrCount && m.S.world.All(wf => wf.a.Length == CareerData.AttrCount);
                    bool kept = ok && Enumerable.Range(0, 11).All(i => m.S.me.a[i] == c.S.me.a[i]);
                    int sub = ok ? m.S.me.a[(int)CareerAttr.Submissions] : -1, ground = c.S.me.a[(int)CareerAttr.Ground];
                    int boxerGap = ok ? m.S.world.Where(wf => wf.style == "boxer").Select(wf => wf.a[(int)CareerAttr.Ground] - wf.a[(int)CareerAttr.Submissions]).DefaultIfEmpty(10).Min() : -1;
                    Check(ok && kept && sub >= 25 && sub <= 96 && Mathf.Abs(sub - ground) <= 10 && boxerGap >= 0,
                          $"career: a Build 007 save (eleven skills) loads with SUBMISSIONS {sub} from ground {ground}, the rest kept, the world padded, a boxer a step behind");
                    c.Save();
                }
                // Build 019: a damaged save falls back to its backup (save019 tests that); with no backup it is ignored instead of crashing
                foreach (var f in new[] { CareerEngine.SavePath + ".bak", CareerEngine.SavePath + ".tmp" }) if (File.Exists(f)) File.Delete(f);
                File.WriteAllText(CareerEngine.SavePath, "{ broken json");
                Check(CareerEngine.Load() == null, "career: a corrupt save with no backup is ignored instead of crashing");
                CareerEngine.DeleteSave();
                Check(!CareerEngine.HasSave, "career: delete save");
            }

            CareerRules013(data); // Build 013: Career 2.0
        }

        static void SwipeTests()
        {
            var sw = new SwipeRecognizer();
            Vector2 p = new Vector2(500, 300);
            sw.Begin(p, 0); var tap = sw.End(p + new Vector2(4, 3), .12f);
            sw.Begin(p, 0); var up = sw.Move(p + new Vector2(6, 60), .05f); sw.End(p + new Vector2(6, 62), .08f);
            sw.Begin(p, 0); var down = sw.Move(p + new Vector2(-4, -58), .05f); sw.End(p, .08f);
            sw.Begin(p, 0); var left = sw.Move(p + new Vector2(-62, 8), .04f); sw.End(p, .07f);
            sw.Begin(p, 0); var right = sw.Move(p + new Vector2(70, -10), .04f); sw.End(p, .07f);
            Check(tap == Gesture.Tap && up == Gesture.Up && down == Gesture.Down && left == Gesture.Left && right == Gesture.Right,
                $"swipe: tap {tap} · up {up} · down {down} · left {left} · right {right}");
            sw.Begin(p, 0);
            var g1 = sw.Move(p + new Vector2(0, 60), .05f);
            var g2 = sw.Move(p + new Vector2(64, 62), .1f);
            var g3 = sw.End(p + new Vector2(66, 64), .14f);
            Check(g1 == Gesture.Up && g2 == Gesture.Right && g3 == Gesture.None && sw.Fired == 2, $"swipe: one drag up then across throws a cross-hook combination ({g1}, {g2}, fired {sw.Fired})");
            sw.Begin(p, 0);
            var h1 = sw.Move(p + new Vector2(3, 2), .25f);
            bool holding = sw.Holding;
            var h2 = sw.End(p + new Vector2(3, 2), .9f);
            Check(h1 == Gesture.None && holding && h2 == Gesture.None, "swipe: touch and hold blocks and does not throw a jab on release");
            sw.Begin(p, 0); var flick = sw.End(p + new Vector2(0, 42), .05f);
            sw.Begin(p, 0); var lazy = sw.End(p + new Vector2(30, 0), .5f);
            Check(flick == Gesture.Up && lazy == Gesture.None, $"swipe: a fast flick that lifts early still counts ({flick}); a lazy short drag does nothing ({lazy})");
        }

        static void HapticsTests()
        {
            var cases = new (FightEventType t, int a, int d, float dmg, bool ctr, HapticKind want)[]
            {
                (FightEventType.Hit, 0, 1, 4f, false, HapticKind.Light),
                (FightEventType.Hit, 0, 1, 8f, false, HapticKind.Medium),
                (FightEventType.Hit, 0, 1, 14f, false, HapticKind.Heavy),
                (FightEventType.Counter, 1, 0, 6f, true, HapticKind.Heavy),
                (FightEventType.Hit, 1, 0, 5f, false, HapticKind.Medium),
                (FightEventType.Blocked, 1, 0, 0f, false, HapticKind.Tick),
                (FightEventType.Blocked, 0, 1, 0f, false, HapticKind.None),
                (FightEventType.Knockdown, 0, 1, 0f, false, HapticKind.Knockdown),
                (FightEventType.KO, 1, 0, 0f, false, HapticKind.Knockout),
                (FightEventType.TakedownLanded, 0, 1, 0f, false, HapticKind.Medium),
                (FightEventType.RoundStart, -1, -1, 0f, false, HapticKind.Bell),
            };
            var bad = new StringBuilder();
            foreach (var k in cases)
            {
                var got = Haptics.ForEvent(k.t, k.a, k.d, k.dmg, k.ctr);
                if (got != k.want) bad.Append($"{k.t} {k.a}->{k.d} {k.dmg}: {got} (want {k.want}); ");
            }
            Check(bad.Length == 0, "haptics: fight events map to feel (landing, taking, blocking, knockdowns, KOs, takedowns, bell)" + (bad.Length > 0 ? " — " + bad : ""));
            int level = Haptics.Level;
            Haptics.Level = 0; int n0 = Haptics.Count; Haptics.Play(HapticKind.Heavy);
            bool offOk = Haptics.Count == n0;
            Haptics.Level = 2; Haptics.Play(HapticKind.Knockout);
            bool onOk = Haptics.Count == n0 + 1 && Haptics.Last == HapticKind.Knockout;
            int n1 = Haptics.Count; Haptics.Play(HapticKind.Light); Haptics.Play(HapticKind.Light);
            bool throttled = Haptics.Count == n1;
            Haptics.Level = level;
            Check(offOk && onOk && throttled, $"haptics: setting OFF is silent, STRONG plays, a weaker buzz right after a KO is dropped (off {offOk}, on {onOk}, throttle {throttled})");
            Haptics.Stop();
        }

        static void PluginAndProfileTests()
        {
            OctagonTools.ConfigureNativePlugins();
            var pi = AssetImporter.GetAtPath(OctagonTools.IosHapticsPlugin) as PluginImporter;
            Check(pi != null && pi.GetCompatibleWithPlatform(BuildTarget.iOS) && !pi.GetCompatibleWithPlatform(BuildTarget.Android) && !pi.GetCompatibleWithEditor() && !pi.GetCompatibleWithAnyPlatform(),
                "iOS Taptic Engine plugin is set to iOS only");
            var prof = Resources.Load<VolumeProfile>(BroadcastLook.ProfileResource);
            Check(prof != null && prof.Has<ScreenSpaceLensFlare>() && prof.Has<MotionBlur>(), "broadcast profile asset carries lens flare and motion blur (shader variants kept in phone builds)");
        }

        /// <summary>Compiles the game's scripts the way an Android and an iOS player build would (platform defines on), so
        /// the JNI vibration and the Taptic Engine bridge are type-checked without a full device build.</summary>
        static void PhoneScriptCompile()
        {
            foreach (var (target, group) in new[] { (BuildTarget.Android, BuildTargetGroup.Android), (BuildTarget.iOS, BuildTargetGroup.iOS) })
            {
                if (!BuildPipeline.IsBuildTargetSupported(group, target)) { Info($"{target} build support not installed; player script compile skipped"); continue; }
                string outDir = "Temp/OctagonPlayerScripts/" + target;
                try
                {
                    Directory.CreateDirectory(outDir); // the compiler does not create missing parents (it logged a CreateDirectory failure)
                    var res = PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings { target = target, group = group, options = ScriptCompilationOptions.None }, outDir);
                    bool ok = res.assemblies != null && res.assemblies.Contains("Assembly-CSharp.dll");
                    Check(ok, $"player scripts compile for {target} with its platform defines ({(res.assemblies != null ? res.assemblies.Count : 0)} assemblies)");
                }
                catch (Exception e) { Fail($"player script compile for {target}: {e.Message}"); }
            }
        }

        // ------------------------------------------------------------------ captures and live checks with the director
        static void CaptureBuild005(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var h = dir.DebugHud;
            string prevTouch = PlayerPrefs.GetString("octagon.touch", "");
            CareerEngine.SavePathOverride = CareerTestSave;
            CareerEngine.DeleteSave();
            try
            {
                // ---- post effects per quality preset
                dir.DebugStartFight(0, 0, 1);
                dir.DebugAttachHud();
                dir.DebugSetQuality(QualityPreset.Quality);
                bool hi = dir.DebugLook.FlareOn && dir.DebugLook.MotionBlurOn;
                dir.DebugSetQuality(QualityPreset.Performance);
                bool low = !dir.DebugLook.FlareOn && !dir.DebugLook.MotionBlurOn;
                dir.DebugSetQuality(QualityPreset.Quality);
                Check(hi && low, "graphics: lens flare streaks and strike motion blur on Quality, off on Performance");

                // ---- HUD garbage per frame (GC hitches are the main source of stutter on phones)
                {
                    var sim = dir.Sim;
                    Settle(dir, 1.2f);
                    for (int k = 0; k < 10; k++) h.UpdateFight(sim, 1f / 60, false, "");
                    long b0 = GC.GetAllocatedBytesForCurrentThread();
                    for (int k = 0; k < 120; k++) { sim.Tick(default, default); sim.events.Clear(); h.UpdateFight(sim, 1f / 60, false, ""); }
                    long per = (GC.GetAllocatedBytesForCurrentThread() - b0) / 120;
                    Info($"fight HUD allocates {per} bytes per frame");
                    Check(per < 1024, $"smoother play: the fight HUD makes almost no garbage per frame ({per} bytes)");
                }

                // ---- touch layouts
                h.ResetTouchLayout();
                h.SetScheme("buttons");
                h.DebugSetLefty(false);
                dir.DebugStartFight(0, 0, 2);
                h.ShowTouchControls = true; h.Device = PromptDevice.Touch;
                h.ShowScreen("fight");
                bool buttons = h.TouchVisible("jab") && h.TouchVisible("block") && h.TouchVisible("kick") && !h.SwipePadVisible;
                h.SetScheme("swipe");
                bool swipe = !h.TouchVisible("jab") && !h.TouchVisible("cross") && !h.TouchVisible("block") && h.TouchVisible("kick") && h.TouchVisible("grab") && h.TouchVisible("level") && h.SwipePadVisible;
                Check(buttons && swipe, $"controls: BUTTONS shows every strike; SWIPE hides the punch and block buttons for gestures and keeps kicks, grab, slip, level (buttons {buttons}, swipe {swipe})");
                var tg = h.DebugApplyGesture(Gesture.Tap); var ug = h.DebugApplyGesture(Gesture.Up); var lg = h.DebugApplyGesture(Gesture.Left); var dg = h.DebugApplyGesture(Gesture.Down);
                Check(tg.jab && ug.cross && lg.hook && dg.uppercut, "controls: gestures throw jab (tap), cross (up), hook (side), uppercut (down)");
                Settle(dir, 1.2f);
                for (int k = 0; k < 6; k++) dir.DebugRender(1f / 30);
                Shot(cam, rt, "14a_touch_swipe_scheme");
                h.DebugSetLefty(true);
                bool mirrored = h.TouchAnchor("kick") == new Vector2(0, 0) && h.TouchPosition("kick").x > 0 && h.StickHome.x < 0;
                Check(mirrored, $"controls: left-handed mirror puts strikes on the left and the stick on the right (kick at {h.TouchPosition("kick")}, stick {h.StickHome})");
                dir.DebugRender(1f / 30);
                Shot(cam, rt, "14b_touch_left_handed");
                h.DebugSetLefty(false);
                h.SetScheme("buttons");
                dir.DebugHudAction("layout");
                Check(h.CurrentScreen == "layout" && h.LayoutEditorVisible, "controls: the touch layout editor opens");
                h.SelectTouchButton(1);
                Vector2 before = h.TouchPosition("jab"); float size0 = h.TouchSize("jab");
                h.MoveTouchButton(1, new Vector2(-40, 30));
                h.ResizeTouch(.2f);
                Vector2 after = h.TouchPosition("jab"); float size1 = h.TouchSize("jab");
                h.SaveTouchLayout();
                string json = PlayerPrefs.GetString("octagon.touch", "");
                var saved = JsonUtility.FromJson<TouchLayoutData>(json);
                var savedJab = saved?.buttons.Find(x => x.id == "jab");
                Check(Vector2.Distance(after, before + new Vector2(-40, 30)) < .5f && size1 > size0 * 1.15f && savedJab != null && Mathf.Abs(savedJab.x - after.x) < .5f,
                    $"controls: drag and resize a button, saved for next time (jab {before} -> {after}, size {size0:0} -> {size1:0})");
                for (int k = 0; k < 4; k++) dir.DebugRender(1f / 30);
                Shot(cam, rt, "14c_touch_layout_editor");
                h.ResetTouchLayout();
                Check(Vector2.Distance(h.TouchPosition("jab"), before) < .5f, "controls: reset restores the default layout");
                dir.DebugHudAction("layout-done");
                h.ShowTouchControls = false; h.Device = PromptDevice.Keyboard;

                // ---- mobile test fixes: menu music on the front end only, shorts and guard close-ups on the four fixed bodies
                {
                    var mus = dir.DebugMusic;
                    if (PlayerPrefs.GetInt("octagon.muted", 0) == 1) dir.DebugHudAction("mute");
                    dir.DebugFrontEnd("main", 0, 1);
                    for (int k = 0; k < 45; k++) dir.DebugRender(1f / 30, true);
                    bool menuOn = mus.Available && mus.Active && mus.Volume > .3f;
                    float menuVol = mus.Volume;
                    dir.DebugStartFight(0, 0, 1);
                    for (int k = 0; k < 30; k++) dir.DebugRender(1f / 30);
                    bool fightOff = !mus.Active && mus.Volume <= 0f;
                    dir.DebugFrontEnd("main", 0, 1);
                    for (int k = 0; k < 10; k++) dir.DebugRender(1f / 30, true);
                    bool back = mus.Active && mus.Volume > 0f;
                    dir.DebugHudAction("mute");
                    for (int k = 0; k < 30; k++) dir.DebugRender(1f / 30, true);
                    bool muteOff = !mus.Active;
                    dir.DebugHudAction("mute");
                    Check(menuOn && fightOff && back && muteOff, $"menu theme fades in on the menus ({menuVol:0.00}), out and paused for fights ({fightOff}), resumes on return ({back}), obeys mute ({muteOff})");

                    int Idx(string id) => Array.FindIndex(dir.Data.fighters, f => f.id == id);
                    void Close(int who, string name, float aim = .12f)
                    {
                        var v = dir.DebugView(who); var o = dir.DebugView(1 - who);
                        var hp = v?.Bone(HumanBodyBones.Hips); var op = o?.Bone(HumanBodyBones.Hips);
                        if (hp == null || op == null) { Fail("shorts close-up: no rig for " + name); return; }
                        Vector3 p = hp.position, toOpp = op.position - p; toOpp.y = 0; toOpp.Normalize();
                        Vector3 side = Vector3.Cross(Vector3.up, toOpp);
                        cam.transform.position = p + toOpp * .95f + side * 1.3f + Vector3.up * (aim + .18f);
                        cam.transform.LookAt(p + Vector3.up * aim);
                        float fov = cam.fieldOfView; cam.fieldOfView = 40f;
                        Shot(cam, rt, name);
                        cam.fieldOfView = fov;
                    }
                    foreach (var (a, b, shot) in new[] { ("sparring_mid", "sparring_mt", "16a_shorts_rookie_vs_nak_muay"), ("sparring_ath", "sparring_wr", "16b_shorts_athlete_vs_grappler") })
                    {
                        int ia = Idx(a), ib = Idx(b);
                        if (ia < 0 || ib < 0) { Fail("shorts close-up: roster ids missing " + a + " / " + b); continue; }
                        dir.DebugStartFight(0, ia, ib);
                        Settle(dir, 1.3f);
                        for (int k = 0; k < 12; k++) dir.DebugRender(1f / 30);
                        Close(1, shot + "_b");
                        Close(0, shot + "_a");
                        // the guard at chest height: hands and wrists (the mirror fault of the shorts) below the HUD
                        string hands = shot.Replace("_shorts_", "_hands_").Replace("16a_", "16c_").Replace("16b_", "16d_");
                        Close(1, hands + "_b", .5f);
                        Close(0, hands + "_a", .5f);
                    }
                }

                // ---- settings rows
                dir.DebugFrontEnd("main", 0, 1);
                dir.DebugHudAction("settings");
                int lv = Haptics.Level;
                dir.DebugHudAction("haptics");
                bool hapticCycled = Haptics.Level != lv;
                dir.DebugHudAction("haptics"); dir.DebugHudAction("haptics");
                Check(hapticCycled && Haptics.Level == lv, $"settings: haptics cycles STRONG / LIGHT / OFF (back to {lv})");
                int fps0 = dir.TargetFps();
                dir.DebugHudAction("fps");
                int fps1 = dir.TargetFps();
                for (int k = 0; k < 3; k++) dir.DebugHudAction("fps");
                Check(fps1 == 30 && dir.TargetFps() == fps0, $"settings: frame rate AUTO / 30 / 60 / 120 ({fps0} -> {fps1} -> back to {dir.TargetFps()})");
                for (int k = 0; k < 6; k++) dir.DebugRender(1f / 30, true);
                Shot(cam, rt, "14d_settings_controls");
                dir.DebugSettingsNav(0, false, true);

                // ---- career mode screens
                dir.DebugCareerOpen();
                Check(dir.DebugCareerScreen == "Create", "career: with no save, CAREER opens create-a-fighter");
                dir.DebugCareerType("Marcus");
                dir.DebugCareerEndEdit(true);
                Check(dir.DebugCareerSpec != null && dir.DebugCareerSpec.first == "Marcus", "career: name entry (typed first name " + dir.DebugCareerSpec?.first + ")");
                for (int k = 0; k < 20; k++) dir.DebugRender(1f / 30, true);
                Shot(cam, rt, "15a_career_create");
                dir.DebugCareerShow("Attributes", 0);
                for (int k = 0; k < 6; k++) dir.DebugRender(1f / 30, true);
                Shot(cam, rt, "15b_career_attributes");
                var spec = TestSpec();
                spec.first = "Marcus"; spec.last = "Reyes"; spec.nickname = "Downtown"; spec.hometown = "Port Huron, MI";
                dir.DebugCareerCreate(spec, 77);
                var c = dir.DebugCareer;
                Check(dir.DebugCareerScreen == "Hub" && c != null && CareerEngine.HasSave, "career: created and saved; the hub opens");
                for (int k = 0; k < 8; k++) dir.DebugRender(1f / 30, true);
                Shot(cam, rt, "15c_career_hub");
                dir.DebugCareerShow("Train", 0);
                for (int k = 0; k < 6; k++) dir.DebugRender(1f / 30, true);
                Shot(cam, rt, "15d_career_train");
                dir.DebugCareerShow("Rankings", 0);
                for (int k = 0; k < 4; k++) dir.DebugRender(1f / 30, true);
                Shot(cam, rt, "15e_career_rankings");
                c.S.pendingEvent = "coach_pick";
                dir.DebugCareerShow("Event", 0);
                for (int k = 0; k < 4; k++) dir.DebugRender(1f / 30, true);
                Shot(cam, rt, "15f_career_story_event");
                dir.DebugCareerActivate();
                Check(c.S.pendingEvent == "" && c.S.coach.Length > 0 && dir.DebugCareerScreen == "Hub", "career: choosing a story option applies it (coach " + c.S.coach + ")");

                // played drill
                dir.DebugCareerStartDrill(CareerSession.Boxing);
                Check(dir.DebugCareerDrill && dir.Sim != null && dir.Sim.config.training, "career: a training session can be played as a 45 s drill");
                dir.DebugAttachHud();
                StepBrains(dir, 300, null);
                dir.DebugRender(1f / 30);
                Shot(cam, rt, "15g_career_pads_drill");
                float xp0 = 0; foreach (var x in c.S.xp) xp0 += x;
                dir.DebugCareerFinishDrill();
                float xp1 = 0; foreach (var x in c.S.xp) xp1 += x;
                Check(!dir.DebugCareerDrill && dir.DebugCareerScreen == "Message" && xp1 > xp0, $"career: finishing the drill grades it and awards XP (+{xp1 - xp0:0.0})");

                // quick-sim fight and report
                while (!c.FightWeek && c.S.hasFight) { c.S.pendingEvent = ""; c.EndWeek(); }
                int fights0 = c.S.me.wins + c.S.me.losses + c.S.me.draws;
                dir.DebugCareerSimFight();
                Check(c.S.me.wins + c.S.me.losses + c.S.me.draws == fights0 + 1 && dir.DebugCareerScreen == "Message", $"career: simulated fight recorded ({c.S.me.Record}) and reported");
                for (int k = 0; k < 4; k++) dir.DebugRender(1f / 30, true);
                Shot(cam, rt, "15h_career_fight_report");

                // played fight: walkout with the career billing, real fight engine, forfeit counts as a loss
                if (!c.S.hasFight && c.S.phase == CareerPhase.Pro && c.S.offers.Count > 0) c.Accept(0);
                while (c.S.hasFight && !c.FightWeek) { c.S.pendingEvent = ""; c.EndWeek(); }
                if (c.FightWeek)
                {
                    int losses0 = c.S.me.losses;
                    dir.DebugCareerStartFight();
                    Check(dir.DebugCareerFight && dir.DebugInWalkout && string.Equals(dir.Sim.f[0].def.fullName, c.S.me.FullName, StringComparison.OrdinalIgnoreCase),
                        $"career: a booked fight opens with the walkout ({dir.Sim.f[0].def.fullName} vs {dir.Sim.f[1].def.fullName})");
                    dir.DebugAttachHud();
                    // Build 007: with the owner's arena in, the career fight walks down the ramp (the old in-cage walkout
                    // helper left this capture looking at an empty corner of the arena)
                    if (dir.DebugWalkPart >= 0) for (int k = 0; k <= 30; k++) dir.DebugRampWalkout(0, .1f + k / 30f, 1f / 30);
                    else for (int k = 0; k <= 20; k++) dir.DebugWalkout(.2f + k / 30f, 1f / 30);
                    Shot(cam, rt, "15i_career_walkout");
                    dir.DebugHudAction("career-forfeit");
                    Check(c.S.me.losses == losses0 + 1 && dir.DebugCareerScreen == "Message", "career: forfeiting a fight from the pause menu counts as a loss");
                }
                else Fail("career: no fight booked after the first one (phase " + c.S.phase + ")");
                dir.DebugCareerShow("Hub", 0);
                Check(dir.DebugCareerIds.Count >= 6, "career hub menu: " + string.Join(", ", dir.DebugCareerIds));
                dir.DebugFrontEnd("main", 0, 1);
            }
            finally
            {
                CareerEngine.DeleteSave();
                CareerEngine.SavePathOverride = null;
                if (prevTouch.Length > 0) PlayerPrefs.SetString("octagon.touch", prevTouch); else PlayerPrefs.DeleteKey("octagon.touch");
                h.ShowTouchControls = false;
            }
        }
    }
}
