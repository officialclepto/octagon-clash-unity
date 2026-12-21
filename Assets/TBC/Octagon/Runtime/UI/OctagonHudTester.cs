using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 008: the tester overlay, for playing the build on a phone and saying what went wrong. Hidden: tap the build line at the
    /// bottom right of the main menu five times (F1 on a keyboard), and the same again hides it. It shows the frame rate with a graph of
    /// the last two seconds of frames (green is a 60 Hz frame, yellow a 30 Hz one, red slower), the memory in use, the screen and the
    /// quality, what the fight is doing (positions, a hold's bars, the CPU's plan), and the last warnings and errors the game logged.
    /// Written here rather than taken from a debug package: it is a few hundred lines and adds nothing to the build when it is off.
    /// </summary>
    public sealed partial class OctagonHud
    {
        RectTransform testerRoot;
        Text testerT;
        RawImage testerGraph;
        Texture2D testerTex;
        Color32[] testerPx;
        const int GraphW = 120, GraphH = 34;
        readonly float[] frameMs = new float[GraphW];
        int frameAt, framesSeen;
        float testerTextIn;
        readonly List<string> testerLog = new List<string>();
        readonly StringBuilder testerSb = new StringBuilder(512);
        bool logHooked;

        public bool TesterOn => testerRoot != null && testerRoot.gameObject.activeSelf;
        public string DebugTesterText => testerT != null ? testerT.text : "";

        public void ShowTester(bool on)
        {
            if (on && testerRoot == null) BuildTester();
            if (testerRoot != null) testerRoot.gameObject.SetActive(on);
            if (on != logHooked)
            {
                if (on) Application.logMessageReceived += OnTesterLog; else Application.logMessageReceived -= OnTesterLog;
                logHooked = on;
            }
            testerTextIn = 0f;
        }

        void BuildTester()
        {
            testerRoot = Anchored(safe, "Tester overlay", new Vector2(0, 1), new Vector2(300, -250), new Vector2(560, 300));
            var bg = Img(testerRoot, "Bg", new Color(0f, 0f, 0f, .62f), rounded);
            bg.type = Image.Type.Sliced;
            testerT = Label(testerRoot, "", 15, TextAnchor.UpperLeft, new Color(.78f, 1f, .78f, .95f), FontStyle.Normal);
            Stretch(testerT.rectTransform, 12, 50, 12, 8);
            testerTex = new Texture2D(GraphW, GraphH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Tester frame graph" };
            testerPx = new Color32[GraphW * GraphH];
            var g = R(testerRoot, "Frame graph", new Vector2(0, 1), new Vector2(1, 1), new Vector2(12, -46), new Vector2(-12, -8));
            testerGraph = g.gameObject.AddComponent<RawImage>();
            testerGraph.texture = testerTex; testerGraph.raycastTarget = false;
        }

        void OnTesterLog(string message, string stack, LogType type)
        {
            if (type == LogType.Log) return;
            string line = (type == LogType.Warning ? "! " : "!! ") + (message.Length > 96 ? message.Substring(0, 96) + "…" : message).Replace('\n', ' ');
            if (testerLog.Count > 0 && testerLog[testerLog.Count - 1] == line) return; // the same again, every frame
            testerLog.Add(line);
            if (testerLog.Count > 4) testerLog.RemoveAt(0);
        }

        /// <summary>Every frame while it is shown: the frame just drawn, and what the game is doing (read four times a second).</summary>
        public void UpdateTester(float unscaledDt, string buildLabel, Func<string> status)
        {
            if (!TesterOn) return;
            frameMs[frameAt] = unscaledDt * 1000f; frameAt = (frameAt + 1) % GraphW; framesSeen++;
            if (framesSeen % 3 == 0) DrawFrameGraph();
            testerTextIn -= unscaledDt;
            if (testerTextIn > 0f) return;
            testerTextIn = .25f;
            int n = Mathf.Min(framesSeen, GraphW);
            float sum = 0f, worst = 0f;
            for (int i = 0; i < n; i++) { sum += frameMs[i]; worst = Mathf.Max(worst, frameMs[i]); }
            float avg = n > 0 ? sum / n : 0f;
            long used = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(), reserved = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
            var sb = testerSb; sb.Clear();
            sb.Append("TESTER · ").Append(buildLabel).Append('\n');
            sb.Append(avg > 0f ? 1000f / avg : 0f, 0).Append(" FPS · ").Append(avg, 1).Append(" ms, worst ").Append(worst, 1).Append(" ms (2 s)\n");
            sb.Append("memory ").Append(used >> 20).Append(" MB in use of ").Append(reserved >> 20).Append(" · scripts ").Append(GC.GetTotalMemory(false) >> 20).Append(" MB\n");
            sb.Append(UnityEngine.Screen.width).Append('×').Append(UnityEngine.Screen.height).Append(" · ").Append(QualitySettings.names[QualitySettings.GetQualityLevel()])
              .Append(" · ").Append(SystemInfo.deviceModel).Append('\n');
            string s = status?.Invoke();
            if (!string.IsNullOrEmpty(s)) sb.Append(s).Append('\n');
            foreach (var l in testerLog) sb.Append(l).Append('\n');
            testerT.text = sb.ToString();
            testerRoot.SetAsLastSibling(); // over every screen, those made later included
        }

        void DrawFrameGraph()
        {
            var clear = new Color32(0, 0, 0, 0);
            for (int i = 0; i < testerPx.Length; i++) testerPx[i] = clear;
            int line60 = Mathf.RoundToInt(16.7f / 50f * (GraphH - 1)), line30 = Mathf.RoundToInt(33.3f / 50f * (GraphH - 1));
            for (int x = 0; x < GraphW; x++)
            {
                testerPx[line60 * GraphW + x] = new Color32(255, 255, 255, 60);
                testerPx[line30 * GraphW + x] = new Color32(255, 255, 255, 40);
                float ms = frameMs[(frameAt + x) % GraphW]; // oldest on the left
                if (ms <= 0f) continue;
                int h = Mathf.Clamp(Mathf.RoundToInt(ms / 50f * (GraphH - 1)), 1, GraphH - 1);
                var c = ms <= 17.5f ? new Color32(90, 230, 110, 230) : ms <= 34f ? new Color32(250, 210, 70, 235) : new Color32(255, 80, 70, 245);
                for (int y = 0; y < h; y++) testerPx[y * GraphW + x] = c;
            }
            testerTex.SetPixels32(testerPx);
            testerTex.Apply(false);
        }
    }

    static class TesterText
    {
        /// <summary>A float with a fixed number of decimals, without a format string's garbage.</summary>
        public static StringBuilder Append(this StringBuilder sb, float v, int decimals)
        {
            if (decimals <= 0) return sb.Append(Mathf.RoundToInt(v));
            int scale = decimals == 1 ? 10 : 100, x = Mathf.RoundToInt(Mathf.Abs(v) * scale);
            if (v < 0) sb.Append('-');
            sb.Append(x / scale).Append('.');
            int frac = x % scale;
            if (decimals == 2 && frac < 10) sb.Append('0');
            return sb.Append(frac);
        }
    }
}
