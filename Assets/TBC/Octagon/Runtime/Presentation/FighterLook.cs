using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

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

        /// <summary>Build 016: the skin of a created or career fighter. 0 keeps the body's own light skin; the others recolour the skin in
        /// the body's texture (its shading kept) and the fingers of the gloves.</summary>
        public static readonly string[] SkinToneNames = { "LIGHT", "OLIVE", "TAN", "BROWN", "DARK BROWN", "DEEP" };
        public static readonly Color[] SkinTones =
        {
            new Color(.80f, .60f, .50f), new Color(.72f, .55f, .40f), new Color(.64f, .45f, .31f), new Color(.50f, .33f, .22f),
            new Color(.37f, .23f, .155f), new Color(.255f, .16f, .11f),
        };
        /// <summary>The colour the glove fingers take for a tone (null: the body's own).</summary>
        public static Color? FingerSkin(int tone) => tone > 0 && tone < SkinTones.Length ? SkinTones[tone] : (Color?)null;

        public static string Name(string[] list, int i) => list[Mathf.Clamp(i, 0, list.Length - 1)];
        public static Color Pick(Color[] list, int i) => list[Mathf.Clamp(i, 0, list.Length - 1)];

        /// <summary>The texels of one body's texture that can be painted, ready to use: changing a colour on the create screen only
        /// touches these.</summary>
        internal sealed class BodyMap
        {
            public string body;
            public int w, h;
            public int[] cloth; public Color32[] clothMask; public float[] shade;
            public int[] skin; public Vector3[] where; public float[] cover, inside;
            public uint[] bare; // the body's own texture, kept while a fighter is being created
            public Color skinBase; public bool skinMeasured; // Build 016: the body's own average skin
        }
        static readonly List<BodyMap> maps = new List<BodyMap>(); // the last two bodies (both corners of a fight)
        /// <summary>Tests: how many looks have been started.</summary>
        public static int Begun { get; private set; }

        static BodyMap MapOf(string body, int w, int h)
        {
            var m = maps.Find(x => x.body == body && x.w == w && x.h == h);
            if (m != null) return m;
            while (maps.Count > 1) maps.RemoveAt(0);
            maps.Add(m = new BodyMap { body = body, w = w, h = h });
            return m;
        }

        /// <summary>On while a fighter is being created: the body's own texture stays at hand, so a new choice doesn't read it back from the graphics chip.</summary>
        public static bool KeepBare { get => keepBare; set { keepBare = value; if (!value) foreach (var m in maps) m.bare = null; } }
        static bool keepBare;

        /// <summary>The look of one created fighter in the making: the body's own texture with the chosen shorts and the roots of the chosen hair painted
        /// in, and that hair. <see cref="Begin"/> reads what is needed and <see cref="Finish"/> makes the texture, both on the main thread; the work
        /// between them is safe on any thread, so the create screen goes on while a new choice is worked out.</summary>
        public sealed class Making
        {
            internal BodyMap map;
            internal FighterHair.Scalp scalp;
            internal Texture2D tex;
            internal NativeArray<uint>[] mips;
            internal bool shorts, roots, skin; internal Color skinTone; // Build 016
            internal uint[] bare; // the body's own pixels, when the texture doesn't hold them yet
            internal Color32[] clothMap, scalpMap; internal int cw, ch, sw, sh; // not measured yet
            internal Color main, trim, hairColor; internal int shortsStyle, hairStyle;
            /// <summary>The hair, worked out (null for SHAVED).</summary>
            public FighterHair.Plan Hair { get; private set; }
            public bool Shorts { get; private set; }

            /// <summary>The work. Safe on any thread, once.</summary>
            public void Work()
            {
                try
                {
                    if (mips != null)
                        lock (map)
                        {
                            var px = mips[0];
                            if (bare != null) px.CopyFrom(bare);
                            if (skin) PaintSkin(map, px, skinTone); // before the shorts: coloured shorts are not skin
                            if (shorts) Shorts = map.cloth != null || clothMap != null && MeasureCloth(map, px, clothMap, cw, ch);
                            if (roots) roots = map.skin != null || scalpMap != null && MeasureScalp(map, scalp, scalpMap, sw, sh);
                            if (Shorts) PaintShorts(map, px, main, trim, shortsStyle);
                            if (roots) PaintRoots(map, px, hairStyle, hairColor);
                            if (Shorts || roots || skin) Smaller(mips, map.w, map.h);
                        }
                    Hair = FighterHair.Work(scalp, hairStyle, hairColor);
                }
                catch (System.Exception e) { Shorts = roots = false; Hair = null; Debug.LogWarning("[Octagon] fighter look skipped: " + e.Message); }
            }

            /// <summary>The painted texture, or null when there was nothing to paint (black shorts and the body's own shaved head). Main thread, once.</summary>
            public Texture2D Finish()
            {
                var t = tex; tex = null; mips = null;
                if (t == null) return null;
                if (!Shorts && !roots && !skin) { OctagonUtil.Kill(t); return null; }
                t.Apply(false, true);
                return t;
            }

            /// <summary>A look nobody will wear after all (its work is done). Main thread.</summary>
            public void Drop() { if (tex != null) OctagonUtil.Kill(tex); tex = null; mips = null; }
        }

        /// <summary>Shorts to paint? (The bodies come in plain black ones.)</summary>
        static bool Paints(FighterDef def) => def.paintShorts && (def.shortsStyle != 0 || ((Vector4)def.shorts - (Vector4)ShortsColors[0]).sqrMagnitude >= 1e-4f);

        /// <summary>The files a look on this body needs for the first time, on their way from the disk. <see cref="Begin"/> can be called before they have arrived, but then the
        /// game stands still until they are there: up to a second on a hard drive, whenever the create screen opened.</summary>
        public static List<ResourceRequest> Fetch(string body, FighterDef def)
        {
            var files = new List<ResourceRequest>();
            if (!Application.isPlaying || def == null || string.IsNullOrEmpty(body)) return files; // a test has no frames to wait in
            var map = maps.Find(m => m.body == body);
            if (Paints(def) && map?.cloth == null) files.Add(Resources.LoadAsync<Texture2D>("Octagon/ShortsMasks/" + body));
            if (def.hairStyle > 0 && map?.skin == null) files.Add(Resources.LoadAsync<Texture2D>("Octagon/ScalpMaps/" + body));
            if (def.hairStyle > 0 && !FighterHair.Knows(body)) files.Add(Resources.LoadAsync<TextAsset>("Octagon/ScalpMaps/" + body + "_shape"));
            return files;
        }

        /// <summary>Starts the look of a created fighter on a body's albedo: reads the texture and the masks it needs. The texture is read back through the
        /// graphics chip, so the body textures need no readable import. Main thread. Null when there is nothing to make.</summary>
        public static Making Begin(Texture albedo, string body, FighterDef def)
        {
            if (def == null || string.IsNullOrEmpty(body) || !def.paintShorts && def.hairStyle <= 0 && def.skinTone <= 0) return null;
            Begun++;
            var k = new Making
            {
                scalp = def.hairStyle > 0 ? FighterHair.For(body) : null, shorts = Paints(def), main = def.shorts, trim = def.shortsTrim, shortsStyle = def.shortsStyle,
                hairStyle = def.hairStyle, hairColor = def.hair,
            };
            k.roots = k.scalp != null;
            k.skin = def.skinTone > 0 && def.skinTone < SkinTones.Length; if (k.skin) k.skinTone = SkinTones[def.skinTone];
            if (albedo == null || !k.shorts && !k.roots && !k.skin) return k;
            var map = k.map = MapOf(body, albedo.width, albedo.height);
            RenderTexture rt = null;
            var prev = RenderTexture.active;
            try
            {
                k.tex = new Texture2D(map.w, map.h, GraphicsFormat.R8G8B8A8_SRGB, TextureCreationFlags.MipChain | TextureCreationFlags.DontInitializePixels | TextureCreationFlags.DontUploadUponCreate)
                { name = albedo.name + " (look)", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2 };
                k.bare = map.bare;
                if (k.bare == null)
                {
                    rt = RenderTexture.GetTemporary(map.w, map.h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    Graphics.Blit(albedo, rt);
                    RenderTexture.active = rt;
                    k.tex.ReadPixels(new Rect(0, 0, map.w, map.h), 0, 0, false);
                    RenderTexture.active = prev;
                    if (keepBare) { foreach (var m in maps) m.bare = null; map.bare = k.tex.GetPixelData<uint>(0).ToArray(); }
                }
                if (k.shorts && map.cloth == null) k.clothMap = ReadMap("Octagon/ShortsMasks/" + body, out k.cw, out k.ch);
                if (k.roots && map.skin == null) k.scalpMap = ReadMap("Octagon/ScalpMaps/" + body, out k.sw, out k.sh);
                k.mips = new NativeArray<uint>[k.tex.mipmapCount];
                for (int i = 0; i < k.mips.Length; i++) k.mips[i] = k.tex.GetPixelData<uint>(i);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Octagon] fighter look skipped: " + e.Message);
                RenderTexture.active = prev;
                k.Drop();
            }
            finally { if (rt != null) RenderTexture.ReleaseTemporary(rt); }
            return k;
        }

        /// <summary>Build 016: how much a texel is skin (0..1): warm, a little saturated, not dark (the black shorts and gloves), not white
        /// (the eyes and teeth).</summary>
        static float SkinWeight(int r, int g, int b)
        {
            if (r <= 0 || r < g || g < b * .85f) return 0f;
            float lum = (r * .30f + g * .59f + b * .11f) / 255f;
            float sat = (r - b) / (float)r;
            float hue = r - b > 0 ? (g - b) / (float)(r - b) : 0f; // 0 red .. 1 yellow
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.09f, .17f, lum)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.07f, .15f, sat))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.78f, .92f, sat))) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.05f, .22f, hue));
        }

        /// <summary>Build 016: the skin of the body's texture in another tone: each texel keeps its shading relative to the body's average skin.</summary>
        static void PaintSkin(BodyMap m, NativeArray<uint> px, Color tone)
        {
            int n = m.w * m.h;
            if (!m.skinMeasured)
            {
                double sr = 0, sg = 0, sb = 0, sw = 0;
                for (int i = 0; i < n; i += 3)
                {
                    uint p = px[i]; int r = (int)(p & 255), g = (int)(p >> 8 & 255), b = (int)(p >> 16 & 255);
                    float w = SkinWeight(r, g, b); if (w <= 0f) continue;
                    sr += r * w; sg += g * w; sb += b * w; sw += w;
                }
                m.skinBase = sw > 0 ? new Color((float)(sr / sw / 255), (float)(sg / sw / 255), (float)(sb / sw / 255)) : SkinTones[0];
                m.skinMeasured = true;
            }
            float kr = tone.r / Mathf.Max(.05f, m.skinBase.r), kg = tone.g / Mathf.Max(.05f, m.skinBase.g), kb = tone.b / Mathf.Max(.05f, m.skinBase.b);
            for (int i = 0; i < n; i++)
            {
                uint p = px[i]; int r = (int)(p & 255), g = (int)(p >> 8 & 255), b = (int)(p >> 16 & 255);
                float w = SkinWeight(r, g, b); if (w <= 0f) continue;
                int nr = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(r, r * kr, w)), 0, 255);
                int ng = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(g, g * kg, w)), 0, 255);
                int nb = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(b, b * kb, w)), 0, 255);
                px[i] = (p & 0xff000000u) | (uint)nr | (uint)ng << 8 | (uint)nb << 16;
            }
        }

        /// <summary>The smaller versions of a texture, each texel the mean of four.</summary>
        static void Smaller(NativeArray<uint>[] mips, int w, int h)
        {
            for (int m = 1; m < mips.Length; m++)
            {
                var from = mips[m - 1]; var to = mips[m];
                int w2 = Mathf.Max(1, w >> 1), h2 = Mathf.Max(1, h >> 1), dx = w > 1 ? 1 : 0, dy = h > 1 ? w : 0;
                for (int y = 0; y < h2; y++)
                {
                    int a = (h > 1 ? y * 2 : y) * w, o = y * w2;
                    for (int x = 0; x < w2; x++, a += 1 + dx)
                    {
                        uint p = from[a], q = from[a + dx], r = from[a + dy], s = from[a + dx + dy];
                        uint even = ((p & 0xff00ff) + (q & 0xff00ff) + (r & 0xff00ff) + (s & 0xff00ff) + 0x20002) >> 2 & 0xff00ff;
                        uint odd = ((p >> 8 & 0xff00ff) + (q >> 8 & 0xff00ff) + (r >> 8 & 0xff00ff) + (s >> 8 & 0xff00ff) + 0x20002) >> 2 & 0xff00ff;
                        to[o + x] = even | odd << 8;
                    }
                }
                w = w2; h = h2;
            }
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

        static bool MeasureCloth(BodyMap m, NativeArray<uint> px, Color32[] mp, int mw, int mh)
        {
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
                    uint o = px[i];
                    float l = ((o & 255) * .30f + (o >> 8 & 255) * .59f + (o >> 16 & 255) * .11f) / 255f;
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
        static void PaintShorts(BodyMap m, NativeArray<uint> px, Color main, Color trim, int style)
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

        static bool MeasureScalp(BodyMap m, FighterHair.Scalp s, Color32[] mp, int mw, int mh)
        {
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
        static void PaintRoots(BodyMap m, NativeArray<uint> px, int style, Color hair)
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

        /// <summary>A colour over a texel (red in the lowest byte, then green, blue and alpha).</summary>
        static uint Over(uint o, Color c, float k) =>
            (uint)Mathf.Clamp(Mathf.Lerp(o & 255, c.r * 255f, k) + .5f, 0f, 255f) |
            (uint)Mathf.Clamp(Mathf.Lerp(o >> 8 & 255, c.g * 255f, k) + .5f, 0f, 255f) << 8 |
            (uint)Mathf.Clamp(Mathf.Lerp(o >> 16 & 255, c.b * 255f, k) + .5f, 0f, 255f) << 16 | o & 0xff000000;
    }
}
