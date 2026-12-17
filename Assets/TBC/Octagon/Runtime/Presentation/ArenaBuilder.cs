using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TBC.Octagon
{
    public enum QualityPreset { Performance, Balanced, Quality }

    /// <summary>Original Octagon Clash arena, generated at runtime (no third-party or protected assets).</summary>
    public sealed class Arena
    {
        public const float FenceApothem = 4.45f;
        public static float VertexRadius(float apothem) => apothem / Mathf.Cos(Mathf.PI / 8f);

        public Transform root;
        public Light key;
        public readonly List<Light> spots = new List<Light>();
        public readonly List<Renderer> fencePanels = new List<Renderer>();
        public readonly List<Vector3> fenceNormals = new List<Vector3>();
        public CrowdRenderer crowd;
        public Material matMaterial;
        public Texture2D matTexture, fenceTexture;

        public void ApplyQuality(QualityPreset q)
        {
            if (key != null) key.shadows = q == QualityPreset.Performance ? LightShadows.None : (q == QualityPreset.Quality ? LightShadows.Soft : LightShadows.Hard);
            for (int i = 0; i < spots.Count; i++) spots[i].enabled = q != QualityPreset.Performance || i < 2;
            crowd?.SetDensity(q);
        }

        /// <summary>Hide fence panels that sit between the camera and the fighters when the camera is close to them.</summary>
        public void UpdateFenceFade(Vector3 cam, Vector3 focus)
        {
            for (int i = 0; i < fencePanels.Count; i++)
            {
                var n = fenceNormals[i];
                float camSide = Vector3.Dot(CombatGeometry.Flat(cam), n) - FenceApothem;
                float focusSide = Vector3.Dot(CombatGeometry.Flat(focus), n) - FenceApothem;
                bool between = camSide > -.9f && focusSide < 0 && camSide < 2.2f;
                fencePanels[i].enabled = !between;
            }
        }

        public void Dispose() { crowd?.Dispose(); if (root != null) OctagonUtil.Kill(root.gameObject); }
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // font cache survives domain state safely (null-checked)
    public static class OctagonFonts
    {
        static Font font, body, display;
        /// <summary>Unity's built-in UI font (fallback when the owner's fonts are not imported).</summary>
        public static Font Default
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }
        /// <summary>Barlow Condensed Bold (SIL OFL), the Babylon build's UI font.</summary>
        public static Font Body { get { if (body == null) body = Resources.Load<Font>("Octagon/Fonts/BarlowCondensed-Bold"); return body != null ? body : Default; } }
        /// <summary>Anton (SIL OFL), the Babylon build's title font.</summary>
        public static Font Display { get { if (display == null) display = Resources.Load<Font>("Octagon/Fonts/Anton-Regular"); return display != null ? display : Body; } }
    }

    public static class ArenaBuilder
    {
        static readonly Color Canvas = new Color(.80f, .81f, .83f);
        static readonly Color Steel = new Color(.07f, .08f, .10f);
        static readonly Color Navy = new Color(.06f, .08f, .13f);
        static readonly Color Accent = new Color(.86f, .16f, .12f);
        static readonly Color Accent2 = new Color(.14f, .55f, .92f);

        public static Arena Build(Transform parent, MaterialLibrary mats, QualityPreset quality)
        {
            var a = new Arena();
            a.root = new GameObject("Arena (generated)").transform;
            a.root.SetParent(parent, false);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            // Build 004: a dark house and a bright cage, like a live event; the broadcast grade lifts the fighters
            RenderSettings.ambientSkyColor = new Color(.15f, .165f, .21f);
            RenderSettings.ambientEquatorColor = new Color(.075f, .075f, .09f);
            RenderSettings.ambientGroundColor = new Color(.03f, .03f, .04f);

            float fenceV = Arena.VertexRadius(Arena.FenceApothem);

            // floor and platform
            var floorMat = mats.Lit(new Color(.035f, .04f, .05f), .1f);
            Mesh(a.root, "Arena floor", Disc(26f, 48, -.92f), floorMat, false);
            Mesh(a.root, "Platform skirt", Prism(fenceV + 1.0f, -.04f, -.92f, false), mats.Lit(Navy, .3f), false);
            Mesh(a.root, "Apron", Ring(fenceV + .05f, fenceV + 1.0f, -.005f), mats.Lit(new Color(.09f, .10f, .13f), .2f), false);

            // owner's canvas art (Motor City MMA mat, flat-top octagon) or the generated fallback
            var ownerMat = Resources.Load<Texture2D>("Octagon/UI/mat");
            a.matTexture = ownerMat != null ? ownerMat : MatTexture(1024);
            a.matMaterial = mats.Get(MaterialLibrary.Kind.Lit, Color.white, .30f, a.matTexture);
            var matMesh = Prism(fenceV + .05f, 0f, -.04f, true);
            if (ownerMat != null) MapOwnerMat(matMesh);
            var canvasGo = Mesh(a.root, "Canvas mat", matMesh, a.matMaterial, false);
            canvasGo.GetComponent<MeshRenderer>().reflectionProbeUsage = ReflectionProbeUsage.BlendProbes; // vinyl sheen picks up the rig
            if (ownerMat == null)
                for (int i = 0; i < 2; i++)
                {
                    var sign = Text(a.root, "OCTAGON CLASH", new Vector3(0, .004f, i == 0 ? -2.55f : 2.55f), Quaternion.Euler(90, 0, 0), .42f, new Color(.12f, .14f, .19f, .9f)); // both read from the broadcast side
                    sign.name = "Mat wordmark";
                }

            // apron banners on the platform skirt (owner's Fight Night banner)
            var bannerTex = Resources.Load<Texture2D>("Octagon/UI/banner");
            if (bannerTex != null)
            {
                var bannerMat = mats.Get(MaterialLibrary.Kind.Lit, Color.white, .3f, bannerTex);
                float rv = fenceV + 1.0f, ap = rv * Mathf.Cos(Mathf.PI / 8f) + .012f;
                float edge = 2f * rv * Mathf.Sin(Mathf.PI / 8f) * .94f;
                for (int i = 0; i < 8; i++)
                {
                    float ang = (i + .5f) * Mathf.PI / 4f;
                    var n = new Vector3(Mathf.Sin(ang), 0, Mathf.Cos(ang));
                    var q = OctagonUtil.Primitive(PrimitiveType.Quad, "Apron banner " + i, a.root, bannerMat, false);
                    q.transform.position = n * ap + Vector3.up * -.48f;
                    q.transform.rotation = Quaternion.LookRotation(-n, Vector3.up); // quad front faces -forward → outward
                    q.transform.localScale = new Vector3(edge, edge / 8f, 1);
                }
            }

            // fence
            a.fenceTexture = ChainLink(256);
            var fenceMat = mats.Get(MaterialLibrary.Kind.Cutout, new Color(.10f, .10f, .11f), .55f, a.fenceTexture, new Vector2(1, 1));
            var postMat = mats.Lit(Steel, .35f);
            var padMat = mats.Lit(new Color(.05f, .05f, .06f), .25f);
            var accentMat = mats.Lit(Accent, .3f);
            var accent2Mat = mats.Lit(Accent2, .3f);
            var postPadTex = Resources.Load<Texture2D>("Octagon/UI/postpad");
            var postPadMat = postPadTex != null ? mats.Get(MaterialLibrary.Kind.Lit, Color.white, .3f, postPadTex) : null;
            for (int i = 0; i < 8; i++)
            {
                float a0 = i * Mathf.PI / 4f, a1 = (i + 1) * Mathf.PI / 4f;
                Vector3 p0 = new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)) * fenceV;
                Vector3 p1 = new Vector3(Mathf.Sin(a1), 0, Mathf.Cos(a1)) * fenceV;
                var panel = Mesh(a.root, "Fence panel " + i, FencePanel(p0, p1, .16f, 1.86f, .30f), fenceMat, false);
                a.fencePanels.Add(panel.GetComponent<Renderer>());
                a.fenceNormals.Add(FightSim.WallNormal(i));
                Vector3 d = p1 - p0, mid = (p0 + p1) * .5f;
                var top = OctagonUtil.Primitive(PrimitiveType.Capsule, "Top pad", a.root, padMat, false);
                top.transform.position = mid + Vector3.up * 1.92f;
                top.transform.rotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
                top.transform.localScale = new Vector3(.16f, d.magnitude * .5f, .16f);
                var bottom = OctagonUtil.Primitive(PrimitiveType.Cube, "Base pad", a.root, i % 2 == 0 ? padMat : postMat, false);
                bottom.transform.position = mid + Vector3.up * .08f;
                bottom.transform.rotation = Quaternion.LookRotation(d.normalized);
                bottom.transform.localScale = new Vector3(.14f, .16f, d.magnitude);
                var post = OctagonUtil.Primitive(PrimitiveType.Cylinder, "Padded post", a.root, i == 2 ? accentMat : i == 6 ? accent2Mat : padMat, true);
                post.transform.position = p0 + Vector3.up * 1.0f;
                post.transform.localScale = new Vector3(.20f, 1.0f, .20f);
                if (postPadMat != null)
                    for (int side = 0; side < 2; side++)
                    {
                        // logo pad wrapped on the post, facing into the cage and out to the crowd
                        var inward = -p0.normalized * (side == 0 ? 1 : -1);
                        var pad = OctagonUtil.Primitive(PrimitiveType.Quad, "Post pad logo", a.root, postPadMat, false);
                        pad.transform.position = p0 + inward * .102f + Vector3.up * 1.05f;
                        pad.transform.rotation = Quaternion.LookRotation(-inward, Vector3.up);
                        pad.transform.localScale = new Vector3(.2f, .4f, 1);
                    }
            }

            // stands
            var standMat = mats.Lit(Navy, .15f);
            var riserMat = mats.Lit(new Color(.03f, .035f, .05f), .1f);
            var tiers = new List<(float apothem, float height)>();
            for (int k = 0; k < 6; k++)
            {
                float ap = 7.0f + k * 1.05f, h = -.92f + .48f * (k + 1);
                tiers.Add((ap, h));
                Mesh(a.root, "Stand tier " + k, Ring(Arena.VertexRadius(ap), Arena.VertexRadius(ap + 1.05f), h), standMat, false);
                Mesh(a.root, "Stand riser " + k, Wall(Arena.VertexRadius(ap), h - .48f, h), riserMat, false);
            }
            a.crowd = new CrowdRenderer(a.root, mats, tiers);
            // owner's crowd photo on the back wall behind the stands
            var crowdTex = Resources.Load<Texture2D>("Octagon/UI/crowd");
            if (crowdTex != null)
            {
                var backMat = mats.Get(MaterialLibrary.Kind.Unlit, new Color(.36f, .36f, .42f), 0, crowdTex, new Vector2(1, 1));
                Mesh(a.root, "Crowd back wall", Wall(Arena.VertexRadius(13.4f), -.92f + .48f * 6, 7.4f), backMat, false);
            }

            // lighting rig: one shadowed key, coloured unshadowed spots, emissive panels
            var trussMat = mats.Lit(new Color(.12f, .12f, .13f), .5f);
            var panelMat = mats.Get(MaterialLibrary.Kind.Unlit, new Color(1f, .97f, .9f) * 5f); // HDR: the rig glows through bloom
            for (int i = 0; i < 8; i++)
            {
                float ang = (i + .5f) * Mathf.PI / 4f;
                Vector3 p = new Vector3(Mathf.Sin(ang), 0, Mathf.Cos(ang)) * 3.6f + Vector3.up * 6.4f;
                var beam = OctagonUtil.Primitive(PrimitiveType.Cube, "Truss", a.root, trussMat, false);
                beam.transform.position = p;
                beam.transform.rotation = Quaternion.LookRotation(CombatGeometry.RightOf(new Vector3(Mathf.Sin(ang), 0, Mathf.Cos(ang))));
                beam.transform.localScale = new Vector3(.25f, .25f, 3.0f);
                var lamp = OctagonUtil.Primitive(PrimitiveType.Cube, "Light panel", a.root, panelMat, false);
                lamp.transform.position = p - Vector3.up * .16f;
                lamp.transform.rotation = beam.transform.rotation;
                lamp.transform.localScale = new Vector3(.5f, .05f, 1.6f);
            }
            var hang = OctagonUtil.Primitive(PrimitiveType.Cube, "Centre-hung board", a.root, mats.Lit(new Color(.04f, .04f, .05f), .4f), false);
            hang.transform.position = new Vector3(0, 7.4f, 0);
            hang.transform.localScale = new Vector3(2.6f, 1.1f, 2.6f);
            var boardTex = Resources.Load<Texture2D>("Octagon/UI/board");
            var boardMat = boardTex != null ? mats.Get(MaterialLibrary.Kind.Unlit, Color.white, 0, boardTex) : null;
            for (int i = 0; i < 4; i++)
            {
                Quaternion r = Quaternion.Euler(0, i * 90, 0);
                if (boardMat != null)
                {
                    var face = OctagonUtil.Primitive(PrimitiveType.Quad, "Board screen", a.root, boardMat, false);
                    face.transform.position = new Vector3(0, 7.4f, 0) + r * new Vector3(0, 0, -1.305f);
                    face.transform.rotation = r;
                    face.transform.localScale = new Vector3(2.5f, 1.05f, 1);
                }
                else Text(a.root, "OCTAGON CLASH", new Vector3(0, 7.4f, 0) + r * new Vector3(0, 0, -1.31f), r, .2f, new Color(.95f, .96f, 1f));
            }

            var keyGo = new GameObject("Key light (main, shadowed)");
            keyGo.transform.SetParent(a.root, false);
            keyGo.transform.rotation = Quaternion.Euler(72f, 28f, 0);
            a.key = keyGo.AddComponent<Light>();
            a.key.type = LightType.Directional;
            a.key.color = new Color(1f, .96f, .90f);
            a.key.intensity = 1.4f;
            a.key.shadowStrength = .85f;
            for (int i = 0; i < 4; i++)
            {
                float ang = (i * 90 + 45) * Mathf.Deg2Rad;
                var go = new GameObject("Rig spot " + i);
                go.transform.SetParent(a.root, false);
                go.transform.position = new Vector3(Mathf.Sin(ang) * 4.6f, 6.2f, Mathf.Cos(ang) * 4.6f);
                go.transform.LookAt(new Vector3(0, .9f, 0));
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot; l.spotAngle = 62; l.innerSpotAngle = 30; l.range = 14;
                l.intensity = i % 2 == 0 ? 9f : 6f;
                l.color = i % 2 == 0 ? new Color(.84f, .90f, 1f) : new Color(1f, .86f, .74f);
                l.shadows = LightShadows.None;
                a.spots.Add(l);
            }
            a.ApplyQuality(quality);
            return a;
        }

        // ---------------------------------------------------------------- textures
        static float Hash(int x, int y) { unchecked { int h = x * 374761393 + y * 668265263; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }

        static float OctagonSdf(Vector2 p, float apothem)
        {
            float best = -1e9f;
            for (int i = 0; i < 8; i++)
            {
                float ang = (i + .5f) * Mathf.PI / 4f;
                best = Mathf.Max(best, p.x * Mathf.Sin(ang) + p.y * Mathf.Cos(ang) - apothem);
            }
            return best;
        }

        /// <summary>Canvas with an original emblem: nested octagon rings and two crossing "clash" strokes.</summary>
        public static Texture2D MatTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Octagon canvas (generated)", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            var px = new Color32[size * size];
            float fenceV = Arena.VertexRadius(Arena.FenceApothem) + .05f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // UV (0..1) maps to world x/z in [-fenceV, fenceV]
                Vector2 w = new Vector2((x + .5f) / size * 2 - 1, (y + .5f) / size * 2 - 1) * fenceV;
                float n = Hash(x, y) * .035f + Hash(x / 3, y / 3) * .03f;
                Color c = Canvas * (1f - n);
                float edge = OctagonSdf(w, Arena.FenceApothem);
                if (edge > -.55f) c = Color.Lerp(c, new Color(.16f, .18f, .23f), Mathf.Clamp01((edge + .55f) / .05f));
                float r1 = Mathf.Abs(OctagonSdf(w, 1.55f)), r2 = Mathf.Abs(OctagonSdf(w, 1.22f));
                if (r1 < .045f) c = Color.Lerp(c, Accent, .85f);
                if (r2 < .025f) c = Color.Lerp(c, new Color(.18f, .2f, .26f), .8f);
                // crossing strokes inside the emblem
                if (OctagonSdf(w, 1.12f) < 0)
                {
                    float s1 = Mathf.Abs(w.x * .7071f - w.y * .7071f), s2 = Mathf.Abs(w.x * .7071f + w.y * .7071f);
                    if (s1 < .11f) c = Color.Lerp(c, Accent, .9f);
                    if (s2 < .11f) c = Color.Lerp(c, Accent2, .9f);
                    if (w.magnitude < .22f) c = Color.Lerp(c, new Color(.95f, .95f, .97f), .9f);
                }
                // corner logo marks at four mat positions
                for (int k = 0; k < 4; k++)
                {
                    float ang = (k * 90 + 45) * Mathf.Deg2Rad;
                    Vector2 cpos = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * 3.1f;
                    if (Mathf.Abs(OctagonSdf(w - cpos, .34f)) < .03f) c = Color.Lerp(c, new Color(.25f, .27f, .33f), .7f);
                }
                px[y * size + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>Chain-link: two families of wires at ±45° form diamonds standing on their points, with an over/under weave.</summary>
        public static Texture2D ChainLink(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Chain link (generated)", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color32[size * size];
            const int cells = 4;
            float cell = size / (float)cells;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) / cell, v = (y + .5f) / cell;
                float d1 = Mathf.Abs(Frac((u + v) * .5f) - .5f) * 2f;   // wire family A (/)
                float d2 = Mathf.Abs(Frac((u - v) * .5f) - .5f) * 2f;   // wire family B (\)
                float w = .10f;
                float a1 = Mathf.Clamp01((w - Mathf.Min(d1, 1 - d1) * 1f) / .04f);
                float a2 = Mathf.Clamp01((w - Mathf.Min(d2, 1 - d2) * 1f) / .04f);
                float alpha = Mathf.Max(a1, a2);
                // over/under: alternate which wire is on top at crossings
                bool aTop = ((Mathf.FloorToInt(u) + Mathf.FloorToInt(v)) & 1) == 0;
                float shade = a1 > 0 && a2 > 0 ? (aTop ? .85f : .6f) : .75f;
                byte g = (byte)(255 * shade);
                px[y * size + x] = new Color32(g, g, g, (byte)(alpha * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        static float Frac(float f) => f - Mathf.Floor(f);

        // ---------------------------------------------------------------- meshes
        static GameObject Mesh(Transform parent, string name, Mesh mesh, Material mat, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        /// <summary>
        /// The owner's mat art is a flat-top octagon (outer edge at ~0.453 of the width from the centre); the arena octagon is
        /// vertex-up. Rotate 22.5° and scale so the art's octagon border sits on the fence line, reading upright from the broadcast side (-Z).
        /// </summary>
        static void MapOwnerMat(Mesh m)
        {
            const float artApothem = .453f;
            float k = artApothem / Arena.FenceApothem;
            var rot = Quaternion.Euler(0, 22.5f, 0);
            var v = m.vertices; var uv = m.uv;
            for (int i = 0; i < 9; i++)
            {
                var p = rot * v[i];
                uv[i] = new Vector2(p.x * k + .5f, p.z * k + .5f);
            }
            m.uv = uv;
        }

        static Vector3 Vtx(int i, float r) { float a = i * Mathf.PI / 4f; return new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r); }

        static Mesh Prism(float r, float top, float bottom, bool uvTop)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            v.Add(new Vector3(0, top, 0)); uv.Add(new Vector2(.5f, .5f));
            for (int i = 0; i < 8; i++) { var p = Vtx(i, r); p.y = top; v.Add(p); uv.Add(uvTop ? new Vector2(p.x / (2 * r) + .5f, p.z / (2 * r) + .5f) : Vector2.zero); }
            for (int i = 0; i < 8; i++) { t.Add(0); t.Add(1 + i); t.Add(1 + (i + 1) % 8); }
            for (int i = 0; i < 8; i++)
            {
                int b = v.Count;
                var p0 = Vtx(i, r); var p1 = Vtx(i + 1, r);
                v.Add(new Vector3(p0.x, top, p0.z)); v.Add(new Vector3(p1.x, top, p1.z));
                v.Add(new Vector3(p1.x, bottom, p1.z)); v.Add(new Vector3(p0.x, bottom, p0.z));
                uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
                t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2);
            }
            return Finish("Octagon prism", v, uv, t);
        }

        static Mesh Ring(float r0, float r1, float y)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i < 8; i++)
            {
                int b = v.Count;
                var a0 = Vtx(i, r0); var a1 = Vtx(i + 1, r0); var b0 = Vtx(i, r1); var b1 = Vtx(i + 1, r1);
                a0.y = a1.y = b0.y = b1.y = y;
                v.Add(a0); v.Add(a1); v.Add(b1); v.Add(b0);
                uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
                t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2);
            }
            return Finish("Octagon ring", v, uv, t);
        }

        static Mesh Wall(float r, float y0, float y1)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i < 8; i++)
            {
                int b = v.Count;
                var p0 = Vtx(i, r); var p1 = Vtx(i + 1, r);
                v.Add(new Vector3(p0.x, y0, p0.z)); v.Add(new Vector3(p1.x, y0, p1.z)); v.Add(new Vector3(p1.x, y1, p1.z)); v.Add(new Vector3(p0.x, y1, p0.z));
                uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
                // faces inward (toward the cage)
                t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3);
            }
            return Finish("Octagon wall", v, uv, t);
        }

        static Mesh Disc(float r, int seg, float y)
        {
            var v = new List<Vector3> { new Vector3(0, y, 0) }; var uv = new List<Vector2> { Vector2.zero }; var t = new List<int>();
            for (int i = 0; i <= seg; i++) { float a = i * Mathf.PI * 2 / seg; v.Add(new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r)); uv.Add(Vector2.zero); }
            for (int i = 0; i < seg; i++) { t.Add(0); t.Add(1 + i); t.Add(2 + i); }
            return Finish("Floor disc", v, uv, t);
        }

        /// <summary>Double-sided fence panel. UVs are in metres / tile so the diamonds keep their real size on every panel.</summary>
        static Mesh FencePanel(Vector3 p0, Vector3 p1, float y0, float y1, float tile)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            float len = (p1 - p0).magnitude, h = y1 - y0;
            for (int side = 0; side < 2; side++)
            {
                int b = v.Count;
                v.Add(p0 + Vector3.up * y0); v.Add(p1 + Vector3.up * y0); v.Add(p1 + Vector3.up * y1); v.Add(p0 + Vector3.up * y1);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(len / tile, 0)); uv.Add(new Vector2(len / tile, h / tile)); uv.Add(new Vector2(0, h / tile));
                if (side == 0) { t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2); }
                else { t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3); }
            }
            return Finish("Fence panel", v, uv, t);
        }

        static Mesh Finish(string name, List<Vector3> v, List<Vector2> uv, List<int> t)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static GameObject Text(Transform parent, string text, Vector3 pos, Quaternion rot, float height, Color color)
        {
            var go = new GameObject("Sign: " + text);
            go.transform.SetParent(parent, false);
            go.transform.position = pos; go.transform.rotation = rot;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.fontSize = 96; tm.characterSize = height * 10f / tm.fontSize; // TextMesh glyph height = fontSize × characterSize × 0.1 tm.color = color; tm.fontStyle = FontStyle.Bold;
            var font = OctagonFonts.Default;
            if (font != null)
            {
                tm.font = font;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = font.material;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }
    }

    /// <summary>Instanced crowd with three LOD tiers (bodies near, billboards far). Density follows the quality preset.</summary>
    public sealed class CrowdRenderer
    {
        readonly List<Matrix4x4>[] near = { new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>() };
        readonly List<Matrix4x4>[] far = { new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>() };
        readonly List<Vector4> seats = new List<Vector4>(); // xyz + tier
        readonly Material[] mats = new Material[3];
        readonly Mesh body, card;
        readonly Matrix4x4[] buffer = new Matrix4x4[1023];
        float excite, timer;
        QualityPreset density = QualityPreset.Balanced;
        readonly GameObject meshHolder;

        public int Visible { get; private set; }

        public CrowdRenderer(Transform parent, MaterialLibrary lib, List<(float apothem, float height)> tiers)
        {
            meshHolder = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body = meshHolder.GetComponent<MeshFilter>().sharedMesh;
            OctagonUtil.Kill(meshHolder);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            card = q.GetComponent<MeshFilter>().sharedMesh;
            OctagonUtil.Kill(q);
            Color[] shirts = { new Color(.16f, .17f, .22f), new Color(.30f, .12f, .13f), new Color(.20f, .24f, .30f) };
            for (int i = 0; i < 3; i++) mats[i] = lib.Get(MaterialLibrary.Kind.LitInstanced, shirts[i], .1f);
            for (int k = 0; k < tiers.Count; k++)
            {
                float ap = tiers[k].apothem + .45f;
                float r = Arena.VertexRadius(ap);
                for (int side = 0; side < 8; side++)
                {
                    Vector3 p0 = new Vector3(Mathf.Sin(side * Mathf.PI / 4), 0, Mathf.Cos(side * Mathf.PI / 4)) * r;
                    Vector3 p1 = new Vector3(Mathf.Sin((side + 1) * Mathf.PI / 4), 0, Mathf.Cos((side + 1) * Mathf.PI / 4)) * r;
                    int n = Mathf.FloorToInt((p1 - p0).magnitude / .62f);
                    for (int j = 1; j < n; j++)
                    {
                        Vector3 p = Vector3.Lerp(p0, p1, j / (float)n);
                        p.y = tiers[k].height;
                        seats.Add(new Vector4(p.x, p.y, p.z, k));
                    }
                }
            }
            Rebuild(0);
        }

        public void SetDensity(QualityPreset q) { density = q; Rebuild(0); }
        public void Excite(float amount) { excite = Mathf.Min(1.5f, excite + amount); }

        void Rebuild(float t)
        {
            foreach (var l in near) l.Clear();
            foreach (var l in far) l.Clear();
            int maxTierNear = density == QualityPreset.Performance ? 1 : density == QualityPreset.Balanced ? 2 : 3;
            int maxTier = density == QualityPreset.Performance ? 3 : density == QualityPreset.Balanced ? 4 : 5;
            float keep = density == QualityPreset.Performance ? .55f : density == QualityPreset.Balanced ? .8f : 1f;
            Visible = 0;
            for (int i = 0; i < seats.Count; i++)
            {
                var s = seats[i];
                int tier = (int)s.w;
                if (tier > maxTier) continue;
                float h = Hash(i);
                if (h > keep) continue;
                float bounce = Mathf.Max(0, Mathf.Sin(t * (6f + h * 3f) + h * 20f)) * (.03f + excite * .10f);
                Vector3 p = new Vector3(s.x, s.y + .55f + bounce, s.z);
                Quaternion face = Quaternion.LookRotation(-CombatGeometry.Flat(p).normalized);
                int m = Mathf.FloorToInt(Hash(i * 7 + 3) * 2.999f);
                if (tier <= maxTierNear) near[m].Add(Matrix4x4.TRS(p, face, new Vector3(.42f, .52f + h * .08f, .32f)));
                else far[m].Add(Matrix4x4.TRS(p + Vector3.up * .1f, face * Quaternion.Euler(0, 180, 0), new Vector3(.45f, 1.05f + h * .15f, 1)));
                Visible++;
            }
        }

        static float Hash(int i) { unchecked { int h = i * 1103515245 + 12345; h ^= h >> 15; h *= 668265263; return ((h >> 8) & 0xffff) / 65535f; } }

        public void Render(float dt, float time)
        {
            timer -= dt;
            excite = Mathf.MoveTowards(excite, 0, dt * .35f);
            if (timer <= 0) { timer = .1f; Rebuild(time); }
            for (int m = 0; m < 3; m++)
            {
                Draw(body, mats[m], near[m]);
                Draw(card, mats[m], far[m]);
            }
        }

        void Draw(Mesh mesh, Material mat, List<Matrix4x4> list)
        {
            if (mat == null || list.Count == 0) return;
            var rp = new RenderParams(mat) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
            for (int start = 0; start < list.Count; start += buffer.Length)
            {
                int n = Mathf.Min(buffer.Length, list.Count - start);
                list.CopyTo(start, buffer, 0, n);
                Graphics.RenderMeshInstanced(rp, mesh, 0, buffer, n);
            }
        }

        public void Dispose() { }
    }
}
