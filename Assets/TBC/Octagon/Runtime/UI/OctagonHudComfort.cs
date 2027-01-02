using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 019: TEXT: LARGE in SOUND &amp; COMFORT. The lines a player has to read (the help line, the pause help and MOVES pages, the
    /// training and round-break text, the hold card, the status under a name, the results) get a quarter bigger. Each may shrink back
    /// towards its old size where the bigger one does not fit its box, so nothing runs off a plate. Names, the clock and the buttons keep
    /// their sizes: the layout was measured round them.
    /// </summary>
    public sealed partial class OctagonHud
    {
        public const float LargeTextScale = 1.25f;
        Text coachBody; // Build 019: the corner coach's tip (OctagonHudCoach)
        readonly Dictionary<Text, (int size, bool fit, int min, int max)> readable = new Dictionary<Text, (int, bool, int, int)>();

        IEnumerable<Text> ReadableTexts()
        {
            yield return pauseHelp; yield return trainingT; yield return breakBody; yield return resultStats; yield return resultCards;
            yield return statusT[0]; yield return statusT[1]; yield return holdTitle; yield return holdRole;
            if (coachBody != null) yield return coachBody;
        }

        /// <summary>After TEXT changes in Settings, and once at start.</summary>
        public void ApplyTextSize()
        {
            foreach (var t in ReadableTexts())
            {
                if (t == null) continue;
                if (!readable.TryGetValue(t, out var b)) readable[t] = b = (t.fontSize, t.resizeTextForBestFit, t.resizeTextMinSize, t.resizeTextMaxSize);
                if (!Comfort.LargeText)
                {
                    t.fontSize = b.size; t.resizeTextForBestFit = b.fit; t.resizeTextMinSize = b.min; t.resizeTextMaxSize = b.max;
                    continue;
                }
                int max = Mathf.RoundToInt((b.fit ? b.max : b.size) * LargeTextScale);
                int min = b.fit ? Mathf.RoundToInt(b.min * LargeTextScale) : b.size;
                t.fontSize = max;
                t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Min(min, max); t.resizeTextMaxSize = max;
            }
            promptKey = -1; // the help line is sized again on the next frame
        }

        /// <summary>Tests: the size a readable line is drawn at, or would be at most with best fit.</summary>
        public int DebugReadableSize(int k)
        {
            int i = 0;
            foreach (var t in ReadableTexts()) { if (i++ == k) return t.resizeTextForBestFit ? t.resizeTextMaxSize : t.fontSize; }
            return -1;
        }

        // ------------------------------------------------------------ Build 019: the danger edge
        RawImage dangerEdge; // the texture straight, no sprite
        float dangerTarget, dangerNow, dangerGlow;

        /// <summary>A soft red glow round the edge of the screen, drawn behind everything else of the fight HUD. Made once, at the first call.</summary>
        void BuildDangerEdge()
        {
            const int W = 96, H = 54;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Octagon danger edge" };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = Mathf.Abs(x / (W - 1f) * 2f - 1f), v = Mathf.Abs(y / (H - 1f) * 2f - 1f);
                    float d = Mathf.Max(Mathf.Pow(u, 3.2f), Mathf.Pow(v, 2.6f)); // the sides and the top and bottom, the middle clear
                    px[y * W + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.SmoothStep(0f, 1f, d)));
                }
            tex.SetPixels32(px); tex.Apply(false, false); // kept readable (20 KB) for the danger lab
            var ert = R(fightRoot.transform as RectTransform, "Danger edge", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dangerEdge = ert.gameObject.AddComponent<RawImage>();
            dangerEdge.texture = tex; dangerEdge.color = new Color(.85f, .05f, .04f, 0f);
            FitDangerEdge();
            dangerEdge.rectTransform.SetAsFirstSibling();
            dangerEdge.raycastTarget = false;
        }

        /// <summary>Every frame of the fight: 0 = safe, else how close to being finished (0.35 .. 1).</summary>
        public void Danger(float level) { if (dangerEdge == null) BuildDangerEdge(); dangerTarget = Mathf.Clamp01(level); }
        /// <summary>On each heartbeat: the edge glows with it.</summary>
        public void DangerBeat() => dangerGlow = 1f;
        public float DangerNow => dangerNow;
        /// <summary>Tests: the edge's drawn alpha at a point of its picture (0..1 across), its size on the canvas and its colour.</summary>
        public string DebugDangerEdge()
        {
            if (dangerEdge == null) return "none";
            var t = (Texture2D)dangerEdge.texture; var r = dangerEdge.rectTransform.rect;
            return $"centre {t.GetPixelBilinear(.5f, .5f).a:0.00} side {t.GetPixelBilinear(.98f, .5f).a:0.00} top {t.GetPixelBilinear(.5f, .98f).a:0.00}, rect {r.width:0}x{r.height:0}, colour a {dangerEdge.color.a:0.00}, material {dangerEdge.materialForRendering?.name}";
        }

        /// <summary>From the safe area out to the edge of the glass, past a notch and the home bar, whatever the phone (the rim is where the red is).</summary>
        void FitDangerEdge()
        {
            float side = NotchWidth + 12f, low = HomeBar + 12f;
            Stretch(dangerEdge.rectTransform, -side, -12f, -side, -low);
        }

        void UpdateDangerEdge(float dt)
        {
            if (dangerEdge == null) return;
            if (dangerEdge.enabled) FitDangerEdge();
            dangerNow = Mathf.MoveTowards(dangerNow, dangerTarget, dt * (dangerTarget > dangerNow ? 3f : 1.2f));
            dangerGlow = Mathf.MoveTowards(dangerGlow, 0f, dt * 3.5f);
            // FLASHES: REDUCED keeps the glow steady (no pulse); at most one pulse a beat, never faster than 1.4 a second
            float pulse = Comfort.ReduceFlashes ? .5f : dangerGlow;
            float a = dangerNow * (.34f + .30f * pulse);
            var c = dangerEdge.color; c.a = a; dangerEdge.color = c;
            dangerEdge.enabled = a > .003f;
        }
    }
}
