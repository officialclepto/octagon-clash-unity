using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 007 create-a-fighter look: the choices, and the paint on the body's own texture. Shorts are recoloured through a mask
    /// baked from the same bodies (Tools/shorts_mask.py: R fabric, G outer side stripe, B waistband and hems, A the fighter's
    /// left half; stored as coverage, so the colours meet in smooth lines). Under the chosen hair the scalp is tinted with its
    /// roots (Tools/scalp_map.py), which gives soft hairlines and skin fades. The hair itself is <see cref="FighterHair"/>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // immutable tables and the last bodies' baked maps
    public static class FighterLook
    {
        // saved careers store positions in these lists: new entries go at the end
        public static readonly string[] HairStyles = { "SHAVED", "BUZZ CUT", "CREW CUT", "HIGH FADE", "MOHAWK", "CURLS", "MAN BUN", "CORNROWS", "PONYTAIL", "AFRO", "SLICK BACK" };
        public static readonly string[] HairColorNames = { "BLACK", "DARK BROWN", "BROWN", "AUBURN", "BLONDE", "PLATINUM", "FIRE RED", "SILVER", "ELECTRIC BLUE" };
        public static readonly Color[] HairColors =
        {
            new Color(.095f, .082f, .076f), new Color(.17f, .105f, .07f), new Color(.29f, .175f, .095f), new Color(.40f, .155f, .07f),
            new Color(.74f, .57f, .32f), new Color(.90f, .87f, .78f), new Color(.66f, .10f, .055f), new Color(.58f, .59f, .62f), new Color(.09f, .28f, .80f),
        };
        public static readonly string[] ShortsStyles = { "SOLID", "SIDE STRIPE", "TRIM", "TWO-TONE" };
        public static readonly string[] ShortsColorNames = { "BLACK", "RED", "ROYAL BLUE", "WHITE", "GOLD", "GREEN", "PURPLE", "ORANGE", "GREY", "TEAL" };
        public static readonly Color[] ShortsColors =
        {
            new Color(.07f, .07f, .08f), new Color(.72f, .07f, .10f), new Color(.08f, .22f, .72f), new Color(.93f, .93f, .92f), new Color(.86f, .66f, .18f),
            new Color(.06f, .52f, .24f), new Color(.40f, .14f, .62f), new Color(.95f, .45f, .08f), new Color(.45f, .46f, .48f), new Color(.05f, .55f, .58f),
        };

        public static string Name(string[] list, int i) => list[Mathf.Clamp(i, 0, list.Length - 1)];
        public static Color Pick(Color[] list, int i) => list[Mathf.Clamp(i, 0, list.Length - 1)];

        /// <summary>The texels of one body's texture that can be painted, ready to use: changing a colour on the create screen only
        /// touches these.</summary>
        sealed class BodyMap
        {
            public string body;
            public int w, h;
            public int[] cloth; public Color32[] clothMask; public float[] shade;
            public int[] skin; public Vector3[] where; public float[] cover, inside;
        }
        static readonly List<BodyMap> maps = new List<BodyMap>(); // the last two bodies (both corners of a fight)

        static BodyMap MapOf(string body, int w, int h)
        {
            var m = maps.Find(x => x.body == body && x.w == w && x.h == h);
            if (m != null) return m;
            while (maps.Count > 1) maps.RemoveAt(0);
            maps.Add(m = new BodyMap { body = body, w = w, h = h });
            return m;
        }

        /// <summary>The body's albedo with the chosen shorts and the roots of the chosen hair painted in, or null when there is
        /// nothing to paint (black shorts and the body's own shaved head). The texture is read back through the GPU, so the
        /// body textures need no readable import.</summary>
        public static Texture2D PaintBody(Texture albedo, string body, FighterDef def, out bool shorts)
        {
            shorts = false;
            if (albedo == null || def == null || string.IsNullOrEmpty(body)) return null;
            bool plain = def.shortsStyle == 0 && ((Vector4)def.shorts - (Vector4)ShortsColors[0]).sqrMagnitude < 1e-4f;
            var map = MapOf(body, albedo.width, albedo.height);
            RenderTexture rt = null;
            Texture2D tex = null;
            var prev = RenderTexture.active;
            try
            {
                rt = RenderTexture.GetTemporary(map.w, map.h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(albedo, rt);
                RenderTexture.active = rt;
                tex = new Texture2D(map.w, map.h, TextureFormat.RGBA32, true, false)
                { name = albedo.name + " (look)", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2 };
                tex.ReadPixels(new Rect(0, 0, map.w, map.h), 0, 0, false);
                RenderTexture.active = prev;
                var px = tex.GetPixelData<Color32>(0);
                bool roots = false;
                if (def.paintShorts && !plain && (map.cloth != null || MeasureCloth(map, px)))
                {
                    PaintShorts(map, px, def.shorts, def.shortsTrim, def.shortsStyle);
                    shorts = true;
                }
                if (def.hairStyle > 0 && (map.skin != null || MeasureScalp(map)))
                {
                    PaintRoots(map, px, def.hairStyle, def.hair);
                    roots = true;
                }
                if (!shorts && !roots) { OctagonUtil.Kill(tex); return null; }
                tex.Apply(true, true);
                return tex;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Octagon] fighter look skipped: " + e.Message);
                RenderTexture.active = prev;
                if (tex != null) OctagonUtil.Kill(tex);
                shorts = false;
                return null;
            }
            finally { if (rt != null) RenderTexture.ReleaseTemporary(rt); }
        }

        static float Grain(int i, int salt)
        {
            unchecked { uint h = (uint)(i * 73856093) ^ (uint)(salt * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xffff) / 65535f; }
        }

        static Color32[] ReadMap(string path, out int w, out int h)
        {
            w = h = 0;
            var t = Resources.Load<Texture2D>(path);
            if (t == null) return null;
            w = t.width; h = t.height;
            var p = t.GetPixels32();
            Resources.UnloadAsset(t); // only needed once per body
            return p;
        }

        static bool MeasureCloth(BodyMap m, NativeArray<Color32> px)
        {
            var mp = ReadMap("Octagon/ShortsMasks/" + m.body, out int mw, out int mh);
            if (mp == null) return false;
            int w = m.w, h = m.h;
            var at = new List<int>(220000); var mask = new List<Color32>(220000);
            // folds and highlights are shaded relative to the cloth's average brightness, so the chosen colour shows true on the
            // average cloth (the painted shorts are black: shading by absolute brightness would halve every colour). They are
            // smoothed first: the black cloth carries compression blocks that a bright colour would bring out
            var lum = new float[w * h]; var wt = new float[w * h];
            double sum = 0; int count = 0;
            for (int y = 0; y < h; y++)
            {
                int my = Mathf.Min(mh - 1, y * mh / h);
                for (int x = 0; x < w; x++)
                {
                    var c = mp[my * mw + Mathf.Min(mw - 1, x * mw / w)];
                    if (c.r == 0) continue;
                    int i = y * w + x;
                    at.Add(i); mask.Add(c);
                    if (c.r < 250) continue;
                    var o = px[i];
                    float l = (o.r * .30f + o.g * .59f + o.b * .11f) / 255f;
                    if (l > .32f) continue;
                    lum[i] = l; wt[i] = 1f; sum += l; count++;
                }
            }
            int r = Mathf.Max(2, w / 170);
            for (int pass = 0; pass < 2; pass++) { Blur(lum, w, h, r); Blur(wt, w, h, r); }
            float mean = count > 0 ? Mathf.Max(.015f, (float)(sum / count)) : .07f;
            var shade = new float[at.Count];
            for (int k = 0; k < shade.Length; k++)
            {
                int i = at[k];
                shade[k] = wt[i] > 1e-4f ? Mathf.Clamp(1f + .60f * (lum[i] / wt[i] / mean - 1f), .66f, 1.22f) : 1f;
            }
            m.cloth = at.ToArray(); m.clothMask = mask.ToArray(); m.shade = shade;
            return true;
        }

        /// <summary>Box blur, r texels to each side.</summary>
        static void Blur(float[] a, int w, int h, int r)
        {
            var line = new float[Mathf.Max(w, h)];
            float k = 1f / (2 * r + 1);
            for (int y = 0; y < h; y++)
            {
                int o = y * w; float s = 0;
                for (int x = -r; x <= r; x++) s += a[o + Mathf.Clamp(x, 0, w - 1)];
                for (int x = 0; x < w; x++) { line[x] = s * k; s += a[o + Mathf.Min(w - 1, x + r + 1)] - a[o + Mathf.Max(0, x - r)]; }
                for (int x = 0; x < w; x++) a[o + x] = line[x];
            }
            for (int x = 0; x < w; x++)
            {
                float s = 0;
                for (int y = -r; y <= r; y++) s += a[Mathf.Clamp(y, 0, h - 1) * w + x];
                for (int y = 0; y < h; y++) { line[y] = s * k; s += a[Mathf.Min(h - 1, y + r + 1) * w + x] - a[Mathf.Max(0, y - r) * w + x]; }
                for (int y = 0; y < h; y++) a[y * w + x] = line[y];
            }
        }

        /// <summary>Style 0 solid, 1 side stripe, 2 waistband and hem trim, 3 two-tone halves.</summary>
        static void PaintShorts(BodyMap m, NativeArray<Color32> px, Color main, Color trim, int style)
        {
            for (int k = 0; k < m.cloth.Length; k++)
            {
                var c = m.clothMask[k];
                int i = m.cloth[k];
                float second = (style == 1 ? c.g : style == 2 ? c.b : style == 3 ? c.a : 0) / 255f, b = c.b / 255f;
                // a seam where the waistband and the hems are sewn on, and a little weave
                float shade = m.shade[k] * (1f - .9f * b * (1f - b)) * (.975f + .05f * Grain(i, 3));
                var paint = Color.LerpUnclamped(main, trim, second) * shade;
                px[i] = Over(px[i], paint, c.r / 255f);
            }
        }

        static bool MeasureScalp(BodyMap m)
        {
            var s = FighterHair.For(m.body);
            if (s == null) return false;
            var mp = ReadMap("Octagon/ScalpMaps/" + m.body, out int mw, out int mh);
            if (mp == null) return false;
            int w = m.w, h = m.h;
            var line = new FighterHair.Hairline(s);
            var at = new List<int>(60000); var where = new List<Vector3>(60000); var cover = new List<float>(60000); var inside = new List<float>(60000);
            for (int y = 0; y < h; y++)
            {
                int my = Mathf.Min(mh - 1, y * mh / h);
                for (int x = 0; x < w; x++)
                {
                    var c = mp[my * mw + Mathf.Min(mw - 1, x * mw / w)];
                    if (c.a == 0) continue;
                    var d = new Vector3(c.r / 127.5f - 1f, c.g / 127.5f - 1f, c.b / 127.5f - 1f).normalized;
                    float i = line.Inside(d);
                    if (i < -4f) continue;
                    at.Add(y * w + x); where.Add(d); cover.Add(c.a / 255f); inside.Add(i);
                }
            }
            m.where = where.ToArray(); m.cover = cover.ToArray(); m.inside = inside.ToArray(); m.skin = at.ToArray();
            return true;
        }

        /// <summary>The hair's roots on the skin: stubble where it is cropped, a dark bed under long hair.</summary>
        static void PaintRoots(BodyMap m, NativeArray<Color32> px, int style, Color hair)
        {
            bool cropped = style == FighterHair.BuzzCut || style == FighterHair.CrewCut || style == FighterHair.HighFade || style == FighterHair.Mohawk;
            var root = hair * (cropped ? .86f : .62f);
            for (int k = 0; k < m.skin.Length; k++)
            {
                float a = FighterHair.Roots(style, m.where[k], m.inside[k]) * m.cover[k];
                if (a <= .004f) continue;
                int i = m.skin[k];
                a = Mathf.Clamp01(a * Mathf.Lerp(.80f, 1.12f, Grain(i, 7))); // single hairs, one texel each
                px[i] = Over(px[i], root, a);
            }
        }

        static Color32 Over(Color32 o, Color c, float k) => new Color32(
            (byte)Mathf.Clamp(Mathf.Lerp(o.r, c.r * 255f, k) + .5f, 0f, 255f),
            (byte)Mathf.Clamp(Mathf.Lerp(o.g, c.g * 255f, k) + .5f, 0f, 255f),
            (byte)Mathf.Clamp(Mathf.Lerp(o.b, c.b * 255f, k) + .5f, 0f, 255f), o.a);
    }
}
