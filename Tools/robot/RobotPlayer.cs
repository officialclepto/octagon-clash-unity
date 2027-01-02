// TEST COPY ONLY, never part of the game: a robot that plays the finished program by touch, takes pictures and logs every error.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace TBC.Octagon
{
    public sealed partial class OctagonHud
    {
        public string RobotScreen => screen;
        static string RobotWords(Btn b) => b.label == null ? "" : b.label.text.Replace("\n", " ").Trim();
        static bool RobotShows(Btn b) => b != null && b.visible && b.rt != null && b.rt.gameObject.activeInHierarchy;
        static Vector2 RobotMiddle(RectTransform rt) { var c = new Vector3[4]; rt.GetWorldCorners(c); return (c[0] + c[2]) * .5f; }
        public string RobotButtons() => string.Join(" | ", menuButtons.Where(RobotShows).Select(RobotWords).Where(w => w.Length > 1).Distinct());

        /// <summary>Any visible menu button, for the player who tries everything.</summary>
        public bool RobotAny(System.Random dice, out string words, out Vector2 at)
        {
            var all = menuButtons.Where(RobotShows).ToList(); words = ""; at = default;
            if (all.Count == 0) return false;
            var b = all[dice.Next(all.Count)]; words = RobotWords(b); at = RobotMiddle(b.rt); return true;
        }

        /// <summary>The middle of the visible menu button with these words (or that starts with them).</summary>
        public bool RobotFind(string words, out Vector2 at)
        {
            at = default;
            for (int pass = 0; pass < 2; pass++)
                foreach (var b in menuButtons)
                {
                    if (!RobotShows(b)) continue;
                    string w = RobotWords(b);
                    bool hit = pass == 0 ? w.Equals(words, StringComparison.OrdinalIgnoreCase) : w.StartsWith(words, StringComparison.OrdinalIgnoreCase);
                    if (hit) { at = RobotMiddle(b.rt); return true; }
                }
            return false;
        }

        /// <summary>A row of the career list that starts with these words (or says just them: "HAIR$"): 0 the row itself, -1 its minus, 1 its plus.</summary>
        public bool RobotRow(string words, int part, out Vector2 at)
        {
            at = default; bool whole = words.EndsWith("$"); words = words.TrimEnd('$');
            for (int k = 0; k < cRows.Length; k++)
            {
                if (!RobotShows(cRows[k]) || !(whole ? RobotWords(cRows[k]).Equals(words, StringComparison.OrdinalIgnoreCase) : RobotWords(cRows[k]).StartsWith(words, StringComparison.OrdinalIgnoreCase))) continue;
                var b = part < 0 ? cDec[k] : part > 0 ? cInc[k] : cRows[k];
                if (!RobotShows(b)) return false;
                at = RobotMiddle(b.rt); return true;
            }
            return false;
        }

        public Vector2 RobotSpot(string id)
        {
            Btn b = id switch
            {
                "jab" => bJab, "cross" => bCross, "hook" => bHook, "upper" => bUpper, "kick" => bKick, "low" => bLow, "block" => bBlock, "slip" => bSlip,
                "grab" => bGrab, "level" => bLevel, "start" => startBtn, "rounds" => roundsBtn, "skip" => skipBtn, "a" => resultA, "b" => resultB, _ => bPause
            };
            return RobotMiddle(b.rt);
        }
        public void RobotInFront(Camera c) => AttachToCamera(c);
        public void RobotBack() { canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.worldCamera = null; Canvas.ForceUpdateCanvases(); UpdateSafeArea(true); }
    }

    public sealed partial class OctagonFightDirector
    {
        public string RobotState => state.ToString();
        public string RobotPage => fe;
        public Camera RobotCamera => cam;
        public string RobotCareer => career == null ? "none" : cs + " " + career.Me?.Record;
        public float RobotFps => fpsSmooth;
        /// <summary>What Boot does on a phone and not on a computer.</summary>
        public void RobotPhone()
        {
            PhoneProfile(GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset);
            hud.ShowTouchControls = true; input.SetDevice(hud.Device = PromptDevice.Touch);
            quality = StartQuality(true, true, 6000, -1, -1); ApplyQuality(); RefreshMenu();
        }
        public QualityPreset RobotQuality { get => quality; set { quality = value; ApplyQuality(); } }
    }

    [DefaultExecutionOrder(32000)]
    public sealed class RobotPlayer : MonoBehaviour
    {
        static string Out, Only = "";
        int pass, fail, errors, finger, stickFinger;
        readonly HashSet<string> seen = new HashSet<string>();
        OctagonFightDirector d; OctagonHud h; Touchscreen glass;
        RenderTexture rt; Texture2D tex;
        float began, alive; bool done;
        readonly System.Random dice = new System.Random(7);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            var args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "-robot");
            if (at < 0 || at + 1 >= args.Length) return;
            Out = args[at + 1]; Directory.CreateDirectory(Out);
            int only = Array.IndexOf(args, "-robotOnly"); if (only >= 0 && only + 1 < args.Length) Only = args[only + 1];
            File.WriteAllText(Path.Combine(Out, "robot.txt"), "");
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            PlayerPrefs.DeleteAll(); // this program has its own name, so its own settings
            PlayerPrefs.SetInt("octagon.substyle", 0); // Build 018: the robot times the needle (the other battles are tested in the labs)
            CareerEngine.SavePathOverride = Path.Combine(Out, "career.json");
            if (File.Exists(CareerEngine.SavePathOverride)) File.Delete(CareerEngine.SavePathOverride);
            int phone = Array.IndexOf(QualitySettings.names, "Mobile"); if (phone >= 0) QualitySettings.SetQualityLevel(phone, true);
            var go = new GameObject("Robot"); DontDestroyOnLoad(go); go.AddComponent<RobotPlayer>();
        }

        void Awake()
        {
            began = alive = Time.realtimeSinceStartup;
            why = Debug.isDebugBuild; if (why) { GraphicsSettings.logWhenShaderIsCompiled = true; Listen(); }
            Application.logMessageReceived += Heard;
            // the thread that draws reports every version of a shader that the graphics driver has to prepare
            if (why) Application.logMessageReceivedThreaded += (msg, stack, type) => { if (type == LogType.Log && msg.StartsWith("Uploaded shader")) prepared.Enqueue(msg); };
            glass = InputSystem.AddDevice<Touchscreen>();
            rt = new RenderTexture(1734, 800, 24, RenderTextureFormat.ARGB32); tex = new Texture2D(1734, 800, TextureFormat.RGB24, false);
            Say($"quality level {QualitySettings.names[QualitySettings.GetQualityLevel()]}, {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}), screen {Screen.width} x {Screen.height}, batch {Application.isBatchMode}");
            StartCoroutine(Play());
        }

        readonly System.Collections.Concurrent.ConcurrentQueue<string> prepared = new System.Collections.Concurrent.ConcurrentQueue<string>();

        /// <summary>The shader versions prepared since the last frame, and where in the game that was (on a phone it can stop the picture).</summary>
        void Prepared()
        {
            while (prepared.TryDequeue(out var msg))
            {
                if (d == null || h == null) continue;
                made++; File.AppendAllText(Path.Combine(Out, "shaders.txt"), $"{Time.realtimeSinceStartup - began,6:0.0}  {Place}  {msg.Replace("\n", " ")}\n");
            }
        }

        void Heard(string msg, string stack, LogType type)
        {
            if (type == LogType.Log) return;
            if (type != LogType.Warning) errors++;
            if (!seen.Add(type + msg)) return;
            string where = string.Join("\n          ", (stack ?? "").Split('\n').Where(l => l.Trim().Length > 0).Take(9));
            Say((type == LogType.Warning ? "warning: " : "ERROR " + type + ": ") + msg + (type == LogType.Warning ? "" : "\n          " + where));
        }

        void Say(string s) => File.AppendAllText(Path.Combine(Out, "robot.txt"), $"{Time.realtimeSinceStartup - began,6:0.0}  {s}\n");
        void Check(bool ok, string what) { if (ok) pass++; else fail++; alive = Time.realtimeSinceStartup; Say((ok ? "PASS  " : "FAIL  ") + what); }

        void Update()
        {
            if (done) return;
            Prepared();
            float now = Time.realtimeSinceStartup;
            if (h != null && d != null && now > look) { look = now + .3f; Texts(h.DebugTextProblems(), "playing"); }
            if (now - alive > 90f) { Check(false, $"stuck for 90 seconds ({d?.RobotState}, {h?.RobotScreen}: {h?.RobotButtons()})"); Finish(); }
            else if (now - began > 1100f) { Check(false, "still playing after 18 minutes"); Finish(); }
        }

        void LateUpdate()
        {
            if (why && Time.realtimeSinceStartup > lookAgain) Listen();
            if (done || d == null || h == null) return;
            Framing(); Stiff(); Stutter();
        }

        // ------------------------------------------------------------ what a person would notice: a stiff T-pose, a body that jumps, a picture that stands still
        int stiff, jumps, stutters, calm; string lastPlace = ""; float placeAt, worst; string worstAt = "";
        readonly Dictionary<string, (int n, float sum, float worst)> slow = new Dictionary<string, (int, float, float)>(); readonly Dictionary<string, int> often = new Dictionary<string, int>();
        /// <summary>How many times this has been said before.</summary>
        int Often(string what) { often.TryGetValue(what, out int n); often[what] = n + 1; return n; }
        readonly Vector3[] hips = new Vector3[2]; readonly FighterView[] whose = new FighterView[2];
        string Place => d.RobotState + "/" + h.RobotScreen;

        void Stiff()
        {
            var views = d.Views; if (views == null) return;
            for (int i = 0; i < 2 && i < views.Length; i++)
            {
                var v = views[i]; if (v == null) continue;
                Transform ls = v.Bone(HumanBodyBones.LeftUpperArm), le = v.Bone(HumanBodyBones.LeftLowerArm), lh = v.Bone(HumanBodyBones.LeftHand);
                Transform rs = v.Bone(HumanBodyBones.RightUpperArm), re = v.Bone(HumanBodyBones.RightLowerArm), rh = v.Bone(HumanBodyBones.RightHand), hip = v.Bone(HumanBodyBones.Hips);
                if (ls == null || le == null || lh == null || rs == null || re == null || rh == null || hip == null || !ls.gameObject.activeInHierarchy || v.Hidden) { whose[i] = null; continue; }
                Vector3 l = lh.position - ls.position, r = rh.position - rs.position;
                bool straight = l.magnitude > .985f * ((le.position - ls.position).magnitude + (lh.position - le.position).magnitude) && r.magnitude > .985f * ((re.position - rs.position).magnitude + (rh.position - re.position).magnitude);
                if (straight && Mathf.Abs(l.normalized.y) < .15f && Mathf.Abs(r.normalized.y) < .15f && Vector3.Dot(l.normalized, r.normalized) < -.97f && ++stiff > 0 && Often("T-pose " + i + Place) < 2)
                { Check(false, $"fighter {i} stands in a T-pose ({Place}, {Time.realtimeSinceStartup - placeAt:0.00} s after it began)"); if (stiff <= 3) Picture("tpose_" + stiff); }
                float far = (hip.position - hips[i]).magnitude;
                if (whose[i] == v && d.RobotState == "Fight" && Place == lastPlace && d.Sim.phase == FightPhase.Fighting && far > .45f && Time.unscaledDeltaTime < .05f && ++jumps <= 12)
                    Check(false, $"fighter {i} jumps {far:0.00} m in one frame ({Place}, {d.Sim.f[i].mode} {d.Sim.f[i].role}, other {d.Sim.f[1 - i].mode})");
                hips[i] = hip.position; whose[i] = v;
            }
            if (Place != lastPlace) { lastPlace = Place; placeAt = Time.realtimeSinceStartup; }
        }

        void Stutter()
        {
            if (calm > 0) { calm--; return; } // taking a picture takes time itself
            float ms = Time.unscaledDeltaTime * 1000f;
            if (why && litter.Valid) { if (!litterOf.TryGetValue(Place, out var l)) litterOf[Place] = l = new List<long>(4096); l.Add(litter.LastValue); }
            if (ms > worst) { worst = ms; worstAt = $"{Place}, {Time.realtimeSinceStartup - placeAt:0.00} s after it began"; }
            if (ms > 70f) { stutters++; var s = slow.TryGetValue(Place, out var was) ? was : (0, 0f, 0f); slow[Place] = (s.Item1 + 1, s.Item2 + ms, Mathf.Max(s.Item3, ms)); }
            if (ms > 70f) { if (Often("stutter " + Place) < (why ? 40 : 8)) Say($"the picture stands still for {ms:0} ms ({Place}, {Time.realtimeSinceStartup - placeAt:0.00} s after it began)" + Why()); }
        }

        // ------------------------------------------------------------ a development build (robot.py --why): what a frame that took too long was spent on
        readonly List<(string name, ProfilerRecorder rec)> markers = new List<(string, ProfilerRecorder)>();
        readonly HashSet<string> marked = new HashSet<string>();
        bool why; float lookAgain; int made;
        ProfilerRecorder litter; readonly Dictionary<string, List<long>> litterOf = new Dictionary<string, List<long>>(); // memory thrown away per frame: a phone stops to clean it up

        /// <summary>Listens to every marker of the engine there is by now (some appear when their part of the engine is used for the first time).</summary>
        void Listen()
        {
            lookAgain = Time.realtimeSinceStartup + 2f;
            if (!litter.Valid) litter = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            var all = new List<ProfilerRecorderHandle>(); ProfilerRecorderHandle.GetAvailable(all);
            foreach (var one in all)
            {
                var what = ProfilerRecorderHandle.GetDescription(one);
                if (what.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds && marked.Add(what.Name)) markers.Add((what.Name, new ProfilerRecorder(one, 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.StartImmediately)));
            }
        }

        string Why()
        {
            if (!why) return "";
            var top = markers.Where(m => m.rec.Valid && m.rec.LastValue > 4000000).OrderByDescending(m => m.rec.LastValue).Take(26).Select(m => $"{m.name} {m.rec.LastValue / 1e6:0}");
            return "\n          " + string.Join(", ", top);
        }

        void Finish()
        {
            done = true;
            Say($"T-poses {stiff}, jumps {jumps}, stutters over 70 ms {stutters}, the longest {worst:0} ms ({worstAt})");
            Say("slow frames by screen: " + string.Join("; ", slow.OrderByDescending(s => s.Value.sum).Select(s => $"{s.Key} {s.Value.n} ({s.Value.sum / 1000f:0.0} s, longest {s.Value.worst:0} ms)")));
            if (why) Say($"shader versions prepared while playing: {made}");
            if (why) Say("memory thrown away per frame, bytes (half of the frames below / nine of ten below): " + string.Join("; ", litterOf.Where(l => l.Value.Count > 30).OrderByDescending(l => l.Value.Count)
                .Select(l => { l.Value.Sort(); return $"{l.Key} {l.Value[l.Value.Count / 2]} / {l.Value[l.Value.Count * 9 / 10]}"; })));
            Say($"RESULT  PASS {pass}  FAIL {fail}  ERRORS {errors}");
            Application.Quit(fail + errors > 0 ? 1 : 0);
        }

        // ------------------------------------------------------------ the robot's hands
        void Put(int id, TouchPhase phase, Vector2 at) => InputSystem.QueueStateEvent(glass, new UnityEngine.InputSystem.LowLevel.TouchState { touchId = id, phase = phase, position = at, pressure = 1 });

        IEnumerator Wait(float s) { float until = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < until) yield return null; }

        IEnumerator TapAt(Vector2 at, float hold = .07f)
        {
            int id = ++finger;
            Put(id, TouchPhase.Began, at); yield return null;
            yield return Wait(hold);
            Put(id, TouchPhase.Ended, at); yield return null; yield return null;
        }

        IEnumerator Until(Func<bool> ok, float most, string what)
        {
            float from = Time.realtimeSinceStartup;
            while (!ok() && Time.realtimeSinceStartup - from < most) yield return null;
            Check(ok(), what + $" ({Time.realtimeSinceStartup - from:0.0} s; {d.RobotState}, {h.RobotScreen})");
        }

        IEnumerator Tap(string words)
        {
            float from = Time.realtimeSinceStartup; Vector2 at;
            while (!h.RobotFind(words, out at) && Time.realtimeSinceStartup - from < 2f) yield return null;
            if (!h.RobotFind(words, out at)) { Check(false, $"no button \"{words}\" on {h.RobotScreen}: {h.RobotButtons()}"); yield break; }
            yield return TapAt(at); yield return Wait(.12f);
        }

        IEnumerator Row(string words, int part = 0)
        {
            Vector2 at;
            foreach (var way in new[] { "MORE", "UP" })
                for (int k = 0; k < 6 && !h.RobotRow(words, part, out at); k++)
                {
                    if (!h.RobotFind(way, out var more)) break;
                    yield return TapAt(more); yield return Wait(.1f);
                }
            if (!h.RobotRow(words, part, out at)) { Check(false, $"no row \"{words}\" ({part}) in {d.RobotCareer}: {h.RobotButtons()}"); yield break; }
            yield return TapAt(at); yield return Wait(.1f);
        }

        // ------------------------------------------------------------ the robot's eyes
        Color32[] Shoot(Camera cam) { cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply(false); return tex.GetPixels32(); }
        static void ToLayer(Transform t, int layer) { t.gameObject.layer = layer; foreach (Transform c in t) ToLayer(c, layer); }

        void Picture(string name)
        {
            var cam = d.RobotCamera; var was = cam.targetTexture; var active = RenderTexture.active; var ucd = cam.GetUniversalAdditionalCameraData();
            bool post = ucd.renderPostProcessing; int mask = cam.cullingMask; var flags = cam.clearFlags; var bg = cam.backgroundColor;
            ToLayer(h.RootCanvas.transform, 5);
            cam.cullingMask = mask & ~(1 << 5); var px = Shoot(cam);
            cam.targetTexture = rt; h.RobotInFront(cam); ucd.renderPostProcessing = false; cam.cullingMask = 1 << 5; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black; var ub = Shoot(cam); cam.backgroundColor = Color.white; var uw = Shoot(cam);
            string bad = h.DebugTextProblems();
            ucd.renderPostProcessing = post; cam.cullingMask = mask; cam.clearFlags = flags; cam.backgroundColor = bg;
            RenderTexture.active = active; cam.targetTexture = was; h.RobotBack();
            int pink = 0; double light = 0, square = 0;
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                if (i % 3 == 0) { if (c.r > 235 && c.g < 30 && c.b > 235) pink++; double v = (c.r + c.g + c.b) / 765.0; light += v; square += v * v; }
                float a = 1f - (uw[i].g - ub[i].g) / 255f; // how much of the scene the HUD covers here
                if (a > .003f) px[i] = new Color32((byte)Mathf.Min(255, ub[i].r + c.r * (1 - a)), (byte)Mathf.Min(255, ub[i].g + c.g * (1 - a)), (byte)Mathf.Min(255, ub[i].b + c.b * (1 - a)), 255);
            }
            int n = (px.Length + 2) / 3; light /= n; double spread = Math.Sqrt(Math.Max(0, square / n - light * light));
            tex.SetPixels32(px); tex.Apply(false); File.WriteAllBytes(Path.Combine(Out, name + ".png"), tex.EncodeToPNG());
            calm = 3;
            Check(pink < 60 && light > .01 && spread > .02, $"picture {name}: no missing material, not empty (pink {pink}, light {light:0.000}, spread {spread:0.000}), {d.RobotFps:0} frames a second");
            Texts(bad, name);
        }

        readonly HashSet<string> crowded = new HashSet<string>();
        /// <summary>Words over other words: each pair once, without the numbers in them.</summary>
        void Texts(string bad, string where)
        {
            foreach (var one in bad.Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries))
                if (crowded.Add(System.Text.RegularExpressions.Regex.Replace(one, "[0-9]+", "#"))) Check(false, $"words over words ({where}, {d.RobotState}/{h.RobotScreen}): {one}");
        }

        // how the camera holds the two fighters, frame by frame
        int frames, feetOut, headOut, sideOut; float lowFoot = 1, highHead = 0, look; readonly float[] near = new float[2];
        void Framing()
        {
            if (d == null || h == null || d.Sim == null || d.RobotState != "Fight" || d.Sim.phase != FightPhase.Fighting) return;
            var cam = d.RobotCamera; bool foot = false, head = false, side = false; float low = 1;
            foreach (var v in d.Views)
                foreach (var bone in new[] { HumanBodyBones.Head, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                {
                    Vector3 p = cam.WorldToViewportPoint(v.Bone(bone).position);
                    if (bone == HumanBodyBones.Head) { highHead = Mathf.Max(highHead, p.y); if (p.y > .97f) head = true; } else { low = Mathf.Min(low, p.y); if (p.y < .015f) foot = true; }
                    if (p.x < .02f || p.x > .98f) side = true;
                }
            frames++; lowFoot = Mathf.Min(lowFoot, low); if (foot) feetOut++; if (head) headOut++; if (side) sideOut++;
        }
        void SayFraming(string what)
        {
            if (frames > 0) Say($"camera, {what}: {frames} frames, a foot below the picture in {100f * feetOut / frames:0.0}% (lowest {lowFoot:0.00}), a head above it in {100f * headOut / frames:0.0}% (highest {highHead:0.00}), someone off the side in {100f * sideOut / frames:0.0}%");
            frames = feetOut = headOut = sideOut = 0; lowFoot = 1; highHead = 0;
        }

        static int[] Count() => new[]
        {
            Resources.FindObjectsOfTypeAll<Texture2D>().Length, Resources.FindObjectsOfTypeAll<RenderTexture>().Length, Resources.FindObjectsOfTypeAll<Mesh>().Length,
            Resources.FindObjectsOfTypeAll<Material>().Length, Resources.FindObjectsOfTypeAll<GameObject>().Length, (int)(GC.GetTotalMemory(true) >> 20)
        };

        // ------------------------------------------------------------ the robot's fists
        /// <summary>One thumb on the stick, the other one on the buttons.</summary>
        IEnumerator Fight(float seconds)
        {
            float from = Time.realtimeSinceStartup; int n = 0;
            var home = new Vector2(Screen.width * .13f, Screen.height * .26f); float reach = 78f * Screen.height / 760f;
            stickFinger = ++finger; int mine = stickFinger;
            Put(mine, TouchPhase.Began, home); yield return null;
            string[] moves = { "jab", "cross", "jab", "hook", "low", "upper", "kick", "slip", "jab", "cross", "grab", "block", "level", "hook", "kick" };
            while (Time.realtimeSinceStartup - from < seconds && d.RobotState == "Fight")
            {
                float t = Time.realtimeSinceStartup - from;
                Put(mine, TouchPhase.Moved, home + new Vector2(Mathf.Lerp(.35f, 1f, Mathf.PingPong(t, 1f)), Mathf.Sin(t * 1.3f) * .7f) * reach);
                string move = moves[n % moves.Length]; n++;
                yield return TapAt(h.RobotSpot(move), move == "block" ? .45f : n % 6 == 0 ? .8f : .05f);
                yield return Wait(.1f + (float)dice.NextDouble() * .15f);
            }
            Put(mine, TouchPhase.Ended, home); yield return null; yield return null;
        }

        /// <summary>From the versus screen to the bell.</summary>
        IEnumerator ToTheBell(string tag, bool watch)
        {
            yield return Until(() => h.RobotScreen == "vs" || h.RobotScreen == "tale" || d.RobotState == "Fight", 4f, tag + ": the versus screen comes up");
            if (h.RobotScreen == "vs") { yield return Wait(1f); if (tag.Length < 12) Picture(tag + "_versus"); }
            yield return Until(() => h.RobotScreen == "tale" || d.RobotState == "Fight", 9f, tag + ": and goes on by itself");
            if (d.RobotState != "Fight")
            {
                if (watch)
                {
                    for (int part = 0; part < 3 && d.RobotState != "Fight"; part++)
                    {
                        yield return Wait(2.2f); Picture(tag + "_walkout_" + part);
                        yield return TapAt(new Vector2(Screen.width * .5f, Screen.height * .5f)); yield return Wait(.3f);
                    }
                    // Build 014: the face-off after the walkout (nose to nose, the referee between them); it goes on by itself
                    if (d.DebugInFaceOff) { yield return Wait(1.4f); if (tag.Length < 12) Picture(tag + "_faceoff"); }
                }
                else { yield return Wait(.8f); yield return TapAt(h.RobotSpot("skip")); }
            }
            yield return Until(() => d.RobotState == "Fight", 14f, tag + ": the fight starts");
            yield return Wait(.5f);
        }

        IEnumerator Pause()
        {
            yield return TapAt(h.RobotSpot("pause"));
            yield return Until(() => h.RobotScreen == "pause", 2f, "the pause button stops the fight");
        }

        IEnumerator BackToMain()
        {
            // Build 012: from the end of a fight (the finish and its replay) the results come first
            float from = Time.realtimeSinceStartup;
            // Build 014: and the referee raising the winner's hand (it goes on to the results by itself)
            while ((d.RobotState == "PostFight" || d.RobotState == "Replay" || d.DebugInVerdict) && Time.realtimeSinceStartup - from < 40f) yield return null;
            if (h.RobotScreen == "fight") yield return Pause();
            if (h.RobotScreen == "pause" || h.RobotScreen == "results") yield return Tap("FIGHTER SELECT");
            if (h.RobotScreen == "select") yield return Tap("BACK");
            yield return Until(() => h.RobotScreen == "main", 3f, "back on the start screen");
        }

        // ------------------------------------------------------------ the whole evening
        IEnumerator Play()
        {
            while (d == null) { d = FindAnyObjectByType<OctagonFightDirector>(); yield return null; }
            while (!d.Booted) yield return null;
            h = d.DebugHud; d.RobotPhone(); yield return Wait(1f);
            Say($"touch layout on, {h.RobotScreen}, screen {Screen.width} x {Screen.height}");
            Check(h.RobotScreen == "title", "the game starts on the title screen"); Picture("00_title");
            yield return TapAt(new Vector2(Screen.width * .5f, Screen.height * .4f));
            yield return Until(() => h.RobotScreen == "main", 3f, "a tap opens the start screen"); yield return Wait(1.5f); Picture("01_main");
            if (Only == "presets") { yield return Presets(); Finish(); yield break; }
            if (Only == "class") { yield return Class(); Finish(); yield break; }

            yield return Settings();
            yield return Presets();
            yield return FightNight();
            yield return TitleFight();
            yield return Watching();
            yield return Class();
            yield return Submissions();
            yield return Training();
            yield return Career();
            yield return Again();
            yield return Monkey(130f);
            Check(errors == 0, $"no error in the whole session ({errors})");
            Finish();
        }

        IEnumerator Settings()
        {
            yield return Tap("SETTINGS"); Picture("02_settings");
            foreach (var row in new[] { "CPU:", "CPU:", "CPU:", "ROUNDS:", "ROUNDS:", "ROUNDS:", "QUALITY:", "QUALITY:", "QUALITY:", "SOUND:", "SOUND:", "BLOOD:", "BLOOD:", "HAPTICS:", "HAPTICS:", "HAPTICS:", "FRAME RATE:", "FRAME RATE:", "FRAME RATE:", "FRAME RATE:" })
            { yield return Tap(row); yield return Wait(.15f); }
            for (int k = 0; k < 4; k++)
            {
                yield return Tap("EDIT TOUCH LAYOUT"); yield return Until(() => h.RobotScreen == "layout", 2f, "the layout editor opens"); yield return Wait(.2f); Picture("03_layout_" + k);
                if (k == 0)
                {
                    yield return Tap("SIZE +"); yield return Tap("OPACITY -");
                    var from = h.RobotSpot("kick"); int id = ++finger; Put(id, TouchPhase.Began, from); yield return null;
                    for (int s = 1; s <= 8; s++) { Put(id, TouchPhase.Moved, from + new Vector2(-6f, 5f) * s); yield return null; }
                    Put(id, TouchPhase.Ended, from + new Vector2(-48f, 40f)); yield return null; yield return null;
                    Check((h.RobotSpot("kick") - from).magnitude > 20f, "a button follows the finger in the layout editor");
                    yield return Tap("RESET"); yield return Wait(.1f);
                }
                yield return Tap("SAVE"); yield return Until(() => h.RobotScreen == "main", 2f, "SAVE & DONE goes back"); yield return Tap("CONTROLS:");
            }
            yield return Tap("SETTINGS");
            Check(errors == 0, $"no error in the settings ({errors})");
        }

        /// <summary>Build 009: one moment of a fight in all three presets. A simpler picture is fine, another view is not: Builds 007 and 008 cut a corner out
        /// of the picture on the owner's iPhone and stretched it over the screen. Under Direct3D 12 (robot.py --api d3d12) Windows has the same dynamic
        /// resolution as an iPhone, and the way of those builds is played again at the end, to see that this check would have found it.</summary>
        IEnumerator Presets()
        {
            int before = errors; var was = d.RobotQuality;
            yield return Tap("FIGHT NIGHT"); yield return Until(() => h.RobotScreen == "select", 2f, "FIGHT NIGHT opens fighter select");
            yield return Tap("CLEPTO"); yield return Tap("TP"); yield return TapAt(h.RobotSpot("start")); yield return ToTheBell("03_presets", false);
            yield return Wait(1.4f);
            d.enabled = false; // the moment stands still
            var cam = d.RobotCamera; float[] best = null;
            foreach (var q in new[] { QualityPreset.Quality, QualityPreset.Balanced, QualityPreset.Performance })
            {
                d.RobotQuality = q; for (int k = 0; k < 4; k++) yield return null;
                var small = Small(Shoot(cam)); Back(cam); Picture("03_preset_" + q.ToString().ToLowerInvariant());
                if (best == null) { best = small; continue; }
                var (zoom, x, y, like) = Zoom(best, small);
                Check(zoom < 1.03f && like > .85f, $"{q.ToString().ToUpperInvariant()} shows the same view as QUALITY (zoomed {zoom:0.00} times into {x:0.0}/{y:0.0}, alike {like:0.00})");
            }
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D12)
            {
                float scale = 0; var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (rp != null) { scale = rp.renderScale; rp.renderScale = .8f; } // what the phone's settings asset says
                cam.allowDynamicResolution = true; ScalableBufferManager.ResizeBuffers(.8f, .8f); for (int k = 0; k < 4; k++) yield return null;
                var small = Small(Shoot(cam)); Back(cam); Picture("03_preset_performance_build008");
                var (zoom, x, y, like) = Zoom(best, small);
                Say($"PERFORMANCE as Build 008 did it: zoomed {zoom:0.00} times into {x:0.0}/{y:0.0}, alike {like:0.00}, buffers at {ScalableBufferManager.widthScaleFactor:0.00}");
                ScalableBufferManager.ResizeBuffers(1f, 1f); cam.allowDynamicResolution = false; if (rp != null) rp.renderScale = scale;
            }
            d.enabled = true; d.RobotQuality = was; yield return Wait(.3f);
            yield return BackToMain(); Check(errors == before, $"no error while the presets change ({errors - before})");
        }

        void Back(Camera cam) { RenderTexture.active = null; cam.targetTexture = null; }

        const int Cols = 96, Rows = 44;
        /// <summary>The brightness of a picture in 96 x 44 squares.</summary>
        float[] Small(Color32[] px)
        {
            var sum = new float[Cols * Rows]; var n = new int[Cols * Rows];
            for (int y = 0; y < rt.height; y += 2)
                for (int x = 0; x < rt.width; x += 2)
                { int at = y * Rows / rt.height * Cols + x * Cols / rt.width; var c = px[y * rt.width + x]; sum[at] += .3f * c.r + .6f * c.g + .1f * c.b; n[at]++; }
            for (int k = 0; k < sum.Length; k++) sum[k] /= Mathf.Max(1, n[k]);
            return sum;
        }

        /// <summary>How far, and into which corner, one has to zoom into <paramref name="whole"/> to get <paramref name="now"/>; 1 when both show the same view.</summary>
        static (float zoom, float x, float y, float like) Zoom(float[] whole, float[] now)
        {
            var best = (zoom: 1f, x: 0f, y: 0f, like: -1f);
            for (float zoom = 1f; zoom < 2f; zoom += .02f)
                foreach (float ax in new[] { 0f, .5f, 1f })
                    foreach (float ay in new[] { 0f, .5f, 1f })
                    {
                        double a = 0, b = 0, aa = 0, bb = 0, ab = 0; int n = 0;
                        for (int y = 0; y < Rows; y++)
                            for (int x = 0; x < Cols; x++)
                            {
                                float u = ax * (Cols - 1) + (x - ax * (Cols - 1)) / zoom, v = ay * (Rows - 1) + (y - ay * (Rows - 1)) / zoom;
                                int u0 = Mathf.Min((int)u, Cols - 2), v0 = Mathf.Min((int)v, Rows - 2); float fu = u - u0, fv = v - v0;
                                float p = Mathf.Lerp(Mathf.Lerp(whole[v0 * Cols + u0], whole[v0 * Cols + u0 + 1], fu), Mathf.Lerp(whole[(v0 + 1) * Cols + u0], whole[(v0 + 1) * Cols + u0 + 1], fu), fv), q = now[y * Cols + x];
                                a += p; b += q; aa += p * p; bb += q * q; ab += p * q; n++;
                            }
                        float like = (float)((n * ab - a * b) / Math.Sqrt(Math.Max(1e-6, (n * aa - a * a) * (n * bb - b * b))));
                        if (like > best.like + .002f) best = (zoom, ax, ay, like);
                    }
            return best;
        }

        IEnumerator FightNight()
        {
            int before = errors;
            yield return Tap("FIGHT NIGHT"); yield return Until(() => h.RobotScreen == "select", 2f, "FIGHT NIGHT opens fighter select");
            yield return Tap("SHANE KENNY"); yield return Tap("JUSTUS"); yield return Wait(.5f); Picture("04_select");
            yield return TapAt(h.RobotSpot("start")); yield return ToTheBell("05_night", true);
            Picture("06_fight"); yield return Fight(16f); Picture("07_fight_later");
            if (d.RobotState == "Fight")
            {
                yield return Pause(); Picture("08_pause");
                for (int k = 0; k < 4; k++) yield return Tap("CONTROLS:");
                yield return Tap("RESUME"); yield return Until(() => d.RobotState == "Fight", 2f, "RESUME goes on with the fight");
                yield return Fight(5f);
            }
            for (int k = 0; k < 8 && d.RobotState == "Fight"; k++) { d.Sim.f[1].hp = Mathf.Min(d.Sim.f[1].hp, 2f); yield return Fight(6f); } // the other one is nearly out
            Check(d.RobotState != "Fight", $"the fight ends ({d.Sim.result?.method}, {d.Sim.f[1].hp:0} left)");
            yield return Wait(1.6f); if (d.RobotState == "PostFight") Picture("09_finish");
            yield return Until(() => d.RobotState == "Replay" || d.RobotState == "Results", 12f, "after the finish comes the replay");
            if (d.RobotState == "Replay") { yield return Wait(1.2f); Picture("10_replay"); }
            yield return Until(() => d.RobotState == "Results", 25f, "the replay ends by itself");
            // Build 014: "and the winner": the referee raises the winner's hand, then the results
            if (d.DebugInVerdict) { yield return Wait(1.6f); Picture("11_verdict"); }
            yield return Until(() => !d.DebugInVerdict && h.RobotScreen == "results", 8f, "the referee raises the winner's hand, then the results come up");
            yield return Wait(1f); Picture("11_results");
            // Build 014: the highlights of the fight, by touch
            Check(h.ResultReelShown, "HIGHLIGHTS is on the results after a fight to the finish");
            if (h.ResultReelShown)
            {
                yield return Tap("HIGHLIGHTS");
                yield return Until(() => d.RobotState == "Replay", 2f, "HIGHLIGHTS plays the best moments of the fight");
                yield return Wait(1.5f); Picture("11_highlights");
                yield return TapAt(new Vector2(Screen.width * .5f, Screen.height * .5f)); yield return Wait(1.2f); Picture("11_highlights_next");
                yield return Until(() => d.RobotState == "Results" && h.RobotScreen == "results", 35f, "the highlights end and the results come back");
                yield return Wait(.5f);
            }
            yield return TapAt(h.RobotSpot("a")); yield return ToTheBell("12_rematch", false);
            yield return Fight(4f); yield return BackToMain();
            SayFraming("a fight of your own"); Check(errors == before, $"no error in FIGHT NIGHT ({errors - before})");
        }

        IEnumerator TitleFight()
        {
            int before = errors;
            yield return Tap("TITLE FIGHT"); yield return Until(() => h.RobotScreen == "select", 2f, "TITLE FIGHT opens fighter select");
            yield return Tap("CLEPTO"); yield return Tap("BEN KENNY"); yield return TapAt(h.RobotSpot("start")); yield return ToTheBell("13_title", true);
            yield return Fight(4f);
            if (d.RobotState == "Fight")
            {
                d.Sim.clock = Mathf.Min(d.Sim.clock, .3f);
                yield return Until(() => d.Sim.phase == FightPhase.RoundBreak, 12f, "the bell ends the round"); yield return Wait(.5f); Picture("14_round_bell"); yield return Wait(.8f); Picture("14_round_break");
                Check(!h.TouchControlsVisible, "no touch buttons over the round break");
                yield return Wait(2.2f); Picture("15_round_stats");
                yield return Until(() => d.Sim.phase == FightPhase.Fighting && d.Sim.round >= 2, 25f, "the next round starts");
                yield return Wait(.5f); Check(h.TouchControlsVisible, "and the touch buttons are back"); Picture("15_round_two");
                yield return Fight(3f);
                d.Sim.round = d.Sim.config.rounds; d.Sim.clock = Mathf.Min(d.Sim.clock, .3f);
            }
            yield return Until(() => d.RobotState == "Results", 40f, "a title fight goes to the judges"); yield return Wait(1f); Picture("16_decision");
            yield return BackToMain();
            SayFraming("a title fight"); Check(errors == before, $"no error in TITLE FIGHT ({errors - before})");
        }

        IEnumerator Watching()
        {
            int before = errors;
            yield return Tap("WATCH"); yield return TapAt(h.RobotSpot("start")); yield return ToTheBell("17_watching", false);
            Check(!h.TouchControlsVisible, "no touch buttons over a fight to watch");
            for (int k = 0; k < 8 && d.RobotState == "Fight"; k++) { yield return Wait(6f); alive = Time.realtimeSinceStartup; Picture("18_watching_" + k); }
            for (int k = 0; k < 6 && d.RobotState == "Fight"; k++) { d.Sim.f[1].hp = Mathf.Min(d.Sim.f[1].hp, 2f); yield return Wait(7f); }
            yield return Until(() => d.RobotState == "Replay" || d.RobotState == "Results" || d.RobotState == "Fight", 14f, "the watched fight goes on to its end");
            if (d.RobotState == "Replay") { yield return Wait(.8f); yield return TapAt(new Vector2(Screen.width * .5f, Screen.height * .5f)); yield return Until(() => d.RobotState == "Results", 3f, "a tap skips the replay"); yield return Wait(.6f); }
            yield return BackToMain();
            SayFraming("watching CPU against CPU"); Check(errors == before, $"no error while watching ({errors - before})");
        }

        IEnumerator Training()
        {
            int before = errors;
            yield return Tap("TRAINING CAMP");
            for (int k = 0; k < 3; k++)
            {
                if (k > 0) { yield return TapAt(h.RobotSpot("rounds")); yield return Wait(.1f); }
                yield return TapAt(h.RobotSpot("start")); yield return ToTheBell("19_training_" + k, false);
                yield return Fight(7f); Picture("19_training_" + k);
                yield return Pause(); yield return Tap("FIGHTER SELECT"); yield return Wait(.2f);
            }
            yield return BackToMain();
            SayFraming("training"); Check(errors == before, $"no error in TRAINING CAMP ({errors - before})");
        }

        IEnumerator Career()
        {
            int before = errors;
            yield return Tap("CAREER"); yield return Until(() => h.RobotScreen == "career", 4f, "CAREER opens"); yield return Wait(.8f);
            if (h.RobotRow("NEW CAREER", 0, out _)) yield return Row("NEW CAREER");
            yield return Wait(.8f); Picture("20_create");
            // a thumb over the list, the way one scrolls on a phone
            string shown = h.RobotButtons(); Vector2 low = h.DebugCareerRowAt(6); int thumb = ++finger; float row = 50f * Screen.height / 760f;
            Put(thumb, TouchPhase.Began, low); yield return null;
            for (int s = 1; s <= 14; s++) { Put(thumb, TouchPhase.Moved, low + new Vector2(s * .5f, s * row * .25f)); yield return null; if (s == 9) Picture("20_create_swipe"); }
            Put(thumb, TouchPhase.Ended, low + new Vector2(7f, 14 * row * .25f)); yield return null; yield return null; yield return Wait(1.2f);
            Check(h.CareerFirstRow >= 3 && h.RobotButtons() != shown && h.RobotScreen == "career", $"a swipe scrolls the list ({h.CareerFirstRow} rows; {h.RobotButtons()})"); Picture("20_create_swiped");
            yield return Row("RANDOM NAME"); yield return Row("BODY", 1); yield return Wait(.3f); yield return Row("DIVISION", 1); yield return Row("STYLE", 1);
            for (int k = 0; k < 10; k++) { yield return Row("HAIR$", 1); yield return Wait(.25f); if (k == 4 || k == 8) Picture("21_hair_" + k); }
            yield return Row("HAIR COLOR", 1); yield return Row("HAIR COLOR", 1);
            for (int k = 0; k < 3; k++) { yield return Row("SHORTS$", 1); yield return Row("SHORTS STYLE", 1); yield return Wait(.3f); }
            yield return Wait(.6f); Picture("22_shorts");
            yield return Row("NEXT"); yield return Wait(.5f);
            for (int k = 0; k < 8; k++) { yield return Row("PUNCHING", 1); yield return Row("CARDIO", 1); }
            Picture("23_skills");
            yield return Row("START CAREER"); yield return Wait(1.5f); Say("career: " + d.RobotCareer + ": " + h.RobotButtons());
            Check(File.Exists(CareerEngine.SavePathOverride), "the career is saved"); Check(File.Exists(CareerEngine.PortraitPath), "the new fighter has a photo");
            Picture("24_hub");
            for (int k = 0; k < 4 && !h.RobotRow("TRAIN", 0, out _); k++) { if (h.RobotRow("CONTINUE", 0, out _)) yield return Row("CONTINUE"); yield return Wait(.3f); }
            Picture("24_week");
            yield return Row("TRAIN"); yield return Wait(.2f); yield return Row("BOXING PADS"); yield return Wait(.2f);
            if (h.RobotRow("PLAY THE DRILL", 0, out _))
            {
                yield return Row("PLAY THE DRILL"); yield return Until(() => d.RobotState == "Fight", 14f, "the drill starts"); yield return Fight(9f); Picture("25_drill");
                yield return Until(() => h.RobotScreen == "career", 60f, "the drill ends by itself and goes back to the career");
            }
            // on to the first fight, whatever the story brings
            bool fought = false;
            for (int k = 0; k < 60 && !fought; k++)
            {
                yield return Wait(.15f); alive = Time.realtimeSinceStartup;
                if (h.RobotRow("PLAY THE FIGHT", 0, out _))
                {
                    yield return Row("PLAY THE FIGHT"); yield return ToTheBell("26_career", true); Picture("27_career_fight"); yield return Fight(8f);
                    for (int s = 0; s < 8 && d.RobotState == "Fight"; s++) { d.Sim.f[1].hp = Mathf.Min(d.Sim.f[1].hp, 2f); yield return Fight(6f); }
                    yield return Until(() => d.RobotState == "Results", 45f, "the career fight ends with its results"); yield return Wait(1f); Picture("28_career_results");
                    yield return TapAt(h.RobotSpot("a")); yield return Until(() => h.RobotScreen == "career", 5f, "and goes back to the career"); yield return Wait(.5f); Picture("29_report"); fought = true;
                }
                else if (h.RobotRow("FIGHT NIGHT", 0, out _)) yield return Row("FIGHT NIGHT");
                else if (h.RobotRow("SHOW RESPECT", 0, out _)) yield return Row("SHOW RESPECT"); // Build 013: a big fight's press conference
                else if (h.RobotRow("CONTINUE", 0, out _)) yield return Row("CONTINUE");
                else if (h.RobotRow("SIM CAMP", 0, out _)) yield return Row("SIM CAMP");
                else if (h.RobotRow("QUICK SESSION", 0, out _)) yield return Row("QUICK SESSION");
                else if (h.RobotRow("BACK", 0, out _)) yield return Row("BACK");
                else { var first = h.RobotButtons().Split(new[] { " | " }, StringSplitOptions.None)[0]; Say("story: " + h.RobotButtons()); yield return Row(first); }
            }
            Check(fought, "the robot reaches and fights its first career fight");
            for (int k = 0; k < 12 && !h.RobotRow("SAVE & EXIT", 0, out _) && !h.RobotRow("TRAIN", 0, out _); k++)
            {
                if (h.RobotRow("CONTINUE", 0, out _)) yield return Row("CONTINUE");
                else { var first = h.RobotButtons().Split(new[] { " | " }, StringSplitOptions.None)[0]; yield return Row(first); }
                yield return Wait(.2f);
            }
            foreach (var page in new[] { "SKILL POINTS", "NEXT FIGHT", "FIGHT HOUSE", "REGIONAL CIRCUIT", "RANKINGS", "NEWS FEED", "TRAIN", "FACE" })
            {
                for (int k = 0; k < 3 && !h.RobotRow(page, 0, out _) && h.RobotFind("MORE", out var more); k++) { yield return TapAt(more); yield return Wait(.1f); }
                if (!h.RobotRow(page, 0, out _)) continue;
                yield return Row(page); yield return Wait(.3f);
                if (page == "TRAIN" && !d.RobotCareer.StartsWith("Train ")) continue; // no sessions left this week
                Picture("29_" + page.ToLowerInvariant().Replace(" ", "_"));
                if (page == "SKILL POINTS" && h.RobotRow("CARDIO", 1, out _)) yield return Row("CARDIO", 1);
                if (page == "TRAIN") // Build 013: MOVES on the first page, a move, and a quick lesson in one the fighter can learn this week
                {
                    Check(h.RobotRow("MOVES", 0, out _), "MOVES is on the first page of TRAIN (" + h.RobotButtons() + ")");
                    yield return Row("MOVES"); yield return Wait(.3f); Picture("29_moves");
                    int learn = -1; string why = "";
                    for (int i = 0; i < MoveBook.Count && learn < 0; i++) if (d.DebugCareer.CanLearn(i, out var no)) learn = i; else if (i == 0) why = no;
                    yield return Row(learn >= 0 ? MoveBook.All[learn].name : MoveBook.All[0].name); yield return Wait(.3f); Picture("29_moves_lesson");
                    if (learn >= 0)
                    {
                        var cr = d.DebugCareer; string name = MoveBook.All[learn].name; float xp = cr.S.moveXp[learn]; int lv = cr.MoveLevel(learn);
                        yield return Row("QUICK LESSON"); yield return Wait(.4f);
                        bool better = cr.MoveLevel(learn) > lv || cr.S.moveXp[learn] > xp; // a level up starts the next level's XP at 0
                        Check(d.RobotCareer.StartsWith("Moves ") && better, $"a quick lesson in the {name} goes back to MOVES with it better (LV {lv} {xp:0} XP to LV {cr.MoveLevel(learn)} {cr.S.moveXp[learn]:0} XP; {d.RobotCareer})");
                    }
                    else Say("no lesson this week: " + why);
                    for (int k = 0; k < 3 && !d.RobotCareer.StartsWith("Train "); k++) { yield return Row("BACK"); yield return Wait(.2f); } // the lesson page and MOVES, back to TRAIN
                }
                if ((page == "FIGHT HOUSE" || page == "REGIONAL CIRCUIT" || page == "RANKINGS") && h.RobotRow("RECORD BOOK", 0, out _))
                {
                    yield return Row("RECORD BOOK"); yield return Wait(.3f); Picture("29_record_book");
                    yield return Row("BACK"); yield return Wait(.2f); // to the standings
                }
                if (page == "FACE") { yield return Wait(1.2f); Picture("29_face_stage"); }
                yield return Row("BACK"); yield return Wait(.2f);
            }
            yield return Row("CHANGE LOOK"); yield return Wait(.6f); yield return Row("HAIR$", 1); yield return Row("HAIR$", 1); yield return Wait(.4f); Picture("30_change_look"); yield return Row("SAVE THIS LOOK"); yield return Wait(1f);
            Picture("31_hub_later"); yield return Row("SAVE & EXIT"); yield return Until(() => h.RobotScreen == "main", 4f, "SAVE & EXIT goes to the start screen");
            yield return Tap("CAREER"); yield return Wait(.6f); Check(h.RobotRow("CONTINUE", 0, out _), "the saved career can be continued"); yield return Row("CONTINUE"); yield return Wait(.5f); yield return Row("SAVE & EXIT"); yield return Wait(.4f);
            SayFraming("career"); Check(errors == before, $"no error in the career ({errors - before})");
        }

        /// <summary>Build 008: a submission both ways, by touch. Clepto mounts TP, SUB starts the armbar, and the robot cranks it by tapping
        /// whenever the needle is on the gold, to the tap and the results; then TP catches Clepto in a rear-naked choke from the back and
        /// the robot peels its way out and fights on.</summary>
        IEnumerator Submissions()
        {
            int before = errors;
            yield return Tap("FIGHT NIGHT"); yield return Until(() => h.RobotScreen == "select", 2f, "FIGHT NIGHT opens fighter select");
            yield return Tap("CLEPTO"); yield return Tap("TP"); yield return TapAt(h.RobotSpot("start")); yield return ToTheBell("34_sub", false);
            var sim = d.Sim;
            sim.DebugStartTakedown(0); yield return Wait(.6f);
            sim.DebugPosition(GroundPosition.Mount); yield return Wait(.8f); Picture("34_sub_mount");
            // Build 012: the CPU fights the grip at random, so even a crank with every tap on the gold is fought off now and then (back to the
            // mount); then SUB again, as a player would, up to three times
            GripGauge crank = null; int tries = 0, taps = 0, good = 0;
            while (tries < 3 && sim.result == null && d.RobotState == "Fight" && sim.hold == null)
            {
                tries++;
                if (tries > 1)
                {
                    // the escape leaves Clepto in the mount; whatever TP did since, put them back there
                    if (sim.ground == null) { sim.DebugStartTakedown(0); yield return Wait(.6f); }
                    if (sim.ground == null || sim.ground.top != 0) break;
                    sim.DebugPosition(GroundPosition.Mount); yield return Wait(.6f);
                }
                sim.f[0].subCooldown = 0f; sim.f[0].stamina = 100f;
                for (int k = 0; k < 4 && sim.hold == null && d.RobotState == "Fight"; k++) { yield return TapAt(h.RobotSpot("kick")); yield return Wait(.6f); }
                if (tries == 1) Check(sim.hold != null && sim.hold.attacker == 0 && sim.hold.hold == SubHold.Armbar, $"SUB from mount starts Clepto's armbar ({sim.hold?.hold}, {sim.ground?.position})");
                if (sim.hold == null) break;
                crank = sim.hold.gauge[0];
                yield return Grip(() => sim.hold != null ? sim.hold.gauge[0] : null, 14f);
                taps += crank.taps; good += crank.good;
                if (sim.result != null || sim.hold != null && sim.hold.tapAt >= 0f) break; // he taps
                if (tries < 3) Say($"he fought the armbar off ({crank.good} of the robot's {crank.taps} taps on the gold): SUB again");
                yield return Wait(.6f);
            }
            if (crank != null)
            {
                Picture("35_sub_tap");
                yield return Until(() => sim.result != null, 6f, "the tap ends the fight");
                Check(sim.result != null && sim.result.method == FightMethod.Submission && sim.result.winner == 0,
                    $"the robot cranks the armbar to the tap by touch ({taps} taps, {good} on the gold, {tries} {(tries == 1 ? "try" : "tries")}; {sim.result?.method} {sim.result?.detail})");
                yield return Wait(1.2f); if (d.RobotState == "PostFight") Picture("35_sub_finish");
                yield return Until(() => d.RobotState == "Replay" || d.RobotState == "Results", 12f, "after the tap comes the replay");
                if (d.RobotState == "Replay") { yield return Wait(1.5f); Picture("35_sub_replay"); }
                yield return Until(() => d.RobotState == "Results", 25f, "the tap-out replay ends by itself"); yield return Wait(1f); Picture("36_sub_results");
            }
            yield return BackToMain();

            // Build 012: TP fights the grip at random too, so even every tap on the gold loses the choke now and then (the fight is over):
            // then again from a new fight, up to three times
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                yield return Tap("FIGHT NIGHT"); yield return TapAt(h.RobotSpot("start")); yield return ToTheBell("37_sub_defend", false);
                sim = d.Sim;
                // the way a fight gets there: TP takes him down and mounts, he turns away, TP takes the back and chokes (started from the bell
                // with DebugStartHold, both fighters jumped from their corners into the hold)
                sim.DebugStartTakedown(1); yield return Wait(.6f);
                sim.DebugPosition(GroundPosition.Mount); yield return Wait(.8f);
                sim.DebugTurnAway(); yield return Wait(.4f);
                sim.DebugPosition(GroundPosition.Back); yield return Wait(1.2f);
                sim.DebugHoldHere(1, SubHold.RearNaked); yield return Wait(.3f);
                if (attempt == 1) { Picture("37_sub_choked"); Check(sim.hold != null && sim.hold.attacker == 1, $"TP has Clepto's back in a rear-naked choke ({sim.hold?.hold})"); }
                if (sim.hold == null) break;
                var peel = sim.hold.gauge[0];
                yield return Grip(() => sim.hold != null ? sim.hold.gauge[0] : null, 14f);
                bool free = sim.result == null && d.RobotState == "Fight";
                if (!free && attempt < 3 && sim.result != null && sim.result.winner == 1 && sim.result.method == FightMethod.Submission)
                {
                    Say($"TP won the grip battle ({peel.good} of the robot's {peel.taps} taps on the gold): again from a new fight");
                    yield return BackToMain(); continue;
                }
                Check(free, $"the robot peels out of the choke by touch and fights on ({peel.taps} taps, {peel.good} on the gold, {attempt} {(attempt == 1 ? "try" : "tries")}; {sim.result?.method})");
                if (free) { yield return Wait(1f); Picture("38_sub_escaped"); yield return Fight(4f); }
                break;
            }
            yield return BackToMain();
            Check(errors == before, $"no error in the submissions ({errors - before})");
        }

        /// <summary>Build 009: the submission class by touch: the robot knows nothing about submissions and taps whatever beats in gold.</summary>
        IEnumerator Class()
        {
            int before = errors;
            yield return Tap("TRAINING CAMP"); yield return Until(() => h.RobotScreen == "select", 2f, "TRAINING CAMP opens fighter select");
            for (int k = 0; k < 4 && !h.RobotFind("DRILL: SUBMISSIONS", out _); k++) { yield return TapAt(h.RobotSpot("rounds")); yield return Wait(.15f); }
            Check(h.RobotFind("DRILL: SUBMISSIONS", out _), "the submission class is one of the drills"); Picture("33_class_select");
            yield return TapAt(h.RobotSpot("start")); yield return ToTheBell("33_class", false);
            var steps = new List<string>(); float from = Time.realtimeSinceStartup;
            while (d.RobotState == "Fight" && d.Sim.lesson != null && !d.Sim.lesson.Done && Time.realtimeSinceStartup - from < 180f) // Build 012: seven holds
            {
                alive = Time.realtimeSinceStartup;
                if (d.Sim.hold != null) { yield return Grip(() => d.Sim.hold != null ? d.Sim.hold.gauge[0] : null, 20f); yield return null; continue; }
                var (kick, grab, level) = h.DebugBeats; string due = kick > .9f ? "kick" : grab > .9f ? "grab" : level > .9f ? "level" : "";
                if (due.Length == 0) { yield return null; continue; }
                string cue = d.Sim.Cue(h.LevelLatched).ToString();
                if (!steps.Contains(cue)) { steps.Add(cue); yield return Wait(.4f); Picture($"33_class_{steps.Count}_{cue}"); yield return Wait(.2f); }
                yield return TapAt(h.RobotSpot(due)); yield return Wait(.4f);
            }
            float took = Time.realtimeSinceStartup - from;
            Check(d.Sim.lesson != null && d.Sim.lesson.Done, $"tapping what beats in gold gets the robot through the class: {d.Sim.lesson?.at} of {SubLesson.Order.Length} holds in {took:0} s ({string.Join(" ", steps)})");
            yield return Wait(1f); Picture("33_class_done"); yield return Fight(5f);
            yield return BackToMain(); Check(errors == before, $"no error in the submission class ({errors - before})");
        }

        /// <summary>The grip battle by touch: a tap whenever the needle will be on the middle of the gold when the tap lands (two ticks on).</summary>
        IEnumerator Grip(Func<GripGauge> gauge, float most)
        {
            float until = Time.realtimeSinceStartup + most; bool shot = false;
            while (Time.realtimeSinceStartup < until && d.RobotState == "Fight")
            {
                var g = gauge();
                if (g == null) yield break;
                if (!shot && g.taps >= 2) { shot = true; Picture("34_sub_grip_" + (d.Sim.hold.attacker == 0 ? "crank" : "peel")); }
                float ahead = g.needle + g.dir * g.speed * FightSim.Dt * 2f;
                if (g.lockout <= 0f && Mathf.Abs(ahead - g.gold) < g.width * .3f) yield return TapAt(h.RobotSpot("jab"), .03f);
                else yield return null;
            }
        }

        /// <summary>A player who taps everything, in any order: nothing may break.</summary>
        IEnumerator Monkey(float seconds)
        {
            int before = errors, taps = 0; float from = Time.realtimeSinceStartup; var last = new Queue<string>(); var been = new HashSet<string>(); bool told = false;
            void Note(string s) { last.Enqueue(s); while (last.Count > 14) last.Dequeue(); taps++; }
            while (Time.realtimeSinceStartup - from < seconds)
            {
                alive = Time.realtimeSinceStartup; been.Add(d.RobotState + "/" + h.RobotScreen);
                if (errors > before && !told) { told = true; Say("the last taps before the error: " + string.Join(", ", last)); }
                int roll = dice.Next(100);
                if (d.RobotState == "Fight" && h.RobotScreen == "fight")
                {
                    if (roll < 6) { Note("pause"); yield return TapAt(h.RobotSpot("pause")); }
                    else if (roll < 12 && d.Sim != null) { d.Sim.f[1].hp = Mathf.Min(d.Sim.f[1].hp, 3f); Note("nearly out"); }
                    else if (roll < 16 && d.Sim != null) { d.Sim.clock = Mathf.Min(d.Sim.clock, .4f); Note("bell"); }
                    else { string[] all = { "jab", "cross", "hook", "upper", "kick", "low", "slip", "block", "grab", "level" }; var move = all[dice.Next(all.Length)]; Note(move); yield return TapAt(h.RobotSpot(move), dice.Next(4) == 0 ? .6f : .04f); }
                }
                else if (roll < 12 && h.RobotScreen == "career")
                {
                    Vector2 from2 = h.DebugCareerRowAt(dice.Next(9)); float way = (float)(dice.NextDouble() * 2 - 1) * 40f; int id = ++finger; Note($"swipe {way * 8:0}");
                    Put(id, TouchPhase.Began, from2); yield return null;
                    for (int s = 1; s <= 8; s++) { Put(id, TouchPhase.Moved, from2 + new Vector2(0, way * s)); yield return null; }
                    Put(id, TouchPhase.Ended, from2 + new Vector2(0, way * 8)); yield return null;
                }
                else if (roll < 70 && h.RobotAny(dice, out var words, out var at)) { Note("[" + words + "]"); yield return TapAt(at, .04f); }
                else { var spot = new Vector2((float)dice.NextDouble() * Screen.width, (float)dice.NextDouble() * Screen.height); Note($"({spot.x:0} {spot.y:0})"); yield return TapAt(spot, .04f); }
                yield return Wait(.05f + (float)dice.NextDouble() * .25f);
            }
            Say("the player who tries everything has been to: " + string.Join(", ", been.OrderBy(b => b)));
            Check(errors == before, $"{taps} taps on everything, in any order: no error ({errors - before})"); Picture("33_after_all_those_taps");
        }

        /// <summary>The same short fight five times: what the game makes for it has to go away again, or a phone runs out of memory.</summary>
        IEnumerator Again()
        {
            int[] first = null, last = null; string list = "";
            for (int k = 0; k < 6; k++)
            {
                yield return Tap("FIGHT NIGHT"); if (k == 0) { yield return Tap("TP"); yield return Tap("CLEPTO"); }
                yield return TapAt(h.RobotSpot("start")); yield return ToTheBell("32_again_round_" + k, false); yield return Fight(3f); yield return BackToMain();
                yield return Resources.UnloadUnusedAssets(); yield return null;
                var now = Count(); list += (k > 0 ? "; " : "") + string.Join("/", now); if (k == 1) first = now; last = now;
            }
            Say("textures/render textures/meshes/materials/objects/managed MB after each fight: " + list);
            Check(last[0] - first[0] <= 4 && last[1] - first[1] <= 4 && last[2] - first[2] <= 8 && last[3] - first[3] <= 8 && last[4] - first[4] <= 20, "five more fights leave nothing behind");
        }
    }
}
