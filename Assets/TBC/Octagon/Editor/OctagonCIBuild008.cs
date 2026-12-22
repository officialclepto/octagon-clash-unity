using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    public static partial class OctagonCI
    {
        // ------------------------------------------------------------------ Build 008: submissions
        /// <summary>Batch entry: only the Build 008 submission rules (quick; RunAll runs them with the other rules tests).</summary>
        public static void RunSubmissionTests()
        {
            report.Clear(); failures = passes = 0;
            // the data file gets the new fields first
            try { OctagonTools.ExportDataOverwrite(); AssetDatabase.Refresh(); SubmissionTests(); } catch (Exception e) { Fail("exception: " + e); }
            Finish(Application.isBatchMode);
        }

        // ------------------------------------------------------------------ Build 008: the hold lab
        static readonly (string id, SubHold hold, bool level)[] HoldScenes =
        {
            ("armbar", SubHold.Armbar, false), ("rnc", SubHold.RearNaked, false), ("triangle", SubHold.Triangle, false),
            ("kimura", SubHold.Kimura, true), ("guillotine", SubHold.Guillotine, false),
            ("americana", SubHold.Americana, false), ("arm_triangle", SubHold.ArmTriangle, true), // Build 012: from side control
        };

        /// <summary>"-labMoves holds" (or holds_armbar, holds_rnc...): every hold with fighter 0 as the attacker, from the position before it through
        /// the way in, the squeeze, the fight against it and the tap to letting go, from the broadcast camera and three fixed ones (hl_*.png).
        /// The rear-naked choke starts with the turn away under the mount and the back take. Contacts are measured on the skinned bodies.</summary>
        /// <summary>Build 008: the modelled MMA gloves close up. Clepto and TP in the guard from
        /// in front and from the side, and a jab at full reach from the side and from where it lands. Checks every fighter in the roster wears
        /// the modelled glove with the fingers in their own skin. Build 009: the owner's glove, its wrap on the forearm in the fighter's colour,
        /// and no words on anyone's knuckles (the owner dropped Clepto's patches).</summary>
        static void GloveLab(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool diag = false)
        {
            int Who(string id) => Array.FindIndex(dir.Data.fighters, f => f.id == id);
            int n = dir.Data.fighters.Length, worded = 0, modelled = 0, skin = 0, wraps = 0;
            var odd = new List<string>();
            for (int i = 0; i < n; i += 2)
            {
                dir.DebugStartFight(0, i, (i + 1) % n);
                Settle(dir, 2.6f);
                for (int k = 0; k < 2; k++)
                {
                    var v = dir.DebugView(k);
                    var def = dir.Data.fighters[k == 0 ? i : (i + 1) % n];
                    string id = def.id;
                    if (k == 1 && i + 1 >= n) continue; // an odd roster: the last pairs with the first, already counted
                    foreach (var bone in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                    {
                        var hand = v?.Bone(bone);
                        var glove = hand == null ? null : hand.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f => f.name.StartsWith("Glove"));
                        // Build 010: the glove is a skinned hand with its own bones
                        var skinned = hand == null ? null : hand.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(f => f.name.StartsWith("Glove"));
                        var mesh = skinned != null ? skinned.sharedMesh : glove != null ? glove.sharedMesh : null;
                        var mats = skinned != null ? skinned.sharedMaterials : glove != null ? glove.GetComponent<MeshRenderer>().sharedMaterials : new Material[0];
                        var fingers = mats.FirstOrDefault(m => m != null && m.name.Contains("fingers"));
                        Color c = fingers != null && fingers.HasProperty("_BaseColor") ? fingers.GetColor("_BaseColor") : Color.clear;
                        bool isModelled = mesh != null && (mesh.name.Contains("MMA") || mesh.name.StartsWith("Fighter hand")) && mesh.subMeshCount == mats.Length;
                        bool isSkin = fingers != null && c.r > c.b * 1.2f && c.r > .3f;
                        bool words = hand != null && hand.GetComponentsInChildren<MeshFilter>().Any(f => f.name.StartsWith("Lettering"));
                        // Build 009: the wrap on the forearm, the owner's model, in the fighter's colour
                        var fore = v?.Bone(bone == HumanBodyBones.LeftHand ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                        var cuffF = fore == null ? null : fore.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f => f.name.StartsWith("Cuff"));
                        var wrap = cuffF == null ? null : cuffF.GetComponent<MeshRenderer>().sharedMaterials.FirstOrDefault(m => m != null && m.name.Contains("wrap"));
                        Color wc = wrap != null && wrap.HasProperty("_BaseColor") ? wrap.GetColor("_BaseColor") : Color.clear, want = FighterGloves.StrapColour(def.shorts);
                        bool wrapped = cuffF != null && cuffF.sharedMesh != null && (cuffF.sharedMesh.name.Contains("MMA") || cuffF.sharedMesh.name.Contains("hands")) && wrap != null
                                       && Mathf.Abs(wc.r - want.r) + Mathf.Abs(wc.g - want.g) + Mathf.Abs(wc.b - want.b) < .03f;
                        if (isModelled) modelled++; if (isSkin) skin++; if (words) worded++; if (wrapped) wraps++;
                        if (!isModelled || !isSkin || words || !wrapped)
                            odd.Add($"{id} {bone}: {(mesh != null ? mesh.name : "no glove")}, fingers {c.r:0.00} {c.g:0.00} {c.b:0.00}, {(words ? "words" : "no words")}, wrap {(cuffF != null && cuffF.sharedMesh != null ? cuffF.sharedMesh.name : "none")} {wc.r:0.00} {wc.g:0.00} {wc.b:0.00}");
                        if (k == 0 && i == 0 && bone == HumanBodyBones.RightHand) Info($"gloves: {mesh?.name}, {mesh?.vertexCount} vertices in {mesh?.subMeshCount} parts");
                    }
                }
            }
            int hands = n * 2;
            Check(odd.Count == 0, $"gloves: all {n} fighters wear the owner's MMA glove on both hands, the fingers in their own skin, the wrap in their own colour, no words on anyone's ({modelled} modelled, {skin} skin, {wraps} wraps, {worded} with words, of {hands}){(odd.Count > 0 ? ": " + string.Join("; ", odd.Take(4)) : "")}");

            int a = Who("clepto"), b = Who("tp");
            if (a < 0 || b < 0) { Fail("glove lab: roster ids missing clepto / tp"); return; }
            for (int pass = 0; pass < 2; pass++)
            {
                dir.DebugStartFight(0, pass == 0 ? a : b, pass == 0 ? b : a);
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                Settle(dir, 2.6f);
                var sim = dir.Sim;
                void Tick(FighterCommand c = default) { sim.Tick(c, default); dir.DebugProcessEvents(); sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
                for (int t = 0; t < 40; t++) Tick();
                string who = pass == 0 ? "clepto" : "tp";
                var v0 = dir.DebugView(0);
                Vector3 fwd = CombatGeometry.Flat(sim.f[1].pos - sim.f[0].pos).normalized, right = CombatGeometry.RightOf(fwd);
                Vector3 Fists() => (v0.Bone(HumanBodyBones.LeftHand).position + v0.Bone(HumanBodyBones.RightHand).position) * .5f + fwd * .06f;
                float fov = cam.fieldOfView;
                Vector3 was = cam.transform.position; Quaternion turn = cam.transform.rotation;
                // a warm-up frame first: the game draws every frame, and the first picture after a jump of the camera showed the fingers white
                void From(string tag, Vector3 at, Vector3 look, float fovDeg) { cam.fieldOfView = fovDeg; cam.transform.position = at; cam.transform.LookAt(look); cam.targetTexture = rt; cam.Render(); Shot(cam, rt, $"gl_{who}_{tag}"); }
                Vector3 f = Fists();
                From("guard_front", f + fwd * .95f + Vector3.up * .06f, f, 30f);
                if (pass == 0 && diag) GloveDiag(dir, cam, rt, v0, f + fwd * .95f + Vector3.up * .06f, f);
                From("guard_side", f + right * .95f + fwd * .25f, f, 30f);
                From("guard_below", f + fwd * .70f - Vector3.up * .45f - right * .25f, f, 34f);
                // a jab at full reach: from the side, and from where it lands
                Tick(new FighterCommand { jab = true });
                int reach = 0; float far = 0;
                var lead = v0.Bone(sim.f[0].stance == Stance.Southpaw ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
                for (int t = 1; t < 30; t++)
                {
                    Tick();
                    float ahead = Vector3.Dot(lead.position - sim.f[0].pos, fwd);
                    if (ahead > far) { far = ahead; reach = t; }
                    else if (t > reach + 1) break;
                }
                Vector3 g = lead.position;
                From("jab_side", g + right * .9f - fwd * .1f + Vector3.up * .05f, g, 30f);
                From("jab_front", g + fwd * .75f + Vector3.up * .05f, g, 30f);
                cam.fieldOfView = fov; cam.transform.SetPositionAndRotation(was, turn);
                Info($"gloves: {who}'s jab reaches {far:0.00} m ahead of his feet at frame {reach}");
            }
        }

        /// <summary>A diagnosis of the glove's lighting (only with the gloves_diag lab filter): the materials, the lights, and the front
        /// shot again with the other fighter hidden, with the fingers' reflections off, and with the fingers painted green.</summary>
        static void GloveDiag(OctagonFightDirector dir, Camera cam, RenderTexture rt, FighterView v0, Vector3 at, Vector3 look)
        {
            cam.fieldOfView = 30f; cam.transform.position = at; cam.transform.LookAt(look);
            var hand = v0.Bone(HumanBodyBones.RightHand);
            var gloves = hand.GetComponentsInChildren<MeshRenderer>(true);
            Info($"glove diag: {gloves.Length} mesh renderers under the right hand: {string.Join(", ", gloves.Select(g => g.name + (g.enabled ? "" : " (off)") + (g.HasPropertyBlock() ? " +block" : "")))}");
            var glove = gloves.FirstOrDefault(g => g.name == "Glove R");
            if (glove == null) { Info("glove diag: no Glove R"); return; }
            var mats = glove.sharedMaterials;
            foreach (var m in mats)
                Info($"glove diag: {m.name} / {m.shader.name}: base {m.GetColor("_BaseColor")} smooth {m.GetFloat("_Smoothness")} metal {m.GetFloat("_Metallic")} workflow {(m.HasProperty("_WorkflowMode") ? m.GetFloat("_WorkflowMode") : -1)} spec {(m.HasProperty("_SpecColor") ? m.GetColor("_SpecColor").ToString() : "-")} emission {(m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor").ToString() : "-")} keywords [{string.Join(",", m.shaderKeywords)}]");
            var mesh = glove.GetComponent<MeshFilter>().sharedMesh;
            Info($"glove diag: mesh {mesh.name}, {mesh.subMeshCount} parts, {mesh.vertexCount} vertices; probes {glove.lightProbeUsage}/{glove.reflectionProbeUsage}; layer {glove.gameObject.layer}; scale {glove.transform.lossyScale}");
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>())
                if (l.enabled && l.gameObject.activeInHierarchy && (l.type == LightType.Directional || Vector3.Distance(l.transform.position, look) < l.range + 1f))
                    Info($"glove diag: light {l.name} {l.type} intensity {l.intensity:0.00} range {l.range:0.0} {Vector3.Distance(l.transform.position, look):0.00} m away, colour {l.color}, shadows {l.shadows}");
            Info($"glove diag: ambient {RenderSettings.ambientMode} {RenderSettings.ambientLight} x{RenderSettings.ambientIntensity:0.00}; reflections {RenderSettings.defaultReflectionMode} x{RenderSettings.reflectionIntensity:0.00}");
            Shot(cam, rt, "gd_a_asis");
            var v1 = dir.DebugView(1); v1.SetHidden(true); Shot(cam, rt, "gd_b_nobody"); v1.SetHidden(false);
            var fingers = mats.FirstOrDefault(m => m.name.Contains("fingers"));
            if (fingers == null) return;
            Color col = fingers.GetColor("_BaseColor");
            fingers.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); fingers.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            Shot(cam, rt, "gd_c_noreflect");
            fingers.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); fingers.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            fingers.SetColor("_BaseColor", Color.green); Shot(cam, rt, "gd_d_green"); fingers.SetColor("_BaseColor", col);
            var leather = mats.FirstOrDefault(m => m.name.Contains("leather"));
            if (leather != null) { var lc = leather.GetColor("_BaseColor"); leather.SetColor("_BaseColor", new Color(.85f, .6f, .45f)); Shot(cam, rt, "gd_e_leather_skin"); leather.SetColor("_BaseColor", lc); }
        }

        /// <summary>Build 008: the recorded crowd. All six recordings load; the room murmurs under a fight and goes quiet on the menus; a big
        /// shot warms it up and it cools again; a hold brings up the chant; training is calmer; MUTE silences it.</summary>
        static void CrowdCheck(OctagonFightDirector dir)
        {
            var crowd = dir.DebugCrowd;
            if (crowd == null) { Fail("crowd: the fight director has no crowd"); return; }
            Check(crowd.Available, "crowd: all six recordings load (bed, chant, cheer, big cheer, soft cheer, roar)");
            const float dt = 1f / 60f;
            bool wasMuted = crowd.Muted, wasCalm = crowd.Calm;
            crowd.Muted = false; crowd.Calm = false; crowd.Hush();
            void Run(float seconds, bool live, bool hold = false, bool walkout = false, bool paused = false) { for (float t = 0; t < seconds; t += dt) crowd.Update(dt, live, hold, walkout, paused); }
            Run(4f, true);
            float murmur = crowd.BedVolume;
            Check(murmur > .10f * CrowdAudio.Level && murmur < .6f * CrowdAudio.Level && crowd.ChantVolume <= 0f, $"crowd: a fight has the room under it ({murmur / CrowdAudio.Level:0.00} of the crowd level), no chant");
            crowd.OnEvent(new FightEvent { type = FightEventType.Hit, damage = 14f });
            float warm = crowd.Heat;
            Run(4f, true);
            Check(warm >= .12f && crowd.BedVolume > murmur, $"crowd: a big shot warms them up (heat {warm:0.00}, the room {crowd.BedVolume / CrowdAudio.Level:0.00})");
            Run(20f, true);
            Check(crowd.Heat < warm * .2f, $"crowd: and they settle again (heat {crowd.Heat:0.00} twenty seconds on)");
            Run(4f, true, hold: true);
            float chant = crowd.ChantVolume;
            Check(chant > .3f * CrowdAudio.Level, $"crowd: a hold brings up the chant ({chant / CrowdAudio.Level:0.00})");
            Run(4f, true);
            Check(crowd.ChantVolume < chant * .5f, $"crowd: and it dies away when the hold is over ({crowd.ChantVolume / CrowdAudio.Level:0.00})");
            crowd.Calm = true; Run(5f, true);
            float calm = crowd.BedVolume;
            Check(calm < murmur * .8f, $"crowd: training is calmer ({calm / CrowdAudio.Level:0.00} against {murmur / CrowdAudio.Level:0.00})");
            crowd.Calm = false; crowd.Muted = true; Run(3f, true);
            Check(crowd.BedVolume <= 0f && crowd.ChantVolume <= 0f, "crowd: MUTE silences it");
            crowd.Muted = false; Run(3f, false);
            Check(crowd.BedVolume <= 0f, "crowd: quiet on the menus");
            crowd.Hush(); crowd.Muted = wasMuted; crowd.Calm = wasCalm;
        }

        /// <summary>Build 008: the tester overlay. Shown over a fight it gives the frame rate, the memory, both fighters and the last warning the
        /// game logged (a picture of it: tester_overlay), and it hides again.</summary>
        static void TesterCheck(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            int a = Array.FindIndex(dir.Data.fighters, f => f.id == "clepto"), b = Array.FindIndex(dir.Data.fighters, f => f.id == "tp");
            if (a < 0 || b < 0) { Fail("tester overlay: roster ids missing clepto / tp"); return; }
            dir.DebugAttachHud(); hudRef = dir.DebugHud;
            var hud = dir.DebugHud;
            dir.DebugStartFight(0, a, b);
            foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
            Settle(dir, 1.4f);
            bool was = hud.TesterOn;
            hud.ShowTester(true);
            Debug.LogWarning("[Octagon CI] a warning for the tester overlay to show");
            var sim = dir.Sim;
            for (int t = 0; t < 30; t++)
            {
                sim.Tick(default, default); dir.DebugProcessEvents(); sim.events.Clear(); dir.DebugRender(FightSim.Dt);
                hud.UpdateTester(1f / 60f, dir.DebugBuildLabel, () => dir.DebugTesterStatus);
            }
            string text = hud.DebugTesterText;
            Check(text.Contains("FPS") && text.Contains("memory") && text.Contains("A clepto") && text.Contains("B tp") && text.Contains("a warning for the tester overlay"),
                  $"tester overlay: the frame rate, the memory, both fighters and the last warning ({text.Replace('\n', '|')})");
            Shot(cam, rt, "tester_overlay");
            hud.ShowTester(false);
            Check(!hud.TesterOn, "tester overlay: and it hides again");
            hud.ShowTester(was);
            hudRef = null;
        }

        /// <summary>Build 008 (what the robot found): the grip battle on the touch screen of an iPhone, a 16:9 phone and a 4:3 tablet. The panel stands
        /// over the action buttons and over none of them, and no words lie over other words: while Clepto's armbar starts ("ARMBAR!", the
        /// announcer) and while it is fought, and while TP's choke starts and when Clepto has fought out of it ("ESCAPED THE REAR-NAKED CHOKE").
        /// After the tap the line "TAP ANY BUTTON AS THE NEEDLE CROSSES THE GOLD" is gone (it stood under the result).</summary>
        static void GripHud(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            int a = Array.FindIndex(dir.Data.fighters, f => f.id == "clepto"), b = Array.FindIndex(dir.Data.fighters, f => f.id == "tp");
            if (a < 0 || b < 0) { Fail("grip hud: roster ids missing clepto / tp"); return; }
            dir.DebugAttachHud(); hudRef = dir.DebugHud;
            var h = dir.DebugHud;
            var device = h.Device; bool shown = h.ShowTouchControls;
            var tablet = new RenderTexture(1066, 800, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            var oldPhone = new RenderTexture(1422, 800, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            try
            {
                foreach (var target in new[] { rt, oldPhone, tablet })
                {
                    string shape = target == tablet ? "4:3 tablet" : target == oldPhone ? "16:9 phone" : "phone", end = target == tablet ? "tablet" : target == oldPhone ? "16_9" : "phone";
                    cam.targetTexture = target; h.AttachToCamera(cam); cam.Render();
                    h.ShowTouchControls = true; h.Device = PromptDevice.Touch; // before the fight starts: its screen shows the buttons then
                    dir.DebugStartFight(0, a, b);
                    foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                    Settle(dir, .9f);
                    var sim = dir.Sim;
                    var words = new List<string>(); var places = new List<string>(); string band = "";
                    // one frame of the fight as the game draws it: two ticks, the events, the picture; the words and the panel read on every third
                    int n = 0;
                    void Frames(int count, Func<FighterCommand> red = null, Func<FighterCommand> blue = null, string moment = "")
                    {
                        for (int k = 0; k < count; k++)
                        {
                            for (int t = 0; t < 2; t++) { sim.Tick(red != null ? red() : default, blue != null ? blue() : default); dir.DebugProcessEvents(); sim.events.Clear(); }
                            dir.DebugRender(2 * FightSim.Dt);
                            if (moment.Length == 0 || ++n % 3 != 0) continue;
                            string w = h.DebugTextProblems(), p = h.DebugHoldProblems();
                            if (w.Length > 0 && words.Count < 4) words.Add(moment + ": " + w);
                            if (p.Length > 0 && places.Count < 4) places.Add(moment + ": " + p);
                            if (sim.hold != null) band = h.DebugBand;
                        }
                    }
                    Frames(30); // the bell and the round card are gone
                    // Clepto takes him down, mounts and goes for the armbar
                    sim.DebugStartTakedown(0); Frames(20);
                    sim.DebugPosition(GroundPosition.Mount); Frames(25);
                    sim.DebugHoldHere(0, SubHold.Armbar);
                    Check(sim.hold != null && sim.hold.hold == SubHold.Armbar && h.TouchControlsVisible, $"grip hud ({shape}): Clepto's armbar is on, the touch buttons are up ({sim.hold?.hold}, {h.TouchControlsVisible})");
                    // he cranks from the start: the hold runs out after five seconds
                    Frames(6, () => GoodTaps(sim, 0), moment: "the armbar starts");
                    Shot(cam, target, "grip_" + end + "_armbar");
                    Frames(54, () => GoodTaps(sim, 0), moment: "the armbar, the announcer");
                    string armBand = band;
                    Frames(150, () => GoodTaps(sim, 0), moment: "cranking the armbar");
                    bool tapped = sim.result != null && sim.result.method == FightMethod.Submission;
                    Frames(4);
                    string line = h.DebugHelpLine, panel = h.DebugHoldPanel;
                    Check(tapped && line.Length == 0 && panel == "hidden",
                          $"grip hud ({shape}): after the tap the panel and the line under it are gone ({sim.result?.detail}; line '{line}', panel {panel})");
                    // TP takes him down, Clepto turns away, TP takes the back and chokes; Clepto fights out of it
                    dir.DebugStartFight(0, a, b); Settle(dir, .9f); sim = dir.Sim; Frames(30);
                    sim.DebugStartTakedown(1); Frames(20);
                    sim.DebugPosition(GroundPosition.Mount); Frames(25);
                    sim.DebugTurnAway(); Frames(12);
                    sim.DebugPosition(GroundPosition.Back); Frames(40);
                    sim.DebugHoldHere(1, SubHold.RearNaked);
                    Check(sim.hold != null && sim.hold.hold == SubHold.RearNaked && sim.hold.attacker == 1 && h.TouchControlsVisible, $"grip hud ({shape}): TP's choke is on, the touch buttons are up ({sim.hold?.hold}, {h.TouchControlsVisible})");
                    Frames(6, moment: "the choke starts");
                    Check(h.DebugStatus(0) == "BACK TAKEN" && h.DebugStatus(1) == "BACK CONTROL", $"grip hud ({shape}): the plates say BACK TAKEN and BACK CONTROL ({h.DebugStatus(0)} / {h.DebugStatus(1)})");
                    Shot(cam, target, "grip_" + end + "_choke");
                    int escaped = -1;
                    for (int k = 0; k < 200 && escaped < 0; k++) { Frames(1, () => GoodTaps(sim, 0), null, "fighting the choke"); if (sim.hold == null) escaped = k; }
                    Check(escaped >= 0 && sim.result == null, $"grip hud ({shape}): Clepto fights out of the choke by the gold ({(escaped >= 0 ? "out" : "still in it")})");
                    Frames(8, moment: "out of the choke");
                    Check(h.DebugHoldPanel == "hidden", $"grip hud ({shape}): when the hold is over the panel is gone at once ({h.DebugHoldPanel})");
                    Shot(cam, target, "grip_" + end + "_escaped");
                    Frames(50, moment: "out of the choke, the announcer");
                    Check(words.Count == 0, $"grip hud ({shape}): no words over words in a hold ({armBand})" + (words.Count > 0 ? ": " + string.Join(" | ", words) : ""));
                    Check(places.Count == 0, $"grip hud ({shape}): the panel stands inside the screen and over no button" + (places.Count > 0 ? ": " + string.Join(" | ", places) : ""));
                }
            }
            catch (Exception e) { Fail("grip hud: " + e); }
            finally
            {
                h.ShowTouchControls = shown; h.Device = device;
                cam.targetTexture = rt; h.AttachToCamera(cam); cam.Render();
                tablet.Release(); UnityEngine.Object.DestroyImmediate(tablet);
                oldPhone.Release(); UnityEngine.Object.DestroyImmediate(oldPhone);
            }
        }

        static void HoldLab(OctagonFightDirector dir, Camera cam, RenderTexture rt, string attId, string defId, string key = "")
        {
            int ia = Array.FindIndex(dir.Data.fighters, f => f.id == attId), id = Array.FindIndex(dir.Data.fighters, f => f.id == defId);
            if (ia < 0 || id < 0) { Fail($"hold lab: roster ids missing {attId} / {defId}"); return; }
            var filter = LabFilter();
            bool any = filter != null && filter.Any(f => f.StartsWith("holds_") && f != "holds_swap" && f != "holds_all");
            if (key == "") System.IO.File.Delete(System.IO.Path.Combine(OutDir, "hl_bones.txt"));
            foreach (var (sceneId, hold, level) in HoldScenes)
            {
                if (any && !filter.Contains("holds_" + sceneId)) continue;
                string name = $"hl_{key}{sceneId}";
                dir.DebugStartFight(0, ia, id);
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                Settle(dir, 1.0f);
                var sim = dir.Sim;
                int shot = 0;
                void Tick(FighterCommand a = default) { sim.Tick(a, default); dir.DebugProcessEvents(); sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
                void Ticks(int n) { for (int k = 0; k < n; k++) Tick(); }
                if (hold != SubHold.Guillotine)
                {
                    bool across = hold == SubHold.Americana || hold == SubHold.ArmTriangle; // Build 012
                    bool attTop = hold == SubHold.Armbar || hold == SubHold.RearNaked || across;
                    sim.DebugStartTakedown(attTop ? 0 : 1);
                    Ticks(110);
                    if (sim.ground == null) { Fail($"{name}: the takedown did not reach the mat ({sim.f[0].mode}/{sim.f[1].mode})"); continue; }
                    for (int i = 0; i < 2; i++) { sim.f[i].hp = 100; sim.f[i].stamina = 100; sim.f[i].daze = 0; sim.f[i].subCooldown = 0; }
                    if (attTop) sim.DebugPosition(across ? GroundPosition.SideControl : GroundPosition.Mount);
                    Ticks(30);
                    if (hold == SubHold.RearNaked)
                    {
                        // he turns away under the mount, and fighter 0 takes the back
                        sim.DebugTurnAway();
                        for (int k = 1; k <= 27; k++) { Tick(); if (k == 9 || k == 18 || k == 27) HoldShots(dir, cam, rt, name + "_turn", shot++); }
                        Tick(new FighterCommand { grapple = true });
                        if (sim.ground == null || sim.ground.position != GroundPosition.Back) { Fail($"{name}: GRAB did not take the back ({sim.ground?.position})"); continue; }
                        for (int k = 1; k <= 30; k++) { Tick(); if (k == 8 || k == 16 || k == 30) HoldShots(dir, cam, rt, name + "_back", shot++); }
                        MeasureBack(dir, name);
                    }
                    sim.ground.lastStrike = sim.ground.timer;
                    HoldShots(dir, cam, rt, name + "_before", shot++);
                    for (int i = 0; i < 2; i++) sim.f[i].subCooldown = 0;
                    Tick(new FighterCommand { kick = true, level = level });
                }
                else sim.DebugStartHold(0, SubHold.Guillotine);
                if (sim.hold == null || sim.hold.hold != hold) { Fail($"{name}: SUB did not start the {hold} ({sim.hold?.hold}; {sim.f[0].mode}/{sim.f[1].mode})"); continue; }
                sim.DebugHoldLimit(60f);
                var gA = sim.hold.gauge[0]; var gD = sim.hold.gauge[1];
                void Bars(float att, float def, int n) { for (int k = 0; k < n; k++) { gA.fill = att; gD.fill = def; Tick(); } }
                Bars(0, 0, 6); HoldShots(dir, cam, rt, name + "_in", shot++);
                Bars(0, 0, 9); HoldShots(dir, cam, rt, name + "_in", shot++);
                Bars(15, 10, 24); HoldShots(dir, cam, rt, name + "_set", shot++); MeasureHold(dir, name + " set");
                Bars(80, 10, 14); HoldShots(dir, cam, rt, name + "_squeeze", shot++); MeasureHold(dir, name + " squeezed");
                Bars(25, 80, 14); HoldShots(dir, cam, rt, name + "_fight", shot++); MeasureHold(dir, name + " fought");
                // the tap: the bar is full on the next tick
                gA.fill = 99.99f; gD.fill = 0f;
                int guard = 0;
                while (sim.f[1].holdTap < .10f && guard++ < 30) Tick();
                if (sim.f[1].holdTap < 0f) { Fail($"{name}: no tap ({sim.f[0].mode}/{sim.f[1].mode})"); continue; }
                HoldShots(dir, cam, rt, name + "_tap", shot++);
                while (sim.f[1].holdTap < .34f && guard++ < 60) Tick();
                HoldShots(dir, cam, rt, name + "_tap", shot++);
                Check(sim.result != null && sim.result.method == FightMethod.Submission, $"{name}: the tap ends the fight ({sim.result?.method} {sim.result?.detail})");
                guard = 0;
                while ((sim.f[0].mode == FighterMode.Submission || sim.f[1].mode == FighterMode.Submission) && guard++ < 120) Tick();
                Ticks(24);
                HoldShots(dir, cam, rt, name + "_after", shot++);
                Info($"{name}: after letting go {sim.f[0].mode}/{sim.f[1].mode}");
            }
        }

        /// <summary>The broadcast picture and three fixed cameras round the hold.</summary>
        static void HoldShots(OctagonFightDirector dir, Camera cam, RenderTexture rt, string name, int n)
        {
            var sim = dir.Sim;
            var a = sim.f[0]; var b = sim.f[1];
            bool standing = sim.ground == null;
            Vector3 axis = standing ? CombatGeometry.Flat(b.pos - a.pos).normalized : sim.ground.axis, side = CombatGeometry.RightOf(axis);
            Vector3 focus = (a.pos + b.pos) * .5f + Vector3.up * (standing ? 1.0f : .45f);
            Shot(cam, rt, $"{name}_tv{n:00}");
            DumpBones(dir, $"{name}_{n:00}", axis, side);
            float fov = cam.fieldOfView;
            Vector3 was = cam.transform.position; Quaternion turn = cam.transform.rotation;
            cam.fieldOfView = 34f;
            cam.transform.position = focus + side * 2.7f + Vector3.up * .45f; cam.transform.LookAt(focus);
            Shot(cam, rt, $"{name}_R{n:00}");
            cam.transform.position = focus - side * 2.7f + Vector3.up * .45f; cam.transform.LookAt(focus);
            Shot(cam, rt, $"{name}_L{n:00}");
            cam.transform.position = focus + axis * 2.4f + Vector3.up * .9f; cam.transform.LookAt(focus);
            Shot(cam, rt, $"{name}_F{n:00}");
            cam.fieldOfView = fov; cam.transform.SetPositionAndRotation(was, turn);
        }

        static readonly HumanBodyBones[] StickBones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes,
        };

        /// <summary>Every bone of both bodies in the frame of the hold (x to the side, y up, z along the axis, from the middle of the defender), one
        /// line a picture, for Tools-side stick drawings: hl_bones.txt.</summary>
        static void DumpBones(OctagonFightDirector dir, string tag, Vector3 axis, Vector3 side)
        {
            var sb = new StringBuilder(tag);
            Vector3 o = dir.Sim.f[1].pos;
            for (int i = 0; i < 2; i++)
                foreach (var b in StickBones)
                {
                    var p = BoneAt(dir, i, b);
                    if (float.IsNaN(p.x)) continue;
                    Vector3 r = p - o;
                    sb.Append($" {i}:{b}:{Vector3.Dot(r, side):0.000},{r.y:0.000},{Vector3.Dot(r, axis):0.000}");
                }
            // the solved pose the rig was given (P:), to tell a wrong target from a rig that does not follow it
            for (int i = 0; i < 2; i++)
            {
                var q = dir.DebugView(i)?.poser?.pose;
                if (q == null) continue;
                void J(string n, Vector3 p) { Vector3 r = p - o; sb.Append($" P{i}:{n}:{Vector3.Dot(r, side):0.000},{r.y:0.000},{Vector3.Dot(r, axis):0.000}"); }
                J("pelvis", q.pelvis); J("chest", q.chest); J("neck", q.neck); J("head", q.head);
                J("shoulderL", q.shoulderL); J("elbowL", q.elbowL); J("handL", q.handL); J("shoulderR", q.shoulderR); J("elbowR", q.elbowR); J("handR", q.handR);
                J("hipL", q.hipL); J("kneeL", q.kneeL); J("ankleL", q.ankleL); J("hipR", q.hipR); J("kneeR", q.kneeR); J("ankleR", q.ankleR);
            }
            System.IO.File.AppendAllText(System.IO.Path.Combine(OutDir, "hl_bones.txt"), sb.Append('\n').ToString());
        }

        static Vector3 BoneAt(OctagonFightDirector dir, int i, HumanBodyBones b)
        {
            var t = dir.DebugView(i)?.Bone(b);
            if (t == null && b == HumanBodyBones.Chest) t = dir.DebugView(i)?.Bone(HumanBodyBones.Spine); // two of the rigs have no chest bone
            return t != null ? t.position : new Vector3(float.NaN, float.NaN, float.NaN);
        }

        /// <summary>How low any bone of either body is (a limb through the mat shows as below zero).</summary>
        static float Lowest(OctagonFightDirector dir)
        {
            float low = 9f;
            for (int i = 0; i < 2; i++)
                foreach (HumanBodyBones b in new[] { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
                                                     HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm })
                {
                    var p = BoneAt(dir, i, b);
                    if (!float.IsNaN(p.y)) low = Mathf.Min(low, p.y);
                }
            return low;
        }

        /// <summary>On the back: the rider's hands under the other one's chest, both bodies above the mat.</summary>
        static void MeasureBack(OctagonFightDirector dir, string name)
        {
            var sim = dir.Sim;
            if (dir.DebugView(0)?.rig == null) return;
            Vector3 chest = BoneAt(dir, 1, HumanBodyBones.Chest), hl = BoneAt(dir, 0, HumanBodyBones.LeftHand), hr = BoneAt(dir, 0, HumanBodyBones.RightHand);
            Vector3 hips0 = BoneAt(dir, 0, HumanBodyBones.Hips), hips1 = BoneAt(dir, 1, HumanBodyBones.Hips);
            Info($"{name} back: rider's hands {Vector3.Distance(hl, chest):0.00}/{Vector3.Distance(hr, chest):0.00} m from his chest, hips {hips0.y:0.00} over {hips1.y:0.00}, lowest bone {Lowest(dir):0.00}");
            Check(hips0.y > hips1.y, $"{name}: on the back the rider is on top ({hips0.y:0.00} over {hips1.y:0.00})");
        }

        /// <summary>Where the parts of a hold that must touch are: the choking forearm at the neck, the trapped wrist at the attacker's chest,
        /// the ankle behind the neck, the hands on the wrist.</summary>
        static float MeasureHold(OctagonFightDirector dir, string name)
        {
            var sim = dir.Sim;
            if (dir.DebugView(0)?.rig == null || sim.hold == null) { Info($"{name}: no rigs or no hold, not measured"); return float.NaN; }
            var h = sim.hold.hold; int hs = sim.f[0].holdSide < 0 ? -1 : 1;
            HumanBodyBones R(HumanBodyBones r, HumanBodyBones l, bool right) => right ? r : l;
            Vector3 neck = BoneAt(dir, 1, HumanBodyBones.Neck);
            if (float.IsNaN(neck.x)) neck = BoneAt(dir, 1, HumanBodyBones.Head);
            string what; float gap;
            switch (h)
            {
                case SubHold.RearNaked:
                case SubHold.Guillotine:
                {
                    // the nearest the forearm (elbow to wrist) comes to the middle of his neck: about the neck's half width means across the throat, less is through it
                    Vector3 el = BoneAt(dir, 0, R(HumanBodyBones.RightLowerArm, HumanBodyBones.LeftLowerArm, hs > 0)), wr = BoneAt(dir, 0, R(HumanBodyBones.RightHand, HumanBodyBones.LeftHand, hs > 0));
                    Vector3 mid = (neck + BoneAt(dir, 1, HumanBodyBones.Head)) * .5f;
                    gap = CombatGeometry.SegmentSegmentDistance(mid, mid, el, wr); what = "the choking forearm from the middle of his neck"; break;
                }
                case SubHold.Armbar:
                {
                    Vector3 wrist = BoneAt(dir, 1, R(HumanBodyBones.RightHand, HumanBodyBones.LeftHand, hs > 0));
                    gap = Vector3.Distance(wrist, BoneAt(dir, 0, HumanBodyBones.Chest)); what = "his wrist from the attacker's chest";
                    Vector3 sh = BoneAt(dir, 1, R(HumanBodyBones.RightUpperArm, HumanBodyBones.LeftUpperArm, hs > 0)), el = BoneAt(dir, 1, R(HumanBodyBones.RightLowerArm, HumanBodyBones.LeftLowerArm, hs > 0));
                    Info($"{name}: his arm is bent {180f - Vector3.Angle(el - sh, wrist - el):0}° at the elbow");
                    break;
                }
                case SubHold.Triangle:
                {
                    Vector3 ankle = BoneAt(dir, 0, R(HumanBodyBones.RightFoot, HumanBodyBones.LeftFoot, hs > 0));
                    gap = Vector3.Distance(ankle, neck); what = "the ankle from the back of his neck"; break;
                }
                default:
                {
                    Vector3 hand = BoneAt(dir, 1, R(HumanBodyBones.RightHand, HumanBodyBones.LeftHand, hs > 0));
                    gap = Mathf.Min(Vector3.Distance(BoneAt(dir, 0, HumanBodyBones.LeftHand), hand), Vector3.Distance(BoneAt(dir, 0, HumanBodyBones.RightHand), hand));
                    what = "the nearer hand from his wrist"; break;
                }
            }
            Info($"{name}: {what} {gap:0.00} m · depth {sim.f[0].holdDepth:0.00} peel {sim.f[0].holdPeel:0.00} · lowest bone {Lowest(dir):0.00} m");
            return gap;
        }

        /// <summary>Where the parts that hold must meet may lie, measured on the bones (see <see cref="MeasureHold"/>): the choking forearm
        /// across the throat and not through it, the trapped wrist at the attacker's chest, the ankle behind the neck, the hands on the wrist.</summary>
        static (float min, float max) HoldGapRange(SubHold h) => h switch
        {
            // the chokes: the rig lays the forearm 7.5 to 11 cm from the middle of the drawn neck (AnimatedFighterRig.ChokeContact)
            SubHold.RearNaked => (.06f, .13f), SubHold.Guillotine => (.06f, .13f), SubHold.Armbar => (0f, .34f), SubHold.Triangle => (0f, .40f), _ => (0f, .20f)
        };

        /// <summary>Build 008, "-labMoves holds_all" (and the full lab run): every hold on every body. Each fighter of the roster puts each hold
        /// on the next one (the last one on the first), and in the squeeze the skin of both is measured against the mat (nothing through it,
        /// both of them on it or standing on it) and the parts that must meet are measured on the bones. A picture of each from the side
        /// goes on one sheet per hold (hs_armbar.png ...), in roster order.</summary>
        static void HoldsEverySkin(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            AnimatedFighterRig.NoteChokes = true;
            var roster = dir.Data.fighters; int n = roster.Length;
            Info("holds on every skin: each sheet runs " + string.Join(", ", Enumerable.Range(0, n).Select(i => roster[i].id + " on " + roster[(i + 1) % n].id)));
            foreach (var (sceneId, hold, level) in HoldScenes)
            {
                var shots = new List<Color32[]>(); var bad = new List<string>(); var lines = new List<string>();
                int measured = 0; float through = 9f, floats = -9f, gMin = 9f, gMax = -9f; var range = HoldGapRange(hold);
                for (int ia = 0; ia < n; ia++)
                {
                    int id = (ia + 1) % n; string pair = roster[ia].id + " on " + roster[id].id;
                    dir.DebugStartFight(0, ia, id);
                    foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                    Settle(dir, 1.0f);
                    var sim = dir.Sim;
                    void Tick(FighterCommand a = default) { sim.Tick(a, default); dir.DebugProcessEvents(); sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
                    void Ticks(int k) { for (int t = 0; t < k; t++) Tick(); }
                    if (hold != SubHold.Guillotine)
                    {
                        bool across = hold == SubHold.Americana || hold == SubHold.ArmTriangle; // Build 012
                        bool attTop = hold == SubHold.Armbar || hold == SubHold.RearNaked || across;
                        sim.DebugStartTakedown(attTop ? 0 : 1);
                        Ticks(110);
                        if (sim.ground == null) { bad.Add($"{pair}: the takedown did not reach the mat"); continue; }
                        for (int i = 0; i < 2; i++) { sim.f[i].hp = 100; sim.f[i].stamina = 100; sim.f[i].daze = 0; sim.f[i].subCooldown = 0; }
                        if (attTop) sim.DebugPosition(across ? GroundPosition.SideControl : GroundPosition.Mount);
                        Ticks(30);
                        if (hold == SubHold.RearNaked)
                        {
                            sim.DebugTurnAway(); Ticks(27);
                            Tick(new FighterCommand { grapple = true });
                            if (sim.ground == null || sim.ground.position != GroundPosition.Back) { bad.Add($"{pair}: GRAB did not take the back"); continue; }
                            Ticks(30);
                        }
                        sim.ground.lastStrike = sim.ground.timer;
                        for (int i = 0; i < 2; i++) sim.f[i].subCooldown = 0;
                        Tick(new FighterCommand { kick = true, level = level });
                    }
                    else sim.DebugStartHold(0, SubHold.Guillotine);
                    if (sim.hold == null || sim.hold.hold != hold) { bad.Add($"{pair}: SUB did not start it ({sim.hold?.hold})"); continue; }
                    sim.DebugHoldLimit(60f);
                    var gA = sim.hold.gauge[0]; var gD = sim.hold.gauge[1];
                    void Bars(float att, float def, int k) { for (int t = 0; t < k; t++) { gA.fill = att; gD.fill = def; Tick(); } }
                    Bars(0, 0, 15); Bars(15, 10, 24); Bars(80, 10, 14);
                    float gap = MeasureHold(dir, $"hs_{sceneId} {pair} squeezed");
                    if (hold == SubHold.Guillotine || hold == SubHold.RearNaked) Info($"hs_{sceneId} {pair} choke pass: {dir.DebugView(0)?.rig?.ChokeNote}");
                    var s0 = SkinHeights(dir.DebugView(0)); var s1 = SkinHeights(dir.DebugView(1));
                    var low0 = s0.OrderBy(e => e.Value).First(); var low1 = s1.OrderBy(e => e.Value).First();
                    measured++;
                    string Knees(int f) { var kl = BoneAt(dir, f, HumanBodyBones.LeftLowerLeg); var kr = BoneAt(dir, f, HumanBodyBones.RightLowerLeg); var hp = BoneAt(dir, f, HumanBodyBones.Hips); return $"knees {kl.y * 100:0}/{kr.y * 100:0} hips {hp.y * 100:0} cm"; }
                    lines.Add($"{pair}: gap {gap:0.00}, lowest skin {roster[ia].id} {low0.Value * 100:0.0} cm ({low0.Key}), {roster[id].id} {low1.Value * 100:0.0} cm ({low1.Key}); {roster[ia].id} {Knees(0)}, {roster[id].id} {Knees(1)}");
                    through = Mathf.Min(through, Mathf.Min(low0.Value, low1.Value)); floats = Mathf.Max(floats, Mathf.Max(low0.Value, low1.Value));
                    if (!float.IsNaN(gap)) { gMin = Mathf.Min(gMin, gap); gMax = Mathf.Max(gMax, gap); }
                    // Build 007's limits on the mat (MatBuild007): a kneecap may press 5 cm into the canvas, a back, a seat or a heel 3.5 cm
                    foreach (var (who, skin) in new[] { (roster[ia].id, s0), (roster[id].id, s1) })
                        foreach (var e in skin)
                            if (e.Value < (e.Key == "shins" ? -.05f : -.035f)) bad.Add($"{pair}: {who}'s {e.Key} {e.Value * -100:0.0} cm into the mat");
                    if (Mathf.Max(low0.Value, low1.Value) > .05f) bad.Add($"{pair}: {(low0.Value > low1.Value ? roster[ia].id : roster[id].id)} {Mathf.Max(low0.Value, low1.Value) * 100:0.0} cm over the mat");
                    if (float.IsNaN(gap) || gap < range.min || gap > range.max) bad.Add($"{pair}: {gap:0.00} m where the hold meets (allowed {range.min:0.00} to {range.max:0.00})");
                    // the picture: from the side, as the hold lab's R camera (the second render, after the lights have followed the camera)
                    var a = sim.f[0]; var b = sim.f[1]; bool standing = sim.ground == null;
                    Vector3 axis = standing ? CombatGeometry.Flat(b.pos - a.pos).normalized : sim.ground.axis, side = CombatGeometry.RightOf(axis);
                    Vector3 focus = (a.pos + b.pos) * .5f + Vector3.up * (standing ? 1.0f : .45f);
                    float fov = cam.fieldOfView; Vector3 was = cam.transform.position; Quaternion turn = cam.transform.rotation;
                    cam.fieldOfView = 34f; cam.transform.position = focus + side * 2.7f + Vector3.up * .45f; cam.transform.LookAt(focus);
                    ReadScene(cam, rt); shots.Add(ReadScene(cam, rt));
                    cam.fieldOfView = fov; cam.transform.SetPositionAndRotation(was, turn);
                }
                foreach (var l in lines) Info($"hs_{sceneId} {l}");
                if (shots.Count > 0) WriteTiles("hs_" + sceneId, shots, rt.width, rt.height, 4);
                Check(bad.Count == 0 && measured == n,
                    $"{sceneId} on every skin ({measured} of {n}): nothing deeper in the mat than on it in Build 007 (lowest skin {through * 100:0.0} cm), both on it (highest of the two lowest {floats * 100:0.0} cm, at most 5), where it meets {gMin:0.00} to {gMax:0.00} m"
                    + (bad.Count > 0 ? ":\n      " + string.Join("\n      ", bad) : ""));
            }
        }

        /// <summary>A rig with the pair on the mat (fighter `top` on top) in this position, both settled in Ground mode.</summary>
        static Rig OnTheMat(int top, GroundPosition p, string a = "clepto", string b = "tp", bool training = false, int seed = 7)
        {
            var r = new Rig(a, b, dist: .9f, training: training, seed: seed);
            r.sim.DebugStartTakedown(top);
            for (int t = 0; t < 240 && !(r.sim.f[0].mode == FighterMode.Ground && r.sim.f[1].mode == FighterMode.Ground); t++) r.Step(default, default);
            r.sim.DebugPosition(p);
            r.Run(30);
            return r;
        }

        /// <summary>Taps whenever the needle of this fighter's gauge is over the gold (one tap, then the gold moves on).</summary>
        static FighterCommand GoodTaps(FightSim sim, int i)
        {
            var hs = sim.hold;
            if (hs == null || hs.tapAt >= 0f) return default;
            var gg = hs.gauge[i];
            return gg.lockout <= 0f && gg.InGold ? new FighterCommand { jab = true } : default;
        }

        static FighterCommand Sub(bool level = false) => new FighterCommand { kick = true, level = level };

        /// <summary>Build 008: how often a hold ends in a tap when two CPU fighters (Normal) play the grip battle, fresh and tired and hurt,
        /// for the holds that the CPU fights of the test suite go for. Real fights finish well under half of their submission attempts.</summary>
        static void HoldOdds()
        {
            var pairs = new (string a, string d, SubHold hold)[]
            {
                ("clepto", "sparring_mt", SubHold.Guillotine), ("sparring_wr", "clepto", SubHold.RearNaked), ("sparring_wr", "tp", SubHold.Armbar),
                ("sparring_mt", "sparring_wr", SubHold.Triangle), ("clepto", "ben", SubHold.Kimura), ("clepto", "ben", SubHold.RearNaked),
            };
            const int N = 60;
            int all = 0, allTaps = 0; float even = 0f;
            var sb = new StringBuilder();
            foreach (var (label, st, hp) in new[] { ("fresh", 100f, 100f), ("tired and hurt", 55f, 55f) })
                foreach (var (a, d, hold) in pairs)
                {
                    int taps = 0, byBar = 0, byTime = 0; float good0 = 0, tap0 = 0, good1 = 0, tap1 = 0, secs = 0;
                    for (int k = 0; k < N; k++)
                    {
                        var r = new Rig(a, d, dist: .9f, seed: 900 + k);
                        for (int i = 0; i < 2; i++) { r.sim.f[i].stamina = st; r.sim.f[i].hp = hp; r.sim.f[i].subCooldown = 0f; }
                        r.sim.DebugStartHold(0, hold);
                        var hs = r.sim.hold;
                        if (hs == null) continue;
                        var g0 = hs.gauge[0]; var g1 = hs.gauge[1];
                        var brains = new[] { new CpuBrain(0, Difficulty.Normal, 31 + k), new CpuBrain(1, Difficulty.Normal, 77 + k) };
                        int t = 0;
                        for (; t < 60 * 8 && r.sim.hold == hs && hs.tapAt < 0f && r.sim.result == null; t++)
                        {
                            var ca = brains[0].Finalize(brains[0].Think(r.sim)); var cb = brains[1].Finalize(brains[1].Think(r.sim));
                            r.Step(ca, cb); brains[0].PostTick(r.sim); brains[1].PostTick(r.sim);
                        }
                        bool tapped = hs.tapAt >= 0f || r.sim.result != null && r.sim.result.method == FightMethod.Submission;
                        if (tapped) taps++; else if (g1.fill >= 100f) byBar++; else byTime++;
                        good0 += g0.good; tap0 += g0.taps; good1 += g1.good; tap1 += g1.taps; secs += t * FightSim.Dt;
                    }
                    all += N; allTaps += taps;
                    if (label == "fresh" && a == "clepto" && d == "ben" && hold == SubHold.RearNaked) even = taps / (float)N;
                    sb.Append($"\n        {label,-15} {a} {FightSim.HoldName(hold).ToLowerInvariant()} on {d}: {taps * 100 / N} % tapped, {byBar * 100 / N} % escaped, {byTime * 100 / N} % ran out " +
                              $"({secs / N:0.0} s; attacker {tap0 / N:0.0} taps, {(tap0 > 0 ? good0 * 100 / tap0 : 0):0} % on the gold; defender {tap1 / N:0.0} taps, {(tap1 > 0 ? good1 * 100 / tap1 : 0):0} %)");
                }
            Info("holds between two CPU fighters (Normal):" + sb);
            // the holds of the twelve CPU fights of the soak (same seeds), tap by tap: who tapped, + on the gold, - off it, L while slipped
            var diary = new StringBuilder();
            string[] soakIds = { "clepto", "tp", "sparring_mt", "sparring_wr" };
            foreach (var (fa, fb, seed) in from i in Enumerable.Range(0, 4) from j in Enumerable.Range(0, 4) where i != j select (soakIds[i], soakIds[j], 100 + i * 10 + j))
            {
                var r = new Rig(fa, fb, dist: 2.9f, seed: seed);
                var brains = new[] { new CpuBrain(0, Difficulty.Normal, seed + 1), new CpuBrain(1, Difficulty.Normal, seed + 2) };
                SubmissionState seen = null; int startTick = 0;
                for (int t = 0; t < 60 * 60 * 6 && r.sim.phase != FightPhase.Over; t++)
                {
                    var ca = brains[0].Finalize(brains[0].Think(r.sim)); var cb = brains[1].Finalize(brains[1].Think(r.sim));
                    if (seen != null && seen.tapAt < 0f)
                        foreach (var (who, c) in new[] { (0, ca), (1, cb) })
                            if (c.AnyStrike || c.grapple || c.slip || c.block)
                                diary.Append($" {who}{(seen.gauge[who].InGold ? "+" : "-")}{(seen.gauge[who].lockout > 0f ? "L" : "")}");
                    r.Step(ca, cb); brains[0].PostTick(r.sim); brains[1].PostTick(r.sim);
                    if (r.sim.hold != null && r.sim.hold != seen)
                    {
                        seen = r.sim.hold; startTick = t; var A = r.sim.f[seen.attacker]; var D = r.sim.f[1 - seen.attacker];
                        diary.Append($"\n        {fa} vs {fb} R{r.sim.round} {FightSim.HoldName(seen.hold)} by {A.def.id}: gold {seen.gauge[A.index].width:0.00} vs {seen.gauge[D.index].width:0.00}, " +
                                     $"st {A.stamina:0}/{D.stamina:0} hp {A.hp:0}/{D.hp:0} daze {A.daze:0}/{D.daze:0}, taps:");
                    }
                    if (seen != null && (seen.tapAt >= 0f || r.sim.hold != seen))
                    {
                        var A = seen.gauge[seen.attacker]; var D = seen.gauge[1 - seen.attacker];
                        diary.Append($"\n          -> {(seen.tapAt >= 0f ? "TAP" : "out")} after {(t - startTick) * FightSim.Dt:0.0} s, bars {A.fill:0}/{D.fill:0}, on the gold {A.good}/{A.taps} vs {D.good}/{D.taps}");
                        seen = null;
                    }
                }
            }
            Info("the holds of the twelve CPU fights:" + (diary.Length > 0 ? diary.ToString() : " none"));
            // "-subFights n": the twelve CPU fights again with n other sets of seeds, for how often holds work in real fights
            if (int.TryParse(Arg("-subFights"), out int sets) && sets > 0)
            {
                string[] ids = { "clepto", "tp", "sparring_mt", "sparring_wr" };
                int fights = 0, subWins = 0, attempts = 0, tapped = 0; float aGood = 0, aTaps = 0, dGood = 0, dTaps = 0, aW = 0, dW = 0;
                var byHold = new Dictionary<SubHold, (int n, int t)>();
                for (int set = 1; set <= sets; set++)
                    for (int i = 0; i < 4; i++)
                        for (int j = 0; j < 4; j++)
                        {
                            if (i == j) continue;
                            int seed = 100 + i * 10 + j + set * 1000;
                            var r = new Rig(ids[i], ids[j], dist: 2.9f, seed: seed);
                            var brains = new[] { new CpuBrain(0, Difficulty.Normal, seed + 1), new CpuBrain(1, Difficulty.Normal, seed + 2) };
                            SubmissionState seen = null;
                            for (int t = 0; t < 60 * 60 * 6 && r.sim.phase != FightPhase.Over; t++)
                            {
                                var ca = brains[0].Finalize(brains[0].Think(r.sim)); var cb = brains[1].Finalize(brains[1].Think(r.sim));
                                r.Step(ca, cb); brains[0].PostTick(r.sim); brains[1].PostTick(r.sim);
                                if (r.sim.hold != null && r.sim.hold != seen) { seen = r.sim.hold; attempts++; aW += seen.gauge[seen.attacker].width; dW += seen.gauge[1 - seen.attacker].width; }
                                if (seen != null && (seen.tapAt >= 0f || r.sim.hold != seen))
                                {
                                    var A = seen.gauge[seen.attacker]; var D = seen.gauge[1 - seen.attacker];
                                    aGood += A.good; aTaps += A.taps; dGood += D.good; dTaps += D.taps;
                                    bool tap = seen.tapAt >= 0f; if (tap) tapped++;
                                    byHold.TryGetValue(seen.hold, out var h); byHold[seen.hold] = (h.n + 1, h.t + (tap ? 1 : 0));
                                    seen = null;
                                }
                            }
                            fights++;
                            if (r.sim.result != null && r.sim.result.method == FightMethod.Submission) subWins++;
                        }
                Info($"holds in {fights} more CPU fights: {subWins} ended in a submission ({subWins * 100 / Mathf.Max(1, fights)} %), {attempts} holds tried, {tapped} tapped ({tapped * 100 / Mathf.Max(1, attempts)} %); " +
                     $"attacker {aGood * 100 / Mathf.Max(1, aTaps):0} % of {aTaps:0} taps on a gold of {aW / Mathf.Max(1, attempts):0.00}, defender {dGood * 100 / Mathf.Max(1, dTaps):0} % of {dTaps:0} on {dW / Mathf.Max(1, attempts):0.00}; " +
                     string.Join(", ", byHold.Select(e => $"{FightSim.HoldName(e.Key).ToLowerInvariant()} {e.Value.t}/{e.Value.n}")));
            }
            float rate = allTaps / (float)Mathf.Max(1, all);
            Check(rate >= .15f && rate <= .45f && even <= .55f, $"between two CPU fighters some holds end in a tap and most do not, the fresh more than the tired ({rate * 100:0} % of {all}; an even choke {even * 100:0} %)");
        }

        static void SubmissionTests()
        {
            var data = CombatData.Load();
            HoldOdds();
            Check(data.version >= 4 && data.styles.All(s => s.submission > 0f), $"data: version {data.version}, every style has a submission skill ({string.Join(", ", data.styles.Select(s => s.id + " " + s.submission.ToString("0.00") + "/" + s.subBias.ToString("0.00")))})");

            // --- SUB (the kick) puts on the hold of the place, and nothing where there is none
            void From(string where, Func<Rig> make, int who, bool level, SubHold want)
            {
                var r = make();
                r.Run(1, who == 0 ? (Func<int, FighterCommand>)(t => Sub(level)) : null, who == 1 ? (Func<int, FighterCommand>)(t => Sub(level)) : null);
                var hs = r.sim.hold;
                bool ok = want == SubHold.None ? hs == null : hs != null && hs.hold == want && hs.attacker == who && r.sim.f[0].mode == FighterMode.Submission && r.sim.f[1].mode == FighterMode.Submission;
                Check(ok, $"SUB {where}: {(want == SubHold.None ? "no hold" : FightSim.HoldName(want))} (got {(hs == null ? "none" : hs.hold + " by " + hs.attacker)})");
                if (want != SubHold.None) Check(r.Any(FightEventType.SubAttempt, who) && r.sim.f[who].stats.subAttempts == 1, $"SUB {where}: the attempt is announced and counted");
            }
            From("from the mount", () => OnTheMat(0, GroundPosition.Mount), 0, false, SubHold.Armbar);
            From("from the back", () => OnTheMat(0, GroundPosition.Back), 0, false, SubHold.RearNaked);
            From("off the back in the guard", () => OnTheMat(1, GroundPosition.Guard), 0, false, SubHold.Triangle);
            From("off the back in the guard with LEVEL", () => OnTheMat(1, GroundPosition.Guard), 0, true, SubHold.Kimura);
            From("on top in the guard", () => OnTheMat(0, GroundPosition.Guard), 0, false, SubHold.None);
            From("under the mount", () => OnTheMat(1, GroundPosition.Mount), 0, false, SubHold.None);
            From("with the back taken", () => OnTheMat(1, GroundPosition.Back), 0, false, SubHold.None);
            // Build 012: side control and half guard
            From("from side control", () => OnTheMat(0, GroundPosition.SideControl), 0, false, SubHold.Americana);
            From("from side control with LEVEL", () => OnTheMat(0, GroundPosition.SideControl), 0, true, SubHold.ArmTriangle);
            From("on top in half guard", () => OnTheMat(0, GroundPosition.HalfGuard), 0, false, SubHold.ArmTriangle);
            From("under half guard", () => OnTheMat(1, GroundPosition.HalfGuard), 0, false, SubHold.Kimura);
            From("under side control", () => OnTheMat(1, GroundPosition.SideControl), 0, false, SubHold.None);
            From("controlled in the clinch", () => { var r = new Rig(dist: .8f); r.sim.DebugStartClinch(1); r.Run(10); return r; }, 0, false, SubHold.Guillotine);
            From("in control of the clinch", () => { var r = new Rig(dist: .8f); r.sim.DebugStartClinch(0); r.Run(10); return r; }, 0, false, SubHold.None);
            {
                var r = new Rig(dist: 1.2f);
                r.Run(1, t => Sub());
                Check(r.sim.hold == null && (r.sim.f[0].mode == FighterMode.Attack && r.sim.f[0].move != null && r.sim.f[0].move.IsKick), "SUB on the feet with nothing to catch is still the kick");
            }

            // --- the guillotine on a head that came in low: sprawl on a shot, then SUB
            {
                var r = new Rig(dist: 1.25f, seed: 21);
                bool sprawled = false, caught = false;
                for (int t = 0; t < 200 && !caught; t++)
                {
                    var a = default(FighterCommand); var b = default(FighterCommand);
                    if (t == 0) b = new FighterCommand { grapple = true, level = true }; // he shoots
                    if (!sprawled && r.sim.f[1].mode == FighterMode.Shoot) a = new FighterCommand { grapple = true };
                    if (r.sim.NeckWindow(0) > 0f && r.sim.f[1].mode == FighterMode.Stuffed) { a = Sub(); caught = true; }
                    r.Step(a, b);
                    sprawled |= r.Any(FightEventType.Sprawled, 0);
                }
                Check(sprawled, "guillotine setup: the shot is sprawled on");
                Check(caught && r.sim.hold != null && r.sim.hold.hold == SubHold.Guillotine && r.sim.hold.tight, "a sprawl opens the neck: SUB catches a tight guillotine");
                Violations(r, "guillotine off a sprawl");
            }

            // --- the grip battle
            {
                // a perfect attacker against a defender who does nothing: the tap, and the submission win
                var r = OnTheMat(0, GroundPosition.Mount);
                r.Run(1, t => Sub());
                float startedAt = r.sim.time;
                int t0 = r.ticks;
                for (int t = 0; t < 60 * 8 && r.sim.result == null; t++) r.Step(GoodTaps(r.sim, 0), default);
                float took = r.sim.time - startedAt;
                var res = r.sim.result;
                Check(res != null && res.method == FightMethod.Submission && res.winner == 0 && res.detail == "SUBMISSION · ARMBAR",
                      $"a perfect armbar ends the fight: {res?.method} {res?.detail} after {took:0.0} s");
                Check(took >= 1.2f && took <= FightSim.HoldLimit, $"a perfect hold takes a moment, not an instant ({took:0.0} s)");
                Check(r.Any(FightEventType.SubTap, 0) && r.sim.f[0].stats.subs == 1, "the tap is an event and counts as a submission");
                Check(r.sim.f[1].holdTap >= 0f && r.sim.f[0].mode == FighterMode.Submission, "after the tap the hold stays on for a moment (the hand taps)");
                // then the attacker lets go and gets up, and the one who tapped gets up after him
                for (int t = 0; t < 60 * 5; t++) r.Step(default, default);
                Check(r.sim.f[0].mode == FighterMode.Victory || r.sim.f[0].mode == FighterMode.Neutral, $"after the tap the winner is up and celebrates ({r.sim.f[0].mode})");
                Check(r.sim.f[1].mode == FighterMode.Neutral && r.sim.hold == null && r.sim.ground == null, $"the one who tapped gets up ({r.sim.f[1].mode})");
                Violations(r, "armbar to the tap and the release");
            }
            {
                // a perfect defender against an attacker who does nothing: out of the armbar, both get up; the attacker pays
                var r = OnTheMat(0, GroundPosition.Mount);
                r.Run(1, t => Sub());
                float st = r.sim.f[0].stamina;
                for (int t = 0; t < 60 * 7 && r.sim.hold != null; t++) r.Step(default, GoodTaps(r.sim, 1));
                Check(r.sim.hold == null && r.sim.result == null && r.Any(FightEventType.SubEscape, 1), "a perfect defender escapes the armbar");
                Check(r.sim.ground == null && r.sim.f[0].mode == FighterMode.GetUp && r.sim.f[1].mode == FighterMode.GetUp, $"out of an armbar both get up ({r.sim.f[0].mode}/{r.sim.f[1].mode})");
                Check(r.sim.f[0].subCooldown > 8f && r.sim.f[0].stamina < st - 12f, $"a failed hold costs stamina ({st:0} → {r.sim.f[0].stamina:0}) and time before the next one");
                Check(r.sim.SubFor(r.sim.f[0], false, true) == SubHold.None, "on the feet after it there is no hold to put on");
                r.Run(60 * 3);
                Violations(r, "escape from the armbar");
            }
            {
                // out of a triangle the top fighter passes straight to the mount
                var r = OnTheMat(1, GroundPosition.Guard);
                r.Run(1, t => Sub());
                for (int t = 0; t < 60 * 7 && r.sim.hold != null; t++) r.Step(default, GoodTaps(r.sim, 1));
                Check(r.sim.ground != null && r.sim.ground.position == GroundPosition.Mount && r.sim.ground.top == 1 && r.sim.f[0].mode == FighterMode.Ground,
                      $"out of the triangle he passes to the mount ({r.sim.ground?.position})");
                r.Run(60);
                Violations(r, "escape from the triangle");
            }
            {
                // out of the guillotine they come apart on their feet
                var r = new Rig(dist: .8f); r.sim.DebugStartClinch(1); r.Run(10);
                r.Run(1, t => Sub());
                for (int t = 0; t < 60 * 7 && r.sim.hold != null; t++) r.Step(default, GoodTaps(r.sim, 1));
                r.Run(30);
                float apart = CombatGeometry.Flat(r.sim.f[1].pos - r.sim.f[0].pos).magnitude;
                Check(r.sim.clinch == null && r.sim.ground == null && r.sim.f[0].mode != FighterMode.Submission && r.sim.f[1].mode != FighterMode.Submission && apart > .85f,
                      $"out of the guillotine they come apart on their feet ({apart:0.00} m, {r.sim.f[0].mode}/{r.sim.f[1].mode})");
                Violations(r, "escape from the guillotine");
            }
            {
                // nobody taps: after the five seconds the defender has survived it
                var r = OnTheMat(0, GroundPosition.Back);
                r.Run(1, t => Sub());
                int n = 0;
                while (r.sim.hold != null && n++ < 60 * 8) r.Step(default, default);
                float lasted = n / 60f;
                Check(r.sim.result == null && r.Any(FightEventType.SubEscape, 1) && lasted >= FightSim.HoldLimit - .1f && lasted <= FightSim.HoldLimit + .2f,
                      $"untapped, a hold runs out after {lasted:0.0} s and he has survived it");
            }
            {
                // mashing every button every tick slips and locks out: it does not finish a hold
                var r = OnTheMat(0, GroundPosition.Mount, seed: 9);
                r.Run(1, t => Sub());
                float best = 0f; int slips = 0;
                while (r.sim.hold != null && r.sim.result == null)
                {
                    r.Step(new FighterCommand { jab = true, cross = true }, default);
                    if (r.sim.hold != null) best = Mathf.Max(best, r.sim.hold.gauge[0].fill);
                }
                slips = r.Count(FightEventType.SubSlip, 0);
                Check(r.sim.result == null && slips > 5, $"mashing does not finish a hold ({slips} slips, the bar got to {best:0})");
            }
            {
                // the gold: a better position, a better grappler, a hurt man
                float Width(Func<Rig> make, int who)
                {
                    var r = make(); r.Run(1, who == 0 ? (Func<int, FighterCommand>)(t => Sub()) : null, who == 1 ? (Func<int, FighterCommand>)(t => Sub()) : null);
                    return r.sim.hold != null ? r.sim.hold.gauge[who].width : -1f;
                }
                float rnc = Width(() => OnTheMat(0, GroundPosition.Back, "sparring_wr", "tp"), 0);
                float arm = Width(() => OnTheMat(0, GroundPosition.Mount, "sparring_wr", "tp"), 0);
                float boxerRnc = Width(() => OnTheMat(0, GroundPosition.Back, "tp", "sparring_wr"), 0);
                float hurt, fresh, hurtDef, freshDef;
                {
                    var r = OnTheMat(0, GroundPosition.Mount, "clepto", "sparring_mt");
                    r.Run(1, t => Sub()); fresh = r.sim.hold.gauge[0].width; freshDef = r.sim.hold.gauge[1].width;
                    r = OnTheMat(0, GroundPosition.Mount, "clepto", "sparring_mt");
                    r.sim.f[1].hp = 20f; r.sim.f[1].daze = 60f; r.sim.f[1].stamina = 25f;
                    r.Run(1, t => Sub()); hurt = r.sim.hold.gauge[0].width; hurtDef = r.sim.hold.gauge[1].width;
                }
                float loose = Width(() => { var r = new Rig("clepto", "tp", dist: .8f); r.sim.DebugStartClinch(1); r.Run(10); return r; }, 0);
                Info($"gold widths: wrestler RNC {rnc:0.000}, armbar {arm:0.000}, boxer RNC {boxerRnc:0.000}, loose guillotine {loose:0.000}; armbar on a fresh man {fresh:0.000} (his {freshDef:0.000}), on a hurt man {hurt:0.000} (his {hurtDef:0.000})");
                Check(rnc > arm && rnc > boxerRnc * 1.3f && loose < arm, "the gold is wider for the better position and the better grappler");
                Check(hurt > fresh * 1.15f && hurtDef < freshDef * .75f, "against a hurt, tired man the gold is wider for the hold and narrower for his escape");
            }

            // --- the back: a mounted man who turns away gives it up
            {
                var r = OnTheMat(0, GroundPosition.Mount);
                r.sim.DebugTurnAway();
                r.Run(1, t => new FighterCommand { grapple = true });
                Check(r.sim.ground != null && r.sim.ground.position == GroundPosition.Back && r.Any(FightEventType.BackTake, 0) && r.sim.f[0].stats.backTakes == 1,
                      "he turns away: GRAB takes the back");
                r.Run(60);
                float face = Mathf.Abs(Mathf.DeltaAngle(r.sim.f[0].yaw * Mathf.Rad2Deg, r.sim.f[1].yaw * Mathf.Rad2Deg));
                Check(face < 25f, $"on the back both face the same way ({face:0}°)");
                Check(r.sim.SubFor(r.sim.f[0], false) == SubHold.RearNaked, "from the back SUB is the rear-naked choke");
                Violations(r, "back take");
            }
            {
                var r = OnTheMat(0, GroundPosition.Mount);
                r.sim.DebugTurnAway();
                float before = r.sim.ground.escape;
                r.Run(Mathf.CeilToInt(FightSim.TurnAwayWindow * 60f) + 5);
                Check(r.sim.ground == null || r.sim.ground.position == GroundPosition.HalfGuard || r.sim.ground.position == GroundPosition.Mount && r.sim.ground.escape >= before + 29f,
                      $"a turn nobody takes carries him most of the way out of the mount (Build 012: or out to half guard; now {r.sim.ground?.position})");
            }

            // --- training: the tap is shown, nobody wins, they go on from the position
            {
                var r = OnTheMat(0, GroundPosition.Mount, training: true);
                r.Run(1, t => Sub());
                for (int t = 0; t < 60 * 8 && !r.Any(FightEventType.SubTap); t++) r.Step(GoodTaps(r.sim, 0), default);
                r.Run(90);
                Check(r.Any(FightEventType.SubTap, 0) && r.sim.result == null && r.sim.phase == FightPhase.Fighting && r.sim.hold == null && r.sim.ground != null &&
                      r.sim.f[0].mode == FighterMode.Ground, "training: TAPPED! and they go on from the mount");
                Violations(r, "training tap");
            }

            // --- the bell in the middle of a hold
            {
                var r = OnTheMat(0, GroundPosition.Back, seed: 5);
                r.Run(1, t => Sub());
                r.sim.clock = .3f;
                r.Run(60 * 3);
                Check(r.sim.phase == FightPhase.RoundBreak && r.sim.hold == null && r.sim.f[0].mode != FighterMode.Submission && r.sim.f[1].mode != FighterMode.Submission,
                      "the bell ends a hold and both get up");
                Violations(r, "bell in a hold");
            }

            // --- stats and the haptics of a tap-out
            Check(Haptics.ForEvent(FightEventType.SubTap, 1, 0, 0f, false) == HapticKind.Squeeze && Haptics.ForEvent(FightEventType.SubCrank, 0, 1, .5f, false) == HapticKind.Light,
                  "haptics: a tap-out squeezes, your tap in the gold clicks");
            Check(FightSim.HoldLies(SubHold.Armbar, true) == GrappleRole.Bottom && FightSim.HoldLies(SubHold.RearNaked, true) == GrappleRole.Top && FightSim.HoldLies(SubHold.Guillotine, true) == GrappleRole.None,
                  "after a hold each gets up the way the hold left him");
        }

        /// <summary>From the CPU soak: how many fights ended in a submission, and the holds tried.</summary>
        static string SubSummary(List<(string a, string b, FightResult res, FightStats sa, FightStats sb)> fights)
        {
            var sb = new StringBuilder();
            int subs = fights.Count(f => f.res != null && f.res.method == FightMethod.Submission);
            int tries = fights.Sum(f => f.sa.subAttempts + f.sb.subAttempts), backs = fights.Sum(f => f.sa.backTakes + f.sb.backTakes);
            sb.Append($"{subs} of {fights.Count} CPU fights ended in a submission, {tries} holds tried, {backs} backs taken");
            foreach (var f in fights.Where(x => x.res != null && x.res.method == FightMethod.Submission)) sb.Append($"\n        {f.a} vs {f.b}: {f.res.detail} R{f.res.round}");
            return sb.ToString();
        }
    }
}
