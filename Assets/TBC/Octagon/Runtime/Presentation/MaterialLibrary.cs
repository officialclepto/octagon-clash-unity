using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Runtime materials cloned from template assets in Resources/Octagon/Materials. Templates are real assets so the
    /// URP shader variants they need (alpha clip, transparency, instancing) are kept in device builds instead of being
    /// stripped, which is what causes pink or invisible materials on phones.
    /// </summary>
    public sealed class MaterialLibrary
    {
        public enum Kind { Lit, LitInstanced, Cutout, Unlit, Additive, ParticleAlpha, ParticleAdditive, LitTransparent, Multiply, Wet } // Build 011: Multiply (the marks on a face), Wet (the shine of blood on it)

        readonly Dictionary<(Kind, Color, float), Material> cache = new Dictionary<(Kind, Color, float), Material>();
        readonly Dictionary<Kind, Material> templates = new Dictionary<Kind, Material>();
        readonly List<Object> owned = new List<Object>();

        public const string Folder = "Octagon/Materials/";
        public static readonly string[] TemplateNames = { "OctagonLit", "OctagonLitInstanced", "OctagonCutout", "OctagonUnlit", "OctagonAdditive", "OctagonParticleAlpha", "OctagonParticleAdditive", "OctagonLitTransparent", "OctagonMultiply", "OctagonWet" };

        public bool MissingTemplates { get; private set; }

        public MaterialLibrary()
        {
            for (int i = 0; i < TemplateNames.Length; i++)
            {
                var m = Resources.Load<Material>(Folder + TemplateNames[i]);
                if (m == null)
                {
                    MissingTemplates = true;
                    if (i < 5) m = Resources.Load<Material>("PreviewSurface"); // Build001 template, URP Lit
                }
                if (m == null)
                {
                    string sh = i == 5 || i == 6 ? "Universal Render Pipeline/Particles/Unlit" : i == 7 || i == 9 || i < 3 ? "Universal Render Pipeline/Lit" : "Universal Render Pipeline/Unlit";
                    var shader = Shader.Find(sh);
                    if (shader != null) { m = new Material(shader); if (i == 8) Multiply(m); else if (i >= 5) Transparent(m, i == 6); if (i == 9) m.SetFloat("_BlendModePreserveSpecular", 0); }
                }
                templates[(Kind)i] = m;
            }
            if (MissingTemplates) Debug.LogWarning("Octagon: material templates missing. Run Octagon Clash > Setup > Generate Native Scene & Assets.");
        }

        public Material Get(Kind kind, Color color, float smoothness = .25f, Texture tex = null, Vector2? tiling = null)
        {
            if (tex == null && cache.TryGetValue((kind, color, smoothness), out var cached)) return cached;
            var t = templates[kind];
            var m = t != null ? new Material(t) : new Material(Shader.Find("Hidden/InternalErrorShader"));
            m.name = kind + " " + ColorUtility.ToHtmlStringRGB(color);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
                if (tiling.HasValue)
                {
                    if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", tiling.Value);
                    if (m.HasProperty("_MainTex")) m.SetTextureScale("_MainTex", tiling.Value);
                }
            }
            if (kind == Kind.LitInstanced) m.enableInstancing = true;
            owned.Add(m);
            if (tex == null) cache[(kind, color, smoothness)] = m;
            return m;
        }

        public Material Lit(Color c, float smooth = .25f) => Get(Kind.Lit, c, smooth);

        /// <summary>Runtime fallback only (the template normally carries this): URP unlit, multiplied over what is behind it.</summary>
        public static void Multiply(Material m)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 3);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.DstColor);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            m.SetFloat("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_ALPHAMODULATE_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        /// <summary>Runtime fallback only (templates normally carry this): URP transparent alpha or additive blending.</summary>
        public static void Transparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", additive ? 2 : 0);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        public void Own(Object o) { if (o != null) owned.Add(o); }

        /// <summary>Build 011: a material of its own (one with a texture, never shared through the cache) handed back and destroyed, for
        /// things made and dropped within a session (a fighter's face layer each fight).</summary>
        public void Release(Material m)
        {
            if (m == null || !owned.Remove(m)) return;
            OctagonUtil.Kill(m);
        }

        public void Dispose()
        {
            foreach (var o in owned) OctagonUtil.Kill(o);
            owned.Clear(); cache.Clear();
        }
    }
}
