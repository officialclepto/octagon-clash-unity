using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 006: fight-button art drawn in code (no downloaded assets). Each button is a stack of layers: a soft glow that shows
    /// while it is held, a glass face tinted by the move family, a gloss and bevel overlay, a thin accent ring, then the owner's
    /// line icon and the label. Families are colour-coded so the cluster reads at a glance: punches red, kicks amber, defence
    /// blue, grappling green.
    /// </summary>
    public sealed partial class OctagonHud
    {
        enum MoveFamily { Punch, Kick, Defence, Grapple }

        Sprite artFace, artGloss, artRing, artGlow;

        static Color FamilyColor(MoveFamily f)
        {
            switch (f)
            {
                case MoveFamily.Punch: return new Color(1f, .27f, .22f);
                case MoveFamily.Kick: return new Color(1f, .62f, .16f);
                case MoveFamily.Defence: return new Color(.24f, .70f, 1f);
                default: return new Color(.36f, .90f, .52f);
            }
        }

        void StyleTouchButtons()
        {
            Style(bBlock, MoveFamily.Defence); Style(bSlip, MoveFamily.Defence);
            Style(bJab, MoveFamily.Punch); Style(bCross, MoveFamily.Punch); Style(bHook, MoveFamily.Punch); Style(bUpper, MoveFamily.Punch);
            Style(bKick, MoveFamily.Kick); Style(bLow, MoveFamily.Kick);
            Style(bGrab, MoveFamily.Grapple); Style(bLevel, MoveFamily.Grapple);
            // same owner icon, told apart: the cross throws from the other side, the low kick points down
            FlipIcon(bCross, -1, 0); FlipIcon(bLow, 1, -28);
        }

        void Style(Btn b, MoveFamily family)
        {
            if (b == null) return;
            if (artFace == null) BuildArt();
            Color c = FamilyColor(family);
            b.idle = Color.Lerp(new Color(.045f, .05f, .065f), c, .26f); b.idle.a = .92f;
            b.active = Color.Lerp(c, Color.white, .12f); b.active.a = 1f;
            b.bg.sprite = artFace; b.bg.type = Image.Type.Simple; b.bg.color = b.idle;

            var glow = Img(b.rt, "Glow", Color.clear, artGlow);
            Stretch(glow.rectTransform, -b.rt.sizeDelta.x * .32f, -b.rt.sizeDelta.y * .32f, -b.rt.sizeDelta.x * .32f, -b.rt.sizeDelta.y * .32f);
            glow.transform.SetAsFirstSibling();
            b.glow = glow; b.glowColor = new Color(c.r, c.g, c.b, .85f);

            var gloss = Img(b.rt, "Gloss", Color.white, artGloss);
            gloss.transform.SetSiblingIndex(b.bg.transform.GetSiblingIndex() + 1);
            var ring = Img(b.rt, "Ring", new Color(c.r, c.g, c.b, .9f), artRing);
            ring.transform.SetSiblingIndex(gloss.transform.GetSiblingIndex() + 1);
            b.ring = ring; b.ringColor = ring.color;

            var icon = b.rt.Find("Icon");
            if (icon != null)
            {
                var sh = icon.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0, 0, 0, .55f); sh.effectDistance = new Vector2(0, -2.5f);
            }
            b.label.color = new Color(1f, .97f, .92f);
        }

        /// <summary>Touch buttons wearing the Build 006 art (tests).</summary>
        public int StyledTouchButtons
        {
            get
            {
                int n = 0;
                if (touchBtns != null)
                    foreach (var b in touchBtns)
                        if (b != null && b.glow != null && b.ring != null && b.ring.name == "Ring" && b.bg.sprite == artFace && b.rt.Find("Rim") == null) n++;
                return n;
            }
        }

        /// <summary>Shows a touch button as held (captures of the pressed state).</summary>
        public void DebugHoldTouch(string id, bool held)
        {
            int i = System.Array.IndexOf(TouchIds, id);
            if (touchBtns == null || i < 0) return;
            var b = touchBtns[i];
            b.bg.color = held ? b.active : b.idle;
            b.rt.localScale = Vector3.one * (held ? .9f : 1f);
            if (b.ring != null) b.ring.color = held ? Color.white : b.ringColor;
            if (b.glow != null) b.glow.color = held ? b.glowColor : Color.clear;
        }

        void FlipIcon(Btn b, float flipX, float degrees)
        {
            var icon = b?.rt.Find("Icon");
            if (icon == null) return;
            icon.localScale = new Vector3(flipX, 1, 1);
            icon.localRotation = Quaternion.Euler(0, 0, degrees);
        }

        void BuildArt()
        {
            const int N = 256;
            float R = N * .5f;
            artFace = Draw("HUD button face", N, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                float a = Mathf.Clamp01(R - 1 - d);
                float v = Mathf.Lerp(.56f, .98f, (y / R + 1) * .5f) * Mathf.Lerp(1f, .74f, Mathf.Pow(d / R, 3f));
                return new Color(v, v, v, a);
            });
            artGloss = Draw("HUD button gloss", N, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                float inside = Mathf.Clamp01(R - 1 - d);
                if (inside <= 0) return Color.clear;
                // top sheen: a soft ellipse on the upper half
                float ex = x / (R * .74f), ey = (y - R * .40f) / (R * .46f);
                float sheen = Mathf.Clamp01(1 - (ex * ex + ey * ey)) * Mathf.Clamp01((y + R * .05f) / (R * .35f));
                // bevel: lit from the top left, shadowed bottom right, in the outer rim
                float rim = Mathf.Clamp01((d - R * .90f) / (R * .07f));
                float light = d > 0 ? (-x * .45f + y * .9f) / d : 0;
                float bevelHi = rim * Mathf.Clamp01(light) * .55f, bevelLo = rim * Mathf.Clamp01(-light) * .45f;
                // a dark seam between the bezel and the face
                float seam = Mathf.Clamp01(1 - Mathf.Abs(d - R * .885f) / 1.6f) * .45f;
                float white = sheen * .20f + bevelHi;
                float black = bevelLo + seam;
                float alpha = Mathf.Clamp01(white + black) * inside;
                float lum = white + black > 1e-4f ? white / (white + black) : 1;
                return new Color(lum, lum, lum, alpha);
            });
            artRing = Draw("HUD button ring", N, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                float a = Mathf.Clamp01(1 - Mathf.Abs(d - R * .835f) / 3.2f);
                return new Color(1, 1, 1, a);
            });
            artGlow = Draw("HUD button glow", N, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y) / R;
                float a = Mathf.Pow(Mathf.Clamp01(1 - d), 1.7f);
                return new Color(1, 1, 1, a);
            });
        }

        static Sprite Draw(string name, int n, System.Func<float, float, Color> f)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var px = new Color[n * n];
            float h = n * .5f;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    px[j * n + i] = f(i + .5f - h, j + .5f - h);
            tex.SetPixels(px);
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100);
        }
    }
}
