using UnityEngine;
using UnityEngine.Rendering;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 007: the owner's arena (two walkout ramps, screen stages, barriers) and cage (platform, stairs, posts, padded
    /// rails) made with Meshy AI. Tools/venue_glb_to_fbx.py places them around the simulation's octagon (identity transform
    /// here), drops the model's mat for the game's printed one and decimates them for phones; Tools/venue_textures.py paints
    /// the third-party logos of the source image out and prints the owner's art in their place.
    /// Optional: without the models (a checkout without LFS files) the generated arena stands alone.
    /// </summary>
    public sealed class Venue
    {
        const string Dir = "Octagon/Venue/";
        /// <summary>Venue levels (from venue_layout.json): the arena floor and the stage the cage platform stands on.</summary>
        public const float FloorY = -2.254f, StageY = -0.709f;
        /// <summary>Chain-link panels run up into the model's padded top rail (rail centre 2.05 m above the mat).</summary>
        public const float FenceTop = 1.97f, FenceBottom = .12f;

        /// <summary>Walkout paths along the two ramp centre lines, far end (screen stage) first, ending by the cage stage.
        /// Index 0: the red corner's ramp (x &lt; 0, fighter A's side); 1: the blue corner's (x &gt; 0). Heights are the
        /// ramp surface (median of the up-facing faces round each point).</summary>
        public static readonly Vector3[][] Walk =
        {
            new[]
            {
                new Vector3(-8.037f, -.602f, 11.119f), new Vector3(-7.752f, -.630f, 10.524f), new Vector3(-7.466f, -.655f, 9.929f),
                new Vector3(-7.180f, -.672f, 9.334f), new Vector3(-6.894f, -.691f, 8.739f), new Vector3(-6.609f, -.710f, 8.144f),
                new Vector3(-6.323f, -.726f, 7.549f), new Vector3(-6.037f, -.740f, 6.954f), new Vector3(-5.751f, -.762f, 6.359f),
                new Vector3(-5.466f, -.776f, 5.764f), new Vector3(-5.180f, -.796f, 5.170f), new Vector3(-4.894f, -.810f, 4.575f),
                new Vector3(-4.609f, -.821f, 3.980f), new Vector3(-4.323f, -.821f, 3.385f),
            },
            new[]
            {
                new Vector3(8.061f, -.607f, 11.106f), new Vector3(7.778f, -.628f, 10.528f), new Vector3(7.495f, -.652f, 9.951f),
                new Vector3(7.213f, -.668f, 9.374f), new Vector3(6.930f, -.685f, 8.797f), new Vector3(6.647f, -.705f, 8.219f),
                new Vector3(6.364f, -.721f, 7.642f), new Vector3(6.082f, -.733f, 7.065f), new Vector3(5.799f, -.755f, 6.487f),
                new Vector3(5.516f, -.771f, 5.910f), new Vector3(5.233f, -.791f, 5.333f), new Vector3(4.950f, -.805f, 4.755f),
                new Vector3(4.668f, -.819f, 4.178f), new Vector3(4.385f, -.829f, 3.601f),
            },
        };

        /// <summary>Stand sides (octagon sides from +Z, as ArenaBuilder numbers them) the screen stages behind the ramps
        /// reach into: the first stand tiers skip them.</summary>
        public const int ScreenStageSides = (1 << 0) | (1 << 7);

        public Transform root;
        public Renderer arena, cage;

        public static Venue Load(Transform parent, bool cageShadows)
        {
            var arenaModel = Resources.Load<GameObject>(Dir + "arena");
            var cageModel = Resources.Load<GameObject>(Dir + "cage");
            if (arenaModel == null || cageModel == null) return null;
            var v = new Venue { root = new GameObject("Venue (owner's arena and cage)").transform };
            v.root.SetParent(parent, false);
            v.dimmed = Dimmed(Resources.Load<Material>(Dir + "arena_Mat"));
            v.arena = Place(arenaModel, v.root, v.dimmed, false);
            v.cage = Place(cageModel, v.root, Resources.Load<Material>(Dir + "cage_Mat"), cageShadows);
            if (v.arena == null || v.cage == null) { OctagonUtil.Kill(v.root.gameObject); v.Dispose(); return null; }
            return v;
        }

        /// <summary>Build 009: the arena behind the fence a little darker (a copy: the asset stays as it is). Lit as brightly as the cage, its walls, statues and
        /// screens crowded the fighters; in the owner's reference picture everything past the fence is dark.</summary>
        public const float ArenaLight = .68f;
        Material dimmed;
        /// <summary>Frees the dimmed copy (the arena's root goes with the arena).</summary>
        public void Dispose() { if (dimmed != null) { OctagonUtil.Kill(dimmed); dimmed = null; } }
        static Material Dimmed(Material asset)
        {
            if (asset == null) return null;
            var m = new Material(asset) { name = asset.name + " (dimmed)" };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * new Color(ArenaLight, ArenaLight, ArenaLight, 1f));
            return m;
        }

        static Renderer Place(GameObject model, Transform parent, Material mat, bool shadows)
        {
            var go = Object.Instantiate(model, parent, false);
            go.name = model.name;
            Renderer first = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (mat != null) r.sharedMaterial = mat;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                if (first == null) first = r;
            }
            return first;
        }

        public static float Length(Vector3[] path)
        {
            float d = 0;
            for (int i = 1; i < path.Length; i++) d += Vector3.Distance(path[i - 1], path[i]);
            return d;
        }

        /// <summary>The point at distance d along the path, carried on in a straight line past its end (camera positions).</summary>
        public static Vector3 AlongPast(Vector3[] path, float d)
        {
            float len = Length(path);
            var p = Along(path, Mathf.Min(d, len), out var dir);
            return d > len ? p + dir * (d - len) : p;
        }

        /// <summary>The point at distance d along the path (clamped to its ends) and the flat walking direction there.</summary>
        public static Vector3 Along(Vector3[] path, float d, out Vector3 dir)
        {
            dir = CombatGeometry.Flat(path[path.Length - 1] - path[0]).normalized;
            if (d <= 0) return path[0];
            for (int i = 1; i < path.Length; i++)
            {
                float seg = Vector3.Distance(path[i - 1], path[i]);
                if (d <= seg || i == path.Length - 1)
                {
                    dir = CombatGeometry.Flat(path[i] - path[i - 1]).normalized;
                    return Vector3.Lerp(path[i - 1], path[i], Mathf.Clamp01(d / Mathf.Max(1e-4f, seg)));
                }
                d -= seg;
            }
            return path[path.Length - 1];
        }
    }
}
