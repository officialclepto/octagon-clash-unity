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
        /// <summary>Build 007: the owner's arena and cage models (null when they are not in the build).</summary>
        public Venue venue;
        /// <summary>Build 007: a follow spot for the walkouts (off during the fight).</summary>
        public Light followSpot;
        public const float FollowSpotPower = 26f;
        /// <summary>Build 009: the shadowed key light over the cage: degrees above the canvas (72 before), the way it shines seen from above (28 before: from the left
        /// of the broadcast camera; now from its right, as in the owner's reference picture, so the face of the fighter on the left and the back of the one on the
        /// right are in the light), and its strength (1.4 before).</summary>
        public const float KeyElevation = 58f, KeyHeading = -34f, KeyPower = 1.55f;
        /// <summary>Build 009: what the canvas gives back of the light. White paint in white light was brighter than the picture can show: the print, the
        /// shadows and the dirt on it burnt out, and the fighters stood on a sheet of paper.</summary>
        public static readonly Color CanvasTint = new Color(.83f, .83f, .84f);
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

        /// <summary>The mat texture was made at runtime (Build 007 printed centre logo) and is ours to free.</summary>
        public bool ownsMatTexture;

        public void Dispose()
        {
            crowd?.Dispose();
            venue?.Dispose();
            if (root != null) OctagonUtil.Kill(root.gameObject);
            if (ownsMatTexture && matTexture != null) { OctagonUtil.Kill(matTexture); matTexture = null; }
        }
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
            // Build 007: the owner's arena and cage models bring the platform, stairs, posts, padded rails, walkout ramps and
            // screens; the game keeps its own printed mat, chain-link fence (with the camera fade), crowd and lighting rig
            a.venue = Venue.Load(a.root, quality == QualityPreset.Quality); // the cage in the shadow map only there: 70k triangles for a few thin lines
            bool venue = a.venue != null;
            float floorY = venue ? Venue.FloorY - .01f : -.92f;

            // floor and platform
            var floorMat = mats.Lit(new Color(.035f, .04f, .05f), .1f);
            Mesh(a.root, "Arena floor", Disc(venue ? 36f : 26f, 48, floorY), floorMat, false);
            if (!venue)
            {
                Mesh(a.root, "Platform skirt", Prism(fenceV + 1.0f, -.04f, -.92f, false), mats.Lit(Navy, .3f), false);
                Mesh(a.root, "Apron", Ring(fenceV + .05f, fenceV + 1.0f, -.005f), mats.Lit(new Color(.09f, .10f, .13f), .2f), false);
            }

            // owner's canvas art (Motor City MMA mat, flat-top octagon) or the generated fallback
            var ownerMat = Resources.Load<Texture2D>("Octagon/UI/mat");
            var printed = ownerMat != null ? PrintedMat(ownerMat) : null;
            if (printed != null) { a.ownsMatTexture = true; Resources.UnloadAsset(ownerMat); ownerMat = printed; }
            a.matTexture = ownerMat != null ? ownerMat : MatTexture(1024);
            a.matMaterial = mats.Get(MaterialLibrary.Kind.Lit, Arena.CanvasTint, .30f, a.matTexture);
            // with the venue the mat ends at the fence line (the cage model's apron starts there) and sits 2 mm over the
            // model's floor so the two never z-fight
            var matMesh = Prism(venue ? fenceV : fenceV + .05f, venue ? .002f : 0f, -.04f, true);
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
            var bannerTex = venue ? null : Resources.Load<Texture2D>("Octagon/UI/banner");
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
            var fenceMat = mats.Get(MaterialLibrary.Kind.Cutout, new Color(.05f, .05f, .056f), .25f, a.fenceTexture, new Vector2(1, 1));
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
                var panel = Mesh(a.root, "Fence panel " + i, venue ? FencePanel(p0, p1, Venue.FenceBottom, Venue.FenceTop, .30f) : FencePanel(p0, p1, .16f, 1.86f, .30f), fenceMat, false);
                a.fencePanels.Add(panel.GetComponent<Renderer>());
                a.fenceNormals.Add(FightSim.WallNormal(i));
                if (venue) continue; // the cage model has the posts and padded rails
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

            // stands (Build 007: with the venue they rise steeply from the arena floor beyond its barriers and screen stages)
            var standMat = mats.Lit(Navy, .15f);
            var riserMat = mats.Lit(new Color(.03f, .035f, .05f), .1f);
            var tiers = new List<(float apothem, float height, int skip)>();
            int tierCount = venue ? 8 : 6;
            float firstAp = venue ? 12.6f : 7.0f, depth = venue ? 1.0f : 1.05f, rise = venue ? .62f : .48f;
            for (int k = 0; k < tierCount; k++)
            {
                float ap = firstAp + k * depth, h = floorY + rise * (k + 1);
                int skip = venue && k < 2 ? Venue.ScreenStageSides : 0;
                tiers.Add((ap, h, skip));
                // a low wall in front of every row, with a rail on it: people sit behind something (their figures have no legs)
                const float front = .44f;
                var rail = Ring(Arena.VertexRadius(ap), Arena.VertexRadius(ap + .08f), h + front, skip);
                Mesh(a.root, "Stand tier " + k, Joined(Ring(Arena.VertexRadius(ap), Arena.VertexRadius(ap + depth), h, skip), rail), standMat, false);
                Mesh(a.root, "Stand riser " + k, Wall(Arena.VertexRadius(ap), h - rise, h + front, skip), riserMat, false);
            }
            // Build 009: behind the last row the arena goes on as a painting (Tools/make_bowl.py): two more decks full of people, the LED ribbon, tunnels, the
            // roof's lamps in the haze. Above the fence there was only black. One quad a side; the picture goes round twice.
            Renderer bowl = null;
            var bowlTex = Resources.Load<Texture2D>("Octagon/Arena/bowl");
            if (bowlTex != null)
            {
                float backAp = firstAp + tierCount * depth + .4f, drop = floorY + rise * tierCount - 2.70f; // painted for the venue's stands, whose last row is 2.7 m up
                bowl = Mesh(a.root, "Bowl (painted decks)", Panorama(Arena.VertexRadius(backAp), 1.7f + drop, 15f + drop, 4), mats.Get(MaterialLibrary.Kind.Unlit, Color.white, 0, bowlTex), false).GetComponent<Renderer>();
            }
            a.crowd = new CrowdRenderer(a.root, mats, tiers, bowl);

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
            // Build 009 (the owner's reference picture): lower and stronger, nearly white. At 72 degrees the fighters' shadows were short
            // and mostly behind them, and the rig spots (no shadows) washed out what was left: they floated on the canvas.
            keyGo.transform.rotation = Quaternion.Euler(Arena.KeyElevation, Arena.KeyHeading, 0);
            a.key = keyGo.AddComponent<Light>();
            a.key.type = LightType.Directional;
            a.key.color = new Color(1f, .985f, .965f);
            a.key.intensity = Arena.KeyPower;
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
                l.intensity = i % 2 == 0 ? 6.5f : 4.5f; // Build 009: 9 and 6; the key carries the shape now
                l.color = i % 2 == 0 ? new Color(.84f, .90f, 1f) : new Color(1f, .90f, .80f);
                l.shadows = LightShadows.None;
                a.spots.Add(l);
            }
            if (venue)
            {
                // walkout follow spot (the director aims it at the walking fighter)
                var fs = new GameObject("Walkout follow spot");
                fs.transform.SetParent(a.root, false);
                a.followSpot = fs.AddComponent<Light>();
                a.followSpot.type = LightType.Spot; a.followSpot.spotAngle = 26; a.followSpot.innerSpotAngle = 12; a.followSpot.range = 22;
                a.followSpot.intensity = Arena.FollowSpotPower; a.followSpot.color = new Color(1f, .95f, .86f);
                a.followSpot.shadows = LightShadows.None;
                a.followSpot.enabled = false;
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

        /// <summary>
        /// Build 007: the owner's centre logo sits on a solid black disc about 3 m across, and on the lit canvas it read as a
        /// big dark circle the fighters stood in. Real octagon canvases are screen-printed: the ink sits in the weave, solid
        /// black prints as a deep charcoal wash and the canvas shows through. Re-ink the centre disc of a runtime copy (the
        /// owner's file is not touched). Returns null if the copy cannot be made, and the original art is used.
        /// </summary>
        static Texture2D PrintedMat(Texture2D src)
        {
            int size = Mathf.Clamp(Mathf.Max(src.width, src.height), 256, 2048);
            RenderTexture rt = null;
            var prev = RenderTexture.active;
            try
            {
                rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
                { name = "Canvas mat (printed centre logo)", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4, filterMode = FilterMode.Trilinear };
                tex.ReadPixels(new Rect(0, 0, size, size), 0, 0, false);
                RenderTexture.active = prev;
                var px = tex.GetPixels32();
                PrintCentre(px, size);
                Wear(px, size);
                tex.SetPixels32(px);
                tex.Apply(true, true); // upload with mipmaps and drop the CPU copy
                return tex;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Octagon] printed mat skipped: " + e.Message);
                RenderTexture.active = prev;
                return null;
            }
            finally { if (rt != null) RenderTexture.ReleaseTemporary(rt); }
        }

        /// <summary>Build 009: what a season of fights leaves on the canvas (scuffs, foot marks, smudges, old stains, dirt along the fence: a grey picture made by
        /// Tools/make_canvas_wear.py), multiplied into the print. Skipped when the picture is missing.</summary>
        static void Wear(Color32[] px, int size)
        {
            var map = Resources.Load<Texture2D>("Octagon/Arena/canvas_wear");
            if (map == null) return;
            const int n = 1024;
            var rt = RenderTexture.GetTemporary(n, n, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(map, rt);
            RenderTexture.active = rt;
            var small = new Texture2D(n, n, TextureFormat.RGBA32, false, false);
            small.ReadPixels(new Rect(0, 0, n, n), 0, 0, false);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            var wear = small.GetPixels32();
            OctagonUtil.Kill(small); Resources.UnloadAsset(map);
            int step = n * 256 / size; // the wear's pixels for one of the mat's, in 256ths
            for (int y = 0; y < size; y++)
            {
                int wy = Mathf.Max(0, y * step + step / 2 - 128), y0 = Mathf.Min(n - 1, wy >> 8), y1 = Mathf.Min(n - 1, y0 + 1), fy = wy & 255;
                for (int x = 0; x < size; x++)
                {
                    int wx = Mathf.Max(0, x * step + step / 2 - 128), x0 = Mathf.Min(n - 1, wx >> 8), x1 = Mathf.Min(n - 1, x0 + 1), fx = wx & 255;
                    int low = wear[y0 * n + x0].r * (256 - fx) + wear[y0 * n + x1].r * fx, high = wear[y1 * n + x0].r * (256 - fx) + wear[y1 * n + x1].r * fx;
                    int k = (low * (256 - fy) + high * fy) >> 16, i = y * size + x; // 0..255
                    var p = px[i];
                    // dirt is a little warm, and dark ink hides most of it
                    p.r = (byte)(p.r * (k + 3 > 255 ? 255 : k + 3) / 255); p.g = (byte)(p.g * k / 255); p.b = (byte)(p.b * (k < 6 ? 0 : k - (255 - k) / 14) / 255);
                    px[i] = p;
                }
            }
        }

        /// <summary>Canvas colour sampled off the art; the logo disc (radius .168 of the width) is re-inked over it.</summary>
        public static void PrintCentre(Color32[] px, int size)
        {
            float cr = 0, cg = 0, cb = 0; int n = 0;
            for (int k = 0; k < 16; k++)
            {
                int x = (int)(size * (.24f + .02f * (k % 4))), y = (int)(size * (.44f + .04f * (k / 4)));
                var c = px[y * size + x]; cr += c.r; cg += c.g; cb += c.b; n++;
            }
            float canR = cr / n, canG = cg / n, canB = cb / n;
            float cx = size * .5f, rDisc = size * .168f;
            int y0 = Mathf.Max(0, (int)(cx - rDisc) - 1), y1 = Mathf.Min(size - 1, (int)(cx + rDisc) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = y0; x <= y1; x++)
                {
                    float dx = x - cx, dy = y - cx, r = Mathf.Sqrt(dx * dx + dy * dy) / rDisc;
                    if (r > 1f) continue;
                    int i = y * size + x;
                    var p = px[i];
                    float pr = p.r / 255f, pg = p.g / 255f, pb = p.b / 255f;
                    float lum = pr * .3f + pg * .59f + pb * .11f;
                    float sat = Mathf.Max(pr, Mathf.Max(pg, pb)) - Mathf.Min(pr, Mathf.Min(pg, pb));
                    // solid black prints as a deep charcoal; colours and highlights keep nearly all their ink
                    float ink = Mathf.Lerp(.80f, .96f, Mathf.Clamp01(sat * 2.4f + lum * .7f));
                    // weave and wear: fine cloth grain plus a few scuffed patches where fighters plant their feet
                    float grain = Hash(x, y) - .5f;
                    float scuff = Mathf.PerlinNoise(x * 9f / size, y * 9f / size);
                    ink *= 1f - .10f * grain - Mathf.Clamp01((scuff - .55f) * 1.6f) * .30f;
                    ink *= Mathf.Clamp01((1f - r) / .035f); // soft printed edge instead of a cut disc
                    p.r = (byte)Mathf.Clamp(canR + (p.r - canR) * ink, 0, 255);
                    p.g = (byte)Mathf.Clamp(canG + (p.g - canG) * ink, 0, 255);
                    p.b = (byte)Mathf.Clamp(canB + (p.b - canB) * ink, 0, 255);
                    px[i] = p;
                }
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

        static Mesh Ring(float r0, float r1, float y, int skipSides = 0)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i < 8; i++)
            {
                if ((skipSides & (1 << i)) != 0) continue;
                int b = v.Count;
                var a0 = Vtx(i, r0); var a1 = Vtx(i + 1, r0); var b0 = Vtx(i, r1); var b1 = Vtx(i + 1, r1);
                a0.y = a1.y = b0.y = b1.y = y;
                v.Add(a0); v.Add(a1); v.Add(b1); v.Add(b0);
                uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
                t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2);
            }
            return Finish("Octagon ring", v, uv, t);
        }

        static Mesh Wall(float r, float y0, float y1, int skipSides = 0)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i < 8; i++)
            {
                if ((skipSides & (1 << i)) != 0) continue;
                int b = v.Count;
                var p0 = Vtx(i, r); var p1 = Vtx(i + 1, r);
                v.Add(new Vector3(p0.x, y0, p0.z)); v.Add(new Vector3(p1.x, y0, p1.z)); v.Add(new Vector3(p1.x, y1, p1.z)); v.Add(new Vector3(p0.x, y1, p0.z));
                uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
                // faces inward, toward the cage (until Build 009 it faced outward, so nobody ever saw the walls before the rows or the picture behind them)
                t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2);
            }
            return Finish("Octagon wall", v, uv, t);
        }

        /// <summary>A wall round the arena that faces the cage, with one picture going round it: `sides` of the eight to a picture.</summary>
        static Mesh Panorama(float r, float y0, float y1, int sides)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i < 8; i++)
            {
                int b = v.Count; float u0 = i / (float)sides, u1 = (i + 1) / (float)sides;
                var p0 = Vtx(i, r); var p1 = Vtx(i + 1, r);
                v.Add(new Vector3(p0.x, y0, p0.z)); v.Add(new Vector3(p1.x, y0, p1.z)); v.Add(new Vector3(p1.x, y1, p1.z)); v.Add(new Vector3(p0.x, y1, p0.z));
                uv.Add(new Vector2(u0, 0)); uv.Add(new Vector2(u1, 0)); uv.Add(new Vector2(u1, 1)); uv.Add(new Vector2(u0, 1));
                t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2);
            }
            return Finish("Panorama", v, uv, t);
        }

        /// <summary>Two meshes in one, to draw them with one call; the parts are thrown away.</summary>
        static Mesh Joined(Mesh a, Mesh b)
        {
            var m = new Mesh { name = a.name };
            m.CombineMeshes(new[] { new CombineInstance { mesh = a }, new CombineInstance { mesh = b } }, true, false);
            OctagonUtil.Kill(a); OctagonUtil.Kill(b);
            return m;
        }

        static Mesh Disc(float r, int seg, float y)
        {
            var v = new List<Vector3> { new Vector3(0, y, 0) }; var uv = new List<Vector2> { Vector2.zero }; var t = new List<int>();
            for (int i = 0; i <= seg; i++) { float a = i * Mathf.PI * 2 / seg; v.Add(new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r)); uv.Add(Vector2.zero); }
            for (int i = 0; i < seg; i++) { t.Add(0); t.Add(1 + i); t.Add(2 + i); }
            return Finish("Floor disc", v, uv, t);
        }

        /// <summary>Double-sided fence panel. UVs are in metres / tile so the diamonds keep their real size on every panel.</summary>
        /// <summary>Build 017: a grid, not one quad, so that FenceFlex can bulge it where a body presses (both faces: the chain-link is see-through).</summary>
        static Mesh FencePanel(Vector3 p0, Vector3 p1, float y0, float y1, float tile)
        {
            const int Cols = 12, Rows = 8;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            float len = (p1 - p0).magnitude, h = y1 - y0;
            for (int side = 0; side < 2; side++)
            {
                int b = v.Count;
                for (int r = 0; r <= Rows; r++)
                    for (int c = 0; c <= Cols; c++)
                    {
                        float fx = c / (float)Cols, fy = r / (float)Rows;
                        v.Add(Vector3.Lerp(p0, p1, fx) + Vector3.up * (y0 + h * fy));
                        uv.Add(new Vector2(len * fx / tile, h * fy / tile));
                    }
                for (int r = 0; r < Rows; r++)
                    for (int c = 0; c < Cols; c++)
                    {
                        int i00 = b + r * (Cols + 1) + c, i10 = i00 + 1, i01 = i00 + Cols + 1, i11 = i01 + 1;
                        if (side == 0) { t.Add(i00); t.Add(i11); t.Add(i10); t.Add(i00); t.Add(i01); t.Add(i11); }
                        else { t.Add(i00); t.Add(i10); t.Add(i11); t.Add(i00); t.Add(i11); t.Add(i01); }
                    }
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
            tm.fontSize = 96; tm.characterSize = height * 10f / tm.fontSize; // TextMesh glyph height = fontSize × characterSize × 0.1
            tm.color = color; tm.fontStyle = FontStyle.Bold;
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

    /// <summary>Build 009: the house. Every seat holds a picture of a real figure: 48 people in street clothes, each sitting and cheering, rendered from the game's
    /// own bodies by Tools/make_crowd.py. All of them are one mesh and one draw call with four triangles each (the lathe-turned dolls of Build 007 took up to 250, in dozens
    /// of calls, and looked like dolls). They turn to the lens, jump up with the arms in the air when something happens and sit down again. The painted decks behind them
    /// share the house lights.</summary>
    public sealed class CrowdRenderer
    {
        /// <summary>The sheet of people: each person's two pictures side by side, calm and cheering, from the top left.</summary>
        const int Columns = 16, Rows = 6, People = Columns * Rows / 2, SheetWide = 2048, SheetTall = 1024, CellPixels = 170;
        /// <summary>What one picture shows, in metres: its width and height, and how far over the floor of a standing person it starts.</summary>
        const float CellWide = 1.069f, CellTall = 1.42f, CellFrom = .93f;
        /// <summary>How much lower somebody sits than they stand, and how much lower a standing row looks (nobody stands up straight with the arms up).</summary>
        const float Sitting = .60f, OnTheirFeet = .16f;
        /// <summary>The hem of the shirt drawn on down to the floor (four corners, dark at once), then the picture (four).</summary>
        const int Corners = 8;

        struct Seat
        {
            public Vector3 at;
            public float luck, tall, phase, up;
            public int person; public bool turned;
            public Color32 light, dim, dark;
        }

        readonly Seat[] seats;
        readonly Vector3[] at; readonly Vector2[] uv; readonly Color32[] tint;
        readonly Mesh mesh;
        readonly MeshRenderer people;
        readonly Material peopleMat, bowlMat;
        readonly bool stocked;
        float excite, timer, since, house = 1f;
        Vector3 seenFrom;
        QualityPreset density = QualityPreset.Balanced;

        /// <summary>How bright the people in the first row and the painted decks are (before the grade).</summary>
        public const float FrontRow = .62f, BackRow = .30f, Bowl = .52f;

        /// <summary>People drawn at the moment.</summary>
        public int Visible { get; private set; }
        /// <summary>How many of them are on their feet with the arms up.</summary>
        public int Cheering { get; private set; }
        /// <summary>The camera they are seen from (the director sets it): the pictures turn to it.</summary>
        public Transform Lens;
        /// <summary>The house lights: 1 in a fight, lower for a walkout and a finish. They fade over about a second.</summary>
        public float House = 1f;
        /// <summary>How lively the house is when nothing happens (0 to 1): some of them stand up for a walkout.</summary>
        public float Keen;
        /// <summary>All the people as they are drawn (tests).</summary>
        public Mesh Drawn => mesh;
        public Renderer DrawnBy => people;

        public CrowdRenderer(Transform parent, MaterialLibrary lib, List<(float apothem, float height, int skip)> tiers, Renderer bowl)
        {
            bowlMat = bowl != null ? bowl.sharedMaterial : null;
            var list = new List<Seat>();
            int n = 0;
            for (int k = tiers.Count - 1; k >= 0; k--) // the last row first: whoever sits in front is drawn over it
            {
                float r = Arena.VertexRadius(tiers[k].apothem + .45f), back = tiers.Count > 1 ? k / (tiers.Count - 1f) : 0f;
                for (int side = 0; side < 8; side++)
                {
                    if ((tiers[k].skip & (1 << side)) != 0) continue;
                    Vector3 p0 = new Vector3(Mathf.Sin(side * Mathf.PI / 4), 0, Mathf.Cos(side * Mathf.PI / 4)) * r;
                    Vector3 p1 = new Vector3(Mathf.Sin((side + 1) * Mathf.PI / 4), 0, Mathf.Cos((side + 1) * Mathf.PI / 4)) * r;
                    int places = Mathf.FloorToInt((p1 - p0).magnitude / .60f);
                    for (int j = 1; j < places; j++)
                    {
                        n++;
                        // every other row half a seat along, and nobody quite in line (the seats made a grid over the far fence)
                        float along = j + (k % 2) * .5f + (Hash(n * 3 + 11) - .5f) * .36f;
                        if (along >= places) continue;
                        Vector3 p = Vector3.Lerp(p0, p1, along / places); p.y = tiers[k].height;
                        // the light: less towards the back, uneven, and with the colour of the ribbon on that side (red over the red corner, blue over the blue one)
                        float lit = Mathf.Lerp(FrontRow, BackRow, back) * Mathf.Lerp(.72f, 1.18f, Hash(n * 7 + 5)), s = Mathf.Sin(2f * Mathf.Atan2(p.x, p.z));
                        var c = new Color(lit * (1f + .22f * Mathf.Max(0, -s)), lit * (.94f - .06f * Mathf.Abs(s)), lit * (1.04f + .30f * Mathf.Max(0, s)), 1f);
                        list.Add(new Seat
                        {
                            at = p, luck = Hash(n), phase = Hash(n * 13 + 5), tall = Mathf.Lerp(.95f, 1.06f, Hash(n * 5 + 1)), person = Mathf.Min(People - 1, (int)(Hash(n * 11 + 7) * People)),
                            turned = Hash(n * 17 + 3) > .5f, light = c, dim = new Color(c.r * .34f, c.g * .34f, c.b * .38f, 1f), dark = new Color(c.r * .08f, c.g * .08f, c.b * .10f, 1f)
                        });
                    }
                }
            }
            seats = list.ToArray();
            at = new Vector3[seats.Length * Corners]; uv = new Vector2[at.Length]; tint = new Color32[at.Length];
            var tri = new int[seats.Length * 12];
            for (int i = 0; i < seats.Length; i++)
                for (int q = 0; q < 2; q++)
                {
                    int t = i * 12 + q * 6, v = i * Corners + q * 4; // left below, right below, left above, right above, as the lens sees them
                    tri[t] = v; tri[t + 1] = v + 2; tri[t + 2] = v + 3; tri[t + 3] = v; tri[t + 4] = v + 3; tri[t + 5] = v + 1;
                }
            mesh = new Mesh { name = "The house (" + seats.Length + " seats)" };
            mesh.MarkDynamic();
            mesh.vertices = at; mesh.uv = uv; mesh.colors32 = tint; mesh.triangles = tri;
            mesh.bounds = new Bounds(new Vector3(0, 2f, 0), new Vector3(48f, 14f, 48f));
            var sheet = Resources.Load<Texture2D>("Octagon/Arena/people");
            stocked = sheet != null;
            if (!stocked) Debug.LogWarning("[Octagon] the stands are empty: Resources/Octagon/Arena/people is missing");
            peopleMat = lib.Get(MaterialLibrary.Kind.ParticleAlpha, Color.white, 0, stocked ? sheet : Texture2D.blackTexture);
            peopleMat.name = "People in the stands"; peopleMat.renderQueue = 2600; // before everything else that is see-through: the haze and the flashes lie over them
            var go = new GameObject("People in the stands");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            people = go.AddComponent<MeshRenderer>();
            people.sharedMaterial = peopleMat; people.shadowCastingMode = ShadowCastingMode.Off; people.receiveShadows = false;
            people.lightProbeUsage = LightProbeUsage.Off; people.reflectionProbeUsage = ReflectionProbeUsage.Off;
            people.enabled = stocked;
            Rebuild(0, 0);
            Shine();
        }

        public void SetDensity(QualityPreset q) { density = q; Rebuild(0, 0); }
        /// <summary>The head of somebody in the stands (the camera flashes come from there).</summary>
        public bool AnySeat(System.Random r, out Vector3 where)
        {
            where = default;
            if (seats.Length == 0) return false;
            var s = seats[r.Next(seats.Length)].at;
            where = new Vector3(s.x, s.y + 1.15f, s.z) - new Vector3(s.x, 0, s.z).normalized * .35f;
            return true;
        }
        public void Excite(float amount) { excite = Mathf.Min(1.5f, excite + amount); }

        /// <summary>Everybody where they are now: who stands and who sits, turned to the lens. No allocations.</summary>
        void Rebuild(float dt, float time)
        {
            Vector3 eye = Lens != null ? Lens.position : Vector3.zero;
            seenFrom = eye;
            float keep = density == QualityPreset.Performance ? .82f : .94f, share = Mathf.Max(.015f, Keen * .3f) + Mathf.Max(0f, excite - .1f) * .8f;
            Visible = Cheering = 0;
            for (int i = 0; i < seats.Length; i++)
            {
                ref var s = ref seats[i];
                int v = i * Corners;
                float ex = s.at.x - eye.x, ez = s.at.z - eye.z, d = Mathf.Sqrt(ex * ex + ez * ez);
                if (s.luck > keep || d < 1.6f) { for (int j = 0; j < Corners; j++) at[v + j] = Vector3.zero; continue; } // an empty seat, or right before the lens
                float mood = s.phase + Mathf.Floor(time * .22f + s.luck) * .618f; mood -= Mathf.Floor(mood); // others get up every few seconds
                s.up = Mathf.MoveTowards(s.up, mood < share ? 1f : 0f, dt * 6f);
                bool cheers = s.up > .5f;
                float lift = s.up * Mathf.Abs(Mathf.Sin(time * (5f + s.luck * 3f) + s.phase * 20f)) * (.04f + excite * .10f);
                float low = s.at.y + lift + (CellFrom - Mathf.Lerp(Sitting, OnTheirFeet, s.up)) * s.tall, high = low + CellTall * s.tall;
                float half = CellWide * .5f * s.tall / d, rx = ez * half, rz = -ex * half, sway = Mathf.Sin(time * (.6f + s.luck) + s.phase * 17f) * .03f;
                float x = s.at.x, z = s.at.z, topX = x + rx * sway, topZ = z + rz * sway;
                at[v] = new Vector3(x - rx, s.at.y, z - rz); at[v + 1] = new Vector3(x + rx, s.at.y, z + rz);
                at[v + 2] = at[v + 4] = new Vector3(x - rx, low, z - rz); at[v + 3] = at[v + 5] = new Vector3(x + rx, low, z + rz);
                at[v + 6] = new Vector3(topX - rx, high, topZ - rz); at[v + 7] = new Vector3(topX + rx, high, topZ + rz);
                int cell = s.person * 2 + (cheers ? 1 : 0), column = cell % Columns, row = cell / Columns;
                float u0 = (column + .008f) / Columns, u1 = (column + .992f) / Columns, vTop = 1f - (row * CellPixels + 1f) / SheetTall, vLow = 1f - ((row + 1) * CellPixels - 1.5f) / SheetTall;
                if (s.turned) { float keepU = u0; u0 = u1; u1 = keepU; }
                uv[v] = uv[v + 2] = uv[v + 4] = new Vector2(u0, vLow); uv[v + 1] = uv[v + 3] = uv[v + 5] = new Vector2(u1, vLow);
                uv[v + 6] = new Vector2(u0, vTop); uv[v + 7] = new Vector2(u1, vTop);
                tint[v] = tint[v + 1] = s.dark; tint[v + 2] = tint[v + 3] = s.dim; tint[v + 4] = tint[v + 5] = tint[v + 6] = tint[v + 7] = s.light;
                Visible++; if (cheers) Cheering++;
            }
            mesh.vertices = at; mesh.uv = uv; mesh.colors32 = tint;
        }

        /// <summary>The house lights on the people and on the painted decks.</summary>
        void Shine()
        {
            peopleMat.SetColor("_BaseColor", new Color(house, house, house, 1f));
            if (bowlMat != null) bowlMat.SetColor("_BaseColor", new Color(house * Bowl, house * Bowl, house * Bowl, 1f));
        }

        static float Hash(int i) { unchecked { int h = i * 1103515245 + 12345; h ^= h >> 15; h *= 668265263; return ((h >> 8) & 0xffff) / 65535f; } }

        bool hold;
        /// <summary>Tests only: live on, but don't show them.</summary>
        public bool Hold { get => hold; set { hold = value; people.enabled = stocked && !hold; } }

        public void Render(float dt, float time)
        {
            timer -= dt; since += dt;
            excite = Mathf.MoveTowards(excite, 0, dt * .35f);
            if (house != House) { house = Mathf.MoveTowards(house, House, dt * .8f); Shine(); }
            // ten times a second is enough for people who sit; when they jump it is thirty, and at once after a camera cut
            if (timer <= 0 || Lens != null && (Lens.position - seenFrom).sqrMagnitude > .25f) { timer = excite > .05f || Keen > 0 ? 1f / 30f : .1f; Rebuild(since, time); since = 0; }
        }

        public void Dispose() => OctagonUtil.Kill(mesh);
    }
}
