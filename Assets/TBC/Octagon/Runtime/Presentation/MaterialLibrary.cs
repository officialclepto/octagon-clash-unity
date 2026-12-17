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
        public enum Kind { Lit, LitInstanced, Cutout, Unlit, Additive }

        readonly Dictionary<(Kind, Color, float), Material> cache = new Dictionary<(Kind, Color, float), Material>();
        readonly Dictionary<Kind, Material> templates = new Dictionary<Kind, Material>();
        readonly List<Object> owned = new List<Object>();

        public const string Folder = "Octagon/Materials/";
        public static readonly string[] TemplateNames = { "OctagonLit", "OctagonLitInstanced", "OctagonCutout", "OctagonUnlit", "OctagonAdditive" };

        public bool MissingTemplates { get; private set; }

        public MaterialLibrary()
        {
            for (int i = 0; i < TemplateNames.Length; i++)
            {
                var m = Resources.Load<Material>(Folder + TemplateNames[i]);
                if (m == null)
                {
                    MissingTemplates = true;
                    m = Resources.Load<Material>("PreviewSurface"); // Build001 template, URP Lit
                }
                if (m == null)
                {
                    var shader = Shader.Find(i >= 3 ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
                    if (shader != null) m = new Material(shader);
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

        public void Own(Object o) { if (o != null) owned.Add(o); }

        public void Dispose()
        {
            foreach (var o in owned) OctagonUtil.Kill(o);
            owned.Clear(); cache.Clear();
        }
    }
}
