using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Arena and impact effects: sweat spray off the head on clean shots, blood mist and canvas stains on heavy ones,
    /// crowd camera flashes that build with the action, haze shafts under the lighting rig and dust drifting in them.
    /// Particle systems are stepped by the director (so slow motion slows them too) and every texture is generated
    /// here: original, tiny, no licensed assets.
    /// </summary>
    public sealed class FightFx
    {
        readonly Transform root;
        readonly MaterialLibrary mats;
        readonly ParticleSystem sweat, blood, flashes, dust, puff;
        readonly Texture2D dot, soft, splat, shaft;
        readonly Material decalMat, beamMat;
        readonly List<Transform> decals = new List<Transform>();
        readonly List<Transform> beams = new List<Transform>();
        readonly List<Object> owned = new List<Object>();
        int nextDecal, decalsUsed;
        float excite, flashAcc;
        QualityPreset quality = QualityPreset.Quality;
        readonly System.Random rnd = new System.Random(11);

        /// <summary>Canvas blood stains (owner setting; on by default, mild).</summary>
        public bool Blood = true;
        public int DecalsUsed => decalsUsed;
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

            // canvas stains (pooled quads, lit transparent so they pick up the rig's specular)
            decalMat = Own(new Material(mats.Get(MaterialLibrary.Kind.LitTransparent, Color.white, .78f, splat)));
            decalMat.name = "Canvas stain";
            for (int i = 0; i < 28; i++)
            {
                var stain = OctagonUtil.Primitive(PrimitiveType.Quad, "Canvas stain " + i, root, decalMat, false);
                stain.SetActive(false);
                decals.Add(stain.transform);
            }

            // haze shafts: one soft camera-facing card under each lighting-rig panel
            beamMat = Own(new Material(mats.Get(MaterialLibrary.Kind.Additive, new Color(1f, .95f, .86f) * .055f, 0, shaft)));
            beamMat.name = "Haze shaft";
            var beamMesh = Own(Trapezoid(1.1f, 3.0f, 6.25f));
            for (int i = 0; i < 8; i++)
            {
                float ang = (i + .5f) * Mathf.PI / 4f;
                var go = new GameObject("Haze shaft " + i);
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(Mathf.Sin(ang), 0, Mathf.Cos(ang)) * 3.6f + Vector3.up * .02f;
                go.AddComponent<MeshFilter>().sharedMesh = beamMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = beamMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                beams.Add(go.transform);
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
            foreach (var b in beams) b.gameObject.SetActive(!low);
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
            flashAcc += rate * dt;
            var ep = new ParticleSystem.EmitParams();
            while (flashAcc >= 1f)
            {
                flashAcc -= 1f;
                float ang = R(0, Mathf.PI * 2), tier = R(0, 1);
                float rad = Arena.VertexRadius(7.4f + tier * 5.4f) * Mathf.Lerp(.93f, 1f, (float)rnd.NextDouble());
                ep.position = new Vector3(Mathf.Sin(ang) * rad, -.4f + tier * 2.9f + R(.6f, 1.1f), Mathf.Cos(ang) * rad);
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
            if (cam != null)
                foreach (var b in beams)
                {
                    if (!b.gameObject.activeSelf) continue;
                    var to = CombatGeometry.Flat(cam.transform.position - b.position);
                    if (to.sqrMagnitude > 1e-4f) b.rotation = Quaternion.LookRotation(-to.normalized, Vector3.up);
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
                float red = Mathf.Clamp01(.42f - rim * .5f - n * .3f);
                px[y * size + x] = new Color(red, .015f, .02f, edge * (.82f + n * .5f));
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
