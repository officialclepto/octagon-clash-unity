using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Arena and impact effects: sweat spray off the head on clean shots, blood mist and canvas stains on heavy ones,
    /// crowd camera flashes that build with the action, haze shafts under the lighting rig and dust drifting in them, (Build 007) the soft shade
    /// where a body touches the mat, and (Build 009) the moving beams round the cage and a soft shadow for the preset without real ones.
    /// Particle systems are stepped by the director (so slow motion slows them too) and every texture is generated
    /// here: original, tiny, no licensed assets.
    /// </summary>
    public sealed class FightFx
    {
        readonly Transform root;
        readonly MaterialLibrary mats;
        readonly ParticleSystem sweat, blood, flashes, dust, puff;
        readonly Texture2D dot, soft, splat, shaft;
        readonly Material decalMat, showMat, showWhite;
        readonly List<Transform> decals = new List<Transform>();
        readonly List<Renderer> decalRenderers = new List<Renderer>();
        /// <summary>Build 008: the owner's own blood splatters (their Asset Store pack, written by Tools/local_blood.py into a git-ignored
        /// folder), in the builds made on their PC. Without them the stains are the ones drawn here.</summary>
        readonly List<Material> localStains = new List<Material>();
        public int LocalStains => localStains.Count;
        readonly List<Transform> show = new List<Transform>();
        /// <summary>Build 009: the arena's shadowed key light (the director hands it over): the soft shadow of PERFORMANCE falls the same way.</summary>
        public Light Key;
        const int Fans = 8, PerFan = 3;
        const float ShowLength = 12f;
        float showK, showT; bool showOn; Color showColour = Color.white;
        readonly List<Object> owned = new List<Object>();
        int nextDecal, decalsUsed;
        float excite, flashAcc;
        QualityPreset quality = QualityPreset.Quality;
        readonly System.Random rnd = new System.Random(11);

        /// <summary>Canvas blood stains (owner setting; on by default, mild).</summary>
        public bool Blood = true;
        public int DecalsUsed => decalsUsed;
        /// <summary>The stands: camera flashes go off in the seats.</summary>
        public CrowdRenderer Crowd;

        /// <summary>Build 007: the light show behind a finish. Fans of three beams rise from the floor around the cage and open and close,
        /// a white one between two in the winner's colour.</summary>
        public void Show(bool on, Color colour) { showOn = on; if (on) { showColour = colour; onStage = false; } }
        /// <summary>The same lamps on both sides of a screen stage, behind a fighter who walks out (a camera cut: on at once).</summary>
        public void Stage(Color colour, Vector3 at, Vector3 way) { showOn = onStage = true; showK = 1f; showColour = colour; stageAt = at; stageWay = way; }
        bool onStage; Vector3 stageAt, stageWay;
        /// <summary>How bright and how wide the lamps on the stage are: the walkout cameras stand close to them and see them without the finish's dark grade.</summary>
        public float stageGain = .85f, stageWide = 3.4f;
        /// <summary>Off at once (a camera cut: the replay shows the moments before the finish).</summary>
        public void CutShow() { showOn = false; showK = 0; foreach (var b in show) b.gameObject.SetActive(false); }
        public float ShowLevel => showK;
        public static Color RedLight => new Color(1f, .10f, .07f);
        public static Color BlueLight => new Color(.09f, .28f, 1f);
        public int LiveParticles => (sweat ? sweat.particleCount : 0) + (blood ? blood.particleCount : 0) + (flashes ? flashes.particleCount : 0) + (puff ? puff.particleCount : 0);

        public FightFx(Transform parent, MaterialLibrary library, QualityPreset q)
        {
            mats = library;
            root = new GameObject("Fight FX (particles, stains, haze)").transform;
            root.SetParent(parent, false);
            dot = Own(RadialTexture(64, 2.2f));
            soft = Own(RadialTexture(64, 1.1f));
            splat = Own(SplatTexture(128, 3));
            shaft = Own(ShaftTexture(64, 128));

            var dropMat = Own(new Material(mats.Get(MaterialLibrary.Kind.ParticleAlpha, Color.white, 0, dot)));
            var addMat = Own(new Material(mats.Get(MaterialLibrary.Kind.ParticleAdditive, Color.white, 0, dot)));
            if (addMat.HasProperty("_BaseColor")) addMat.SetColor("_BaseColor", new Color(5f, 5f, 5.3f, 1f)); // HDR so flashes bloom (particle colours are 8-bit)
            var softMat = Own(new Material(mats.Get(MaterialLibrary.Kind.ParticleAdditive, Color.white, 0, soft)));
            var puffMat = Own(new Material(mats.Get(MaterialLibrary.Kind.ParticleAlpha, Color.white, 0, soft)));

            sweat = System("Sweat spray", dropMat, 260, ParticleSystemRenderMode.Stretch, 1.1f);
            blood = System("Blood mist", dropMat, 120, ParticleSystemRenderMode.Stretch, 1.2f);
            flashes = System("Crowd camera flashes", addMat, 200, ParticleSystemRenderMode.Billboard, 0f);
            dust = System("Rig dust", softMat, 160, ParticleSystemRenderMode.Billboard, -.004f);
            puff = System("Canvas dust", puffMat, 80, ParticleSystemRenderMode.Billboard, -.05f);
            dust.GetComponent<ParticleSystemRenderer>().maxParticleSize = .0035f; // a mote right in front of the lens looked like a glowing ball
            var dm = dust.main;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(.02f, .08f);
            dm.startSize = new ParticleSystem.MinMaxCurve(.010f, .028f);
            dm.startColor = new Color(1f, .96f, .88f, .55f);
            var de = dust.emission; de.enabled = true; de.rateOverTime = 14f;
            var ds = dust.shape; ds.enabled = true; ds.shapeType = ParticleSystemShapeType.ConeVolume; ds.angle = 0f;
            ds.radius = 3.8f; ds.length = 4.5f; ds.rotation = new Vector3(-90, 0, 0); ds.position = new Vector3(0, .8f, 0);
            var dc = dust.colorOverLifetime; dc.enabled = true; dc.color = Fade(.0f, .25f, .75f);
            var pc = puff.colorOverLifetime; pc.enabled = true; pc.color = Fade(.0f, .1f, .5f);
            var ps2 = puff.sizeOverLifetime; ps2.enabled = true; ps2.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, .5f, 1, 1.6f));
            var sc = sweat.colorOverLifetime; sc.enabled = true; sc.color = Fade(0f, .05f, .7f);
            var bc = blood.colorOverLifetime; bc.enabled = true; bc.color = Fade(0f, .05f, .8f);
            var fs = flashes.sizeOverLifetime; fs.enabled = true; fs.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1, 1, .2f));

            // canvas stains (pooled quads): a thin coat of dark red, the same on every colour of the print. Unlit on purpose: lit quads
            // added their own reflections over the whole square (a pale square in every shadow, and the blood looked purple)
            decalMat = Own(new Material(mats.Get(MaterialLibrary.Kind.ParticleAlpha, Color.white, 0, splat)));
            decalMat.name = "Canvas stain"; decalMat.renderQueue = 2940; // on the canvas, under the contact shade and the haze
            for (int i = 0; i < 28; i++)
            {
                var stain = OctagonUtil.Primitive(PrimitiveType.Quad, "Canvas stain " + i, root, decalMat, false);
                stain.SetActive(false);
                decals.Add(stain.transform);
                decalRenderers.Add(stain.GetComponent<Renderer>());
            }
            foreach (var tex in Resources.LoadAll<Texture2D>("OctagonLocal/Blood"))
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                var m = Own(new Material(decalMat));
                m.name = "Canvas stain (" + tex.name + ")";
                m.mainTexture = tex;
                localStains.Add(m);
            }

            BuildAir();
            // the light show: long cards from the floor behind the fence up into the dark
            showMat = Own(new Material(mats.Get(MaterialLibrary.Kind.Additive, Color.white, 0, shaft))); showMat.name = "Show beam";
            showWhite = Own(new Material(showMat)); showWhite.name = "Show beam white";
            var showMesh = Own(Trapezoid(.28f, 2.1f, ShowLength));
            for (int i = 0; i < Fans * PerFan; i++)
            {
                var go = new GameObject("Show beam " + i);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = showMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = i % PerFan == 1 ? showWhite : showMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                go.SetActive(false);
                show.Add(go.transform);
            }
            ApplyQuality(q);
            dust.Simulate(8f, true, true, false); // pre-warm the haze
        }

        T Own<T>(T o) where T : Object { owned.Add(o); return o; }

        ParticleSystem System(string name, Material mat, int max, ParticleSystemRenderMode mode, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 10f;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = mode;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (mode == ParticleSystemRenderMode.Stretch) { r.velocityScale = .018f; r.lengthScale = 1.2f; }
            r.minParticleSize = 0f; r.maxParticleSize = 1f;
            ps.Play(true);
            ps.Pause(true); // stepped manually by Update
            return ps;
        }

        static ParticleSystem.MinMaxGradient Fade(float inStart, float inEnd, float outStart)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, inStart), new GradientAlphaKey(1, Mathf.Max(inEnd, inStart + .01f)), new GradientAlphaKey(1, outStart), new GradientAlphaKey(0, 1) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        public void ApplyQuality(QualityPreset q)
        {
            quality = q;
            bool low = q == QualityPreset.Performance;
            airBeams.gameObject.SetActive(!low);
            dust.gameObject.SetActive(!low);
            var em = dust.emission; em.rateOverTime = q == QualityPreset.Quality ? 14f : 8f;
        }

        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        Vector3 Sphere() { Vector3 v; do v = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)); while (v.sqrMagnitude > 1f); return v; }

        /// <summary>Clean head shot: droplets fly off the head along the strike direction.</summary>
        public void Sweat(Vector3 point, Vector3 dir, float strength)
        {
            int n = Mathf.RoundToInt(Mathf.Lerp(10, quality == QualityPreset.Performance ? 22 : 42, strength));
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                ep.position = point + Sphere() * .06f;
                ep.velocity = dir * R(.9f, 2.6f) * (.6f + strength) + Sphere() * .8f + Vector3.up * R(.2f, 1.0f);
                ep.startSize = R(.007f, .018f);
                ep.startLifetime = R(.3f, .6f);
                ep.startColor = new Color(.86f, .92f, 1f, R(.5f, .85f));
                sweat.Emit(ep, 1);
            }
        }

        /// <summary>Heavy shot: a short burst of droplets and, with blood on, a stain where they land.</summary>
        public void BloodBurst(Vector3 point, Vector3 dir, float strength)
        {
            if (!Blood) return;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            int n = Mathf.RoundToInt(Mathf.Lerp(5, 16, strength));
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                ep.position = point + Sphere() * .04f;
                ep.velocity = dir * R(1.0f, 2.8f) + Sphere() * .8f + Vector3.up * R(0f, .8f);
                ep.startSize = R(.008f, .02f);
                ep.startLifetime = R(.5f, .9f);
                ep.startColor = new Color(R(.38f, .5f), .02f, .03f, .95f);
                blood.Emit(ep, 1);
            }
            // droplets thrown at ~2 m/s from head height land roughly 0.5–0.9 m away
            Vector3 land = new Vector3(point.x, 0, point.z) + CombatGeometry.Flat(dir).normalized * R(.35f, .85f) + new Vector3(R(-.12f, .12f), 0, R(-.12f, .12f));
            Stain(land, R(.10f, .16f) + strength * .14f);
            if (strength > .6f) Stain(land + CombatGeometry.Flat(dir).normalized * R(.18f, .4f), R(.05f, .09f));
        }

        public void Stain(Vector3 floor, float size)
        {
            if (!Blood) return;
            float r = CombatGeometry.Flat(floor).magnitude;
            if (r > Arena.FenceApothem - .2f) floor = CombatGeometry.Flat(floor).normalized * (Arena.FenceApothem - .2f);
            var t = decals[nextDecal];
            if (localStains.Count > 0) decalRenderers[nextDecal].sharedMaterial = localStains[Mathf.Min(localStains.Count - 1, (int)R(0, localStains.Count))];
            nextDecal = (nextDecal + 1) % decals.Count;
            decalsUsed = Mathf.Min(decals.Count, decalsUsed + 1);
            t.gameObject.SetActive(true);
            t.position = new Vector3(floor.x, .004f + nextDecal * .00025f, floor.z);
            t.rotation = Quaternion.Euler(90f, R(0, 360), 0);
            t.localScale = new Vector3(size * R(.8f, 1.25f), size * R(.8f, 1.25f), 1);
        }

        /// <summary>Takedown, knockdown or KO: a puff of canvas dust at the impact.</summary>
        public void CanvasPuff(Vector3 floor, float strength)
        {
            int n = Mathf.RoundToInt(Mathf.Lerp(6, 18, strength));
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                var d = new Vector3(R(-1, 1), 0, R(-1, 1)).normalized;
                ep.position = new Vector3(floor.x, .05f, floor.z) + d * R(.05f, .35f);
                ep.velocity = d * R(.3f, 1.1f) * (.5f + strength) + Vector3.up * R(.05f, .35f);
                ep.startSize = R(.18f, .38f);
                ep.startLifetime = R(.6f, 1.2f);
                ep.startColor = new Color(.86f, .84f, .80f, R(.10f, .22f));
                puff.Emit(ep, 1);
            }
        }

        /// <summary>Crowd excitement 0..1.5: drives the rate of camera flashes in the stands.</summary>
        public void Excite(float amount) { excite = Mathf.Min(1.5f, excite + amount); }

        public void ClearCanvas()
        {
            foreach (var d in decals) d.gameObject.SetActive(false);
            decalsUsed = 0; nextDecal = 0;
            sweat.Clear(); blood.Clear(); puff.Clear();
        }

        public void Update(float dt, Camera cam)
        {
            if (dt <= 0) return;
            excite = Mathf.MoveTowards(excite, 0, dt * .25f);
            // camera flashes: a trickle always, a storm on knockdowns
            float rate = (quality == QualityPreset.Performance ? 1.5f : 3f) + excite * excite * (quality == QualityPreset.Performance ? 25f : 60f);
            flashAcc += rate * (Comfort.ReduceFlashes ? .2f : 1f + showK) * dt; // Build 019: no camera-flash storm with FLASHES: REDUCED
            var ep = new ParticleSystem.EmitParams();
            while (flashAcc >= 1f)
            {
                flashAcc -= 1f;
                float ang = R(0, Mathf.PI * 2), tier = R(0, 1);
                float rad = Arena.VertexRadius(7.4f + tier * 5.4f) * Mathf.Lerp(.93f, 1f, (float)rnd.NextDouble());
                ep.position = Crowd != null && Crowd.AnySeat(rnd, out var seat) ? seat + Vector3.up * R(-.1f, .35f) : new Vector3(Mathf.Sin(ang) * rad, -.4f + tier * 2.9f + R(.6f, 1.1f), Mathf.Cos(ang) * rad);
                ep.velocity = Vector3.zero;
                ep.startSize = R(.10f, .22f);
                ep.startLifetime = R(.05f, .11f);
                ep.startColor = new Color(1f, 1f, 1f, 1f) * R(.6f, 1f);
                flashes.Emit(ep, 1);
            }
            sweat.Simulate(dt, true, false, false);
            blood.Simulate(dt, true, false, false);
            flashes.Simulate(dt, true, false, false);
            puff.Simulate(dt, true, false, false);
            if (dust.gameObject.activeSelf) dust.Simulate(dt, true, false, false);
            UpdateAir(dt, cam);
            UpdateShow(dt, cam);
            UpdateContact();
        }

        // ------------------------------------------------------------------ light in the air
        /// <summary>Build 009: the light that stands in the haze: a shaft under each panel of the rig, behind the fighters only, and moving lamps round the cage over the
        /// first rows, with their beams between the fence and the stands (the owner's reference picture is full of them). One mesh and one draw call; every beam fades
        /// by itself. (The shafts of Build 004 were eight cards of their own, so faint that nobody could see them.)</summary>
        const int RigShafts = 8, Movers = 10, AirRows = 8, PerBeam = AirRows * 2;
        readonly Vector3[] airAt = new Vector3[(RigShafts + Movers) * PerBeam];
        readonly Color32[] airCol = new Color32[(RigShafts + Movers) * PerBeam];
        Mesh airMesh;
        Renderer airBeams;
        float airT;
        /// <summary>How bright the beams are at the lamp: the rig's shafts and the moving lamps.</summary>
        public const float ShaftGlow = .10f, MoverGlow = .17f;
        /// <summary>All the light in the air as it is drawn (tests).</summary>
        public Renderer Air => airBeams;

        void BuildAir()
        {
            var uv = new Vector2[airAt.Length]; var tri = new int[(RigShafts + Movers) * (AirRows - 1) * 6];
            int n = 0;
            for (int b = 0; b < RigShafts + Movers; b++)
                for (int r = 0; r < AirRows; r++)
                {
                    int v = b * PerBeam + r * 2;
                    uv[v] = new Vector2(0f, .5f); uv[v + 1] = new Vector2(1f, .5f); // across the beam; how it fades along its way is in the colours
                    if (r == AirRows - 1) continue;
                    tri[n++] = v; tri[n++] = v + 1; tri[n++] = v + 2; tri[n++] = v + 2; tri[n++] = v + 1; tri[n++] = v + 3;
                }
            airMesh = Own(new Mesh { name = "Light in the air" });
            airMesh.MarkDynamic();
            airMesh.vertices = airAt; airMesh.uv = uv; airMesh.colors32 = airCol; airMesh.triangles = tri;
            airMesh.bounds = new Bounds(Vector3.up * 3f, new Vector3(30f, 14f, 30f));
            var mat = Own(new Material(mats.Get(MaterialLibrary.Kind.ParticleAdditive, Color.white, 0, Own(AirTexture(64)))));
            mat.name = "Light in the air"; mat.renderQueue = 2980; // over the stands and the shade on the mat, under the sparks
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            var go = new GameObject("Light in the air");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = airMesh;
            airBeams = go.AddComponent<MeshRenderer>();
            airBeams.sharedMaterial = mat; airBeams.receiveShadows = false;
            airBeams.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            airBeams.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            airBeams.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        /// <summary>Across a beam of light in haze: wide and soft, a little brighter in the middle. (With the show beams' texture all the light sat in a thin core,
        /// and the depth of field blurred it by the depth of whatever stood behind it, row by row: the beams wobbled.)</summary>
        static Texture2D AirTexture(int w)
        {
            var tex = new Texture2D(w, 4, TextureFormat.RGBA32, false) { name = "Light in the air", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * 4];
            for (int x = 0; x < w; x++)
            {
                float u = (x + .5f) / w * 2f - 1f, edge = Mathf.Clamp01(1f - u * u), c = edge * edge * (.75f + .25f * Mathf.Exp(-u * u * 10f));
                for (int y = 0; y < 4; y++) px[y * w + x] = new Color32((byte)(255 * c), (byte)(255 * c), (byte)(255 * c), 255);
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            return tex;
        }

        /// <summary>One beam from the lamp to where it ends, turned to the lens. k: how much of it there is (0 to 1).</summary>
        void Beam(int beam, Vector3 lamp, Vector3 end, float narrow, float wide, Color colour, float k, Vector3 eye)
        {
            int v = beam * PerBeam;
            if (k < .01f) { for (int j = 0; j < PerBeam; j++) { airAt[v + j] = lamp; airCol[v + j] = default; } return; }
            Vector3 side = Vector3.Cross(end - lamp, eye - lamp);
            side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.right;
            for (int r = 0; r < AirRows; r++)
            {
                float t = r / (AirRows - 1f);
                Vector3 at = Vector3.Lerp(lamp, end, t), half = side * (Mathf.Lerp(narrow, wide, t) * .5f);
                // the light spreads, so the beam pales, and it is gone before it could draw a line across the floor
                float b = k * Mathf.Lerp(1f, .34f, Mathf.Sqrt(t)) * Mathf.Clamp01((1f - t) * 2.2f);
                Color32 c = new Color(colour.r * b, colour.g * b, colour.b * b, 1f);
                airAt[v + r * 2] = at - half; airAt[v + r * 2 + 1] = at + half;
                airCol[v + r * 2] = airCol[v + r * 2 + 1] = c;
            }
        }

        void UpdateAir(float dt, Camera cam)
        {
            if (cam == null || quality == QualityPreset.Performance) return;
            airT += dt;
            Vector3 eye = cam.transform.position, pair = Vector3.zero; int n = 0;
            if (Bodies != null) foreach (var b in Bodies) if (b != null && b.root != null) { pair += b.root.position; n++; }
            if (n > 0) pair /= n;
            Vector3 away = CombatGeometry.Flat(pair - eye); float reach = away.magnitude; away = reach > .01f ? away / reach : Vector3.forward;
            // under the rig: only well behind the pair, never a veil over them
            for (int i = 0; i < RigShafts; i++)
            {
                float round = (i + .5f) * Mathf.PI / 4f;
                Vector3 at = new Vector3(Mathf.Sin(round), 0, Mathf.Cos(round)) * 3.6f;
                float behind = Mathf.InverseLerp(.8f, 2.6f, Vector3.Dot(at - CombatGeometry.Flat(eye), away) - reach);
                Beam(i, at + Vector3.up * 6.25f, at * .96f + Vector3.up * .02f, .9f, 2.6f, new Color(1f, .95f, .88f), ShaftGlow * CombatGeometry.Smooth(behind), eye);
            }
            for (int i = 0; i < Movers; i++)
            {
                float round = (i + .5f) * Mathf.PI * 2f / Movers, pace = .22f + .05f * (i * 3 % 5);
                Vector3 outward = new Vector3(Mathf.Sin(round), 0, Mathf.Cos(round)), along = new Vector3(outward.z, 0, -outward.x);
                Vector3 lamp = outward * 10.4f + Vector3.up * 8.6f;
                Vector3 end = outward * (8.6f + 1.4f * Mathf.Sin(airT * pace * .7f + i * 2.1f)) + along * (3.4f * Mathf.Sin(airT * pace + i * 1.7f)) + Vector3.down * 2.4f;
                float far = Mathf.InverseLerp(4.5f, 8f, Vector3.Dot((lamp + end) * .5f - eye, away)); // on the far side of the cage
                Beam(RigShafts + i, lamp, end, .35f, 2.8f, i % 3 == 2 ? new Color(1f, .84f, .70f) : new Color(.62f, .78f, 1f), MoverGlow * CombatGeometry.Smooth(far), eye);
            }
            airMesh.vertices = airAt; airMesh.colors32 = airCol;
        }

        // ------------------------------------------------------------------ contact shade
        /// <summary>The two fighters as drawn (the director hands its list over once).</summary>
        public FighterView[] Bodies;
        const int Limbs = 12, PerLimb = 8;
        const float ShadeReach = .25f;
        /// <summary>The canvas is lit far brighter than white, so the shade has to be strong to show; without shadows (Performance) it does all the work.</summary>
        float ShadeDark => quality == QualityPreset.Performance ? .92f : .80f;
        readonly FighterView[] shaded = new FighterView[2];
        readonly Transform[] limbFrom = new Transform[2 * Limbs], limbTo = new Transform[2 * Limbs];
        /// <summary>First the shade under both fighters, then (Build 009) the shadows they cast.</summary>
        readonly Vector3[] shadePos = new Vector3[2 * 2 * Limbs * PerLimb];
        readonly Color32[] shadeCol = new Color32[2 * 2 * Limbs * PerLimb];
        /// <summary>How dark one limb's cast shadow is where it starts on the mat; where limbs overlap it gets darker. (.36 at first: the canvas is lit into the
        /// shoulder of the tone curve, where taking a third of its light hardly changes the picture. A real shadow takes four fifths.)</summary>
        public const float CastDark = .6f;
        Mesh shadeMesh;
        public Renderer ContactShade { get; private set; }

        /// <summary>Build 007: a body that touches the mat darkens it. Without that, a fighter on their back seemed to float over the bright canvas, most of all
        /// on phones (no ambient occlusion there). One soft capsule per limb, all of them one mesh and one draw call; each end fades with its own height.</summary>
        void UpdateContact()
        {
            if (Bodies == null) return;
            if (shadeMesh == null) BuildContact();
            for (int i = 0; i < 2; i++)
            {
                var view = Bodies[i];
                if (shaded[i] != view) FindLimbs(i, view);
                bool on = view != null && !view.Hidden && view.root != null && view.root.gameObject.activeInHierarchy;
                for (int k = 0; k < Limbs; k++)
                {
                    int n = i * Limbs + k;
                    int cast = (2 * Limbs + n) * PerLimb;
                    if (on && limbFrom[n] != null && limbTo[n] != null)
                    {
                        Capsule(n * PerLimb, k, limbFrom[n].position, limbTo[n].position);
                        if (quality == QualityPreset.Performance) Cast(cast, k, limbFrom[n].position, limbTo[n].position); else Fold(cast);
                    }
                    else { Fold(n * PerLimb); Fold(cast); }
                }
            }
            shadeMesh.vertices = shadePos;
            shadeMesh.colors32 = shadeCol;
        }

        /// <summary>The darkest point of a fighter's shade on the mat, 0 to 255 (for the tests).</summary>
        public int ShadeOf(int who)
        {
            int most = 0;
            for (int i = who * Limbs * PerLimb; i < (who + 1) * Limbs * PerLimb; i++) most = Mathf.Max(most, shadeCol[i].a);
            return most;
        }

        /// <summary>The darkest point of the shadow a fighter casts (PERFORMANCE), 0 to 255 (for the tests).</summary>
        public int CastOf(int who)
        {
            int most = 0, from = (2 * Limbs + who * Limbs) * PerLimb;
            for (int i = from; i < from + Limbs * PerLimb; i++) most = Mathf.Max(most, shadeCol[i].a);
            return most;
        }

        /// <summary>Half the thickness of a limb (metres).</summary>
        static float LimbRadius(int k) => k == 0 ? .13f : k == 1 ? .10f : k < 4 ? .085f : k < 6 ? .055f : k < 8 ? .045f : k < 10 ? .05f : .06f;

        void FindLimbs(int i, FighterView view)
        {
            shaded[i] = view;
            Transform B(HumanBodyBones b) => view?.Bone(b);
            void Set(int k, Transform from, Transform to) { limbFrom[i * Limbs + k] = from; limbTo[i * Limbs + k] = to != null ? to : from; }
            Set(0, B(HumanBodyBones.Hips), B(HumanBodyBones.Neck) ?? B(HumanBodyBones.Head));
            Set(1, B(HumanBodyBones.Head), null);
            Set(2, B(HumanBodyBones.LeftUpperLeg), B(HumanBodyBones.LeftLowerLeg)); Set(3, B(HumanBodyBones.RightUpperLeg), B(HumanBodyBones.RightLowerLeg));
            Set(4, B(HumanBodyBones.LeftLowerLeg), B(HumanBodyBones.LeftFoot)); Set(5, B(HumanBodyBones.RightLowerLeg), B(HumanBodyBones.RightFoot));
            Set(6, B(HumanBodyBones.LeftFoot), B(HumanBodyBones.LeftToes)); Set(7, B(HumanBodyBones.RightFoot), B(HumanBodyBones.RightToes));
            Set(8, B(HumanBodyBones.LeftUpperArm), B(HumanBodyBones.LeftLowerArm)); Set(9, B(HumanBodyBones.RightUpperArm), B(HumanBodyBones.RightLowerArm));
            Set(10, B(HumanBodyBones.LeftLowerArm), B(HumanBodyBones.LeftHand)); Set(11, B(HumanBodyBones.RightLowerArm), B(HumanBodyBones.RightHand));
        }

        void Fold(int v) { for (int j = 0; j < PerLimb; j++) { shadePos[v + j] = Vector3.zero; shadeCol[v + j] = default; } }

        void Capsule(int v, int k, Vector3 a, Vector3 b)
        {
            float r = LimbRadius(k);
            if (k == 1) b = a + (a - (limbTo[v / PerLimb - 1] != null ? limbTo[v / PerLimb - 1].position : a)).normalized * .11f; // the skull goes on past its bone
            float ka = Mathf.Clamp01(1f - Mathf.Max(0f, a.y - r) / ShadeReach), kb = Mathf.Clamp01(1f - Mathf.Max(0f, b.y - r) / ShadeReach);
            float edge = Arena.FenceApothem + .1f, dark = 255f * ShadeDark;
            if (ka + kb < .02f || CombatGeometry.Flat(a).sqrMagnitude > edge * edge) { Fold(v); return; } // in the air, or on the way to the cage
            Lay(v, a, b, r * 2.5f, new Color32(12, 9, 8, (byte)(dark * ka * ka)), new Color32(12, 9, 8, (byte)(dark * kb * kb)));
        }

        /// <summary>Build 009: PERFORMANCE has no shadow map, and a fighter without a shadow stands nowhere. Each limb throws a soft one along the key light: in the
        /// same mesh as the shade, so it costs a phone next to nothing. The higher the limb, the softer.</summary>
        void Cast(int v, int k, Vector3 a, Vector3 b)
        {
            Vector3 sun = Key != null ? Key.transform.forward : new Vector3(.25f, -.85f, .47f);
            float edge = Arena.FenceApothem + .1f;
            if (sun.y > -.2f || CombatGeometry.Flat(a).sqrMagnitude > edge * edge) { Fold(v); return; }
            if (k == 1) b = a + (a - (limbTo[(v / PerLimb - 1) % (2 * Limbs)] != null ? limbTo[(v / PerLimb - 1) % (2 * Limbs)].position : a)).normalized * .11f;
            float ha = Mathf.Max(0f, a.y), hb = Mathf.Max(0f, b.y), soft = 1f + (ha + hb) * .22f;
            Vector3 pa = a - sun * (ha / sun.y), pb = b - sun * (hb / sun.y);
            // it fades out before the fence (it would lie on the apron, or under it)
            Color32 Dark(float h, Vector3 p) => new Color32(12, 9, 8, (byte)(255f * CastDark * Mathf.Clamp01(1f - h / 3.4f)
                * Mathf.Clamp01((Arena.FenceApothem - .15f - CombatGeometry.Flat(p).magnitude) / .5f)));
            Lay(v, pa, pb, LimbRadius(k) * 1.9f * soft, Dark(ha, pa), Dark(hb, pb));
        }

        /// <summary>A soft capsule flat on the mat, from a to b and w to every side.</summary>
        void Lay(int v, Vector3 a, Vector3 b, float w, Color32 ca, Color32 cb)
        {
            a.y = b.y = .003f;
            Vector3 d = b - a; float len = d.magnitude;
            d = len > .01f ? d / len : Vector3.forward;
            Vector3 side = new Vector3(d.z, 0, -d.x) * w, cap = d * w;
            shadePos[v] = a - cap - side; shadePos[v + 1] = a - cap + side; shadePos[v + 2] = a - side; shadePos[v + 3] = a + side;
            shadePos[v + 4] = b - side; shadePos[v + 5] = b + side; shadePos[v + 6] = b + cap - side; shadePos[v + 7] = b + cap + side;
            for (int j = 0; j < 4; j++) { shadeCol[v + j] = ca; shadeCol[v + 4 + j] = cb; }
        }

        void BuildContact()
        {
            var uv = new Vector2[shadePos.Length]; var tri = new int[2 * 2 * Limbs * 18];
            for (int n = 0; n < 2 * 2 * Limbs; n++)
            {
                for (int j = 0; j < PerLimb; j++) uv[n * PerLimb + j] = new Vector2(j < 2 ? 0f : j < 6 ? .5f : 1f, j % 2);
                for (int q = 0; q < 3; q++)
                {
                    int t = n * 18 + q * 6, o = n * PerLimb + q * 2;
                    tri[t] = o; tri[t + 1] = o + 2; tri[t + 2] = o + 1; tri[t + 3] = o + 1; tri[t + 4] = o + 2; tri[t + 5] = o + 3;
                }
            }
            shadeMesh = Own(new Mesh { name = "Contact shade" });
            shadeMesh.MarkDynamic();
            shadeMesh.vertices = shadePos; shadeMesh.uv = uv; shadeMesh.colors32 = shadeCol; shadeMesh.triangles = tri;
            shadeMesh.bounds = new Bounds(Vector3.zero, new Vector3(14f, 1f, 14f)); // always around the whole mat
            var mat = Own(new Material(mats.Get(MaterialLibrary.Kind.ParticleAlpha, Color.white, 0, soft)));
            mat.name = "Contact shade"; mat.renderQueue = 2950; // under the stains and the haze
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            var go = new GameObject("Contact shade");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = shadeMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat; mr.receiveShadows = false;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ContactShade = mr;
        }

        void UpdateShow(float dt, Camera cam)
        {
            showK = Mathf.MoveTowards(showK, showOn ? 1f : 0f, dt * (showOn ? 3f : 1.5f));
            showT += dt;
            for (int i = 0; i < show.Count; i++)
            {
                var b = show[i];
                int fan = i / PerFan;
                bool on = showK > .01f && (onStage ? fan < (quality == QualityPreset.Performance ? 2 : 4) : quality != QualityPreset.Performance || fan % 2 == 0);
                if (b.gameObject.activeSelf != on) b.gameObject.SetActive(on);
                if (!on || cam == null) continue;
                float round = (fan + .5f) * Mathf.PI * 2f / Fans;
                Vector3 outward = new Vector3(Mathf.Sin(round), 0, Mathf.Cos(round)), along = new Vector3(outward.z, 0, -outward.x);
                float open = .34f + .24f * Mathf.Sin(showT * 1.3f + fan * 1.9f), lean = .14f * Mathf.Sin(showT * .9f + fan * 2.7f);
                Vector3 from = outward * 8.6f + Vector3.down * .7f; // behind the edge of the mat
                if (onStage)
                {
                    // left and right of the ramp, then further out beside the screens
                    along = CombatGeometry.RightOf(stageWay) * (fan % 2 == 0 ? -1f : 1f); outward = -stageWay; lean = lean * .6f + .16f;
                    from = stageAt + stageWay * (fan < 2 ? .5f : -.1f) + along * (fan < 2 ? 1.45f : 2.9f);
                }
                Vector3 to = (Vector3.up + along * ((i % PerFan - 1) * open + lean) + outward * .08f).normalized;
                Vector3 face = Vector3.ProjectOnPlane(cam.transform.position - from, to);
                b.position = from + to * ShowLength;
                b.localScale = new Vector3(onStage ? stageWide : 1f, 1f, 1f);
                if (face.sqrMagnitude > 1e-4f) b.rotation = Quaternion.LookRotation(face.normalized, -to);
            }
            if (showK > .01f)
            {
                float k = (onStage ? stageGain : 4.2f) * showK, w = k * .5f; // brighter than white: the grade of the finish swallows anything less
                showMat.SetColor("_BaseColor", new Color(showColour.r * k, showColour.g * k, showColour.b * k, 1f));
                showWhite.SetColor("_BaseColor", new Color(w, w * .97f, w * .92f, 1f));
            }
        }

        public void Dispose()
        {
            foreach (var o in owned) OctagonUtil.Kill(o);
            owned.Clear();
            if (root != null) OctagonUtil.Kill(root.gameObject);
        }

        // ------------------------------------------------------------------ generated textures / meshes
        static Texture2D RadialTexture(int size, float power)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "FX radial", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f) / size * 2 - 1, dy = (y + .5f) / size * 2 - 1;
                float a = Mathf.Pow(Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy)), power);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }

        /// <summary>Irregular stain: a main blob of overlapping circles with a few satellite drops, darker wet rim.</summary>
        static Texture2D SplatTexture(int size, int seed)
        {
            var r = new System.Random(seed);
            float F() => (float)r.NextDouble();
            var blobs = new List<Vector3>();
            for (int i = 0; i < 9; i++) blobs.Add(new Vector3(.5f + (F() - .5f) * .28f, .5f + (F() - .5f) * .28f, .07f + F() * .12f));
            for (int i = 0; i < 10; i++)
            {
                float a = F() * Mathf.PI * 2, d = .26f + F() * .18f;
                blobs.Add(new Vector3(.5f + Mathf.Cos(a) * d, .5f + Mathf.Sin(a) * d, .012f + F() * .03f));
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "FX stain", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) / size, v = (y + .5f) / size, field = 0;
                foreach (var b in blobs)
                {
                    float d2 = ((u - b.x) * (u - b.x) + (v - b.y) * (v - b.y)) / (b.z * b.z);
                    field += Mathf.Exp(-d2 * 1.6f);
                }
                float edge = Mathf.Clamp01((field - .45f) * 6f);
                float rim = Mathf.Clamp01(1 - Mathf.Abs(field - .55f) * 4f) * .35f;
                float n = Mathf.PerlinNoise(u * 9f + seed, v * 9f) * .25f;
                float red = Mathf.Clamp01(.43f - rim * .45f - n * .35f);
                px[y * size + x] = new Color(red, .055f, .05f, edge * Mathf.Min(.95f, .84f + n * .6f));
            }
            tex.SetPixels32(px); tex.Apply(true);
            return tex;
        }

        /// <summary>Soft vertical light shaft: gaussian across, bright under the rig fading toward the canvas.</summary>
        static Texture2D ShaftTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "FX shaft", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + .5f) / w * 2 - 1, v = (y + .5f) / h;
                float across = Mathf.Exp(-u * u * 4.5f);
                float along = Mathf.Lerp(.25f, 1f, v * v) * Mathf.Clamp01(v * 6f);
                byte c = (byte)(255 * Mathf.Clamp01(across * along));
                px[y * w + x] = new Color32(c, c, c, c);
            }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }

        static Mesh Trapezoid(float top, float bottom, float height)
        {
            var m = new Mesh { name = "Haze shaft" };
            m.vertices = new[] { new Vector3(-bottom * .5f, 0, 0), new Vector3(bottom * .5f, 0, 0), new Vector3(-top * .5f, height, 0), new Vector3(top * .5f, height, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1, 0, 1, 2, 2, 1, 3 };
            m.RecalculateBounds();
            return m;
        }
    }
}
