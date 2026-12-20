using UnityEditor;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    /// <summary>
    /// Build 007: import settings and URP Lit materials for the owner's arena and cage in Resources/Octagon/Venue.
    /// Tools/venue_glb_to_fbx.py (Blender) and Tools/venue_textures.py make the files from the owner's Meshy models; run
    /// this after replacing them (menu Octagon Clash/Set Up Venue Import, or in batch mode with -quit -executeMethod
    /// TBC.Octagon.Editor.OctagonVenueImport.Configure).
    /// </summary>
    public static class OctagonVenueImport
    {
        public const string Dir = "Assets/TBC/Octagon/Resources/Octagon/Venue/";

        [MenuItem("Octagon Clash/Set Up Venue Import")]
        public static void Configure()
        {
            AssetDatabase.Refresh();
            foreach (var key in new[] { "arena", "cage" })
            {
                Model(Dir + key + ".fbx");
                Tex(Dir + key + "_albedo.jpg", 2048, true, false);
                Tex(Dir + key + "_normal.png", 1024, false, true);
                Tex(Dir + key + "_metal_smooth.png", 1024, false, false);
                Tex(Dir + key + "_emission.jpg", 1024, true, false);
                Mat(key);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Octagon venue import configured");
        }

        static void Model(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) { Debug.LogWarning("venue: no model at " + path); return; }
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
            mi.importConstraints = false;
            mi.importBlendShapes = false;
            mi.importVisibility = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.isReadable = false;
            mi.addCollider = false;
            mi.indexFormat = ModelImporterIndexFormat.Auto;
            mi.SaveAndReimport();
        }

        static void Tex(string path, int max, bool srgb, bool normal)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return; // the cage has no emission map
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.maxTextureSize = max;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.alphaSource = path.EndsWith("_metal_smooth.png") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = false;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SaveAndReimport();
        }

        static void Mat(string key)
        {
            string path = Dir + key + "_Mat.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader) { name = key + "_Mat" }; AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;
            Texture2D T(string suffix) => AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + key + suffix);
            var albedo = T("_albedo.jpg");
            m.SetTexture("_BaseMap", albedo); m.SetTexture("_MainTex", albedo);
            m.SetColor("_BaseColor", Color.white); m.SetColor("_Color", Color.white);
            var normal = T("_normal.png");
            m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", 1f);
            if (normal != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            var ms = T("_metal_smooth.png");
            m.SetTexture("_MetallicGlossMap", ms);
            if (ms != null) m.EnableKeyword("_METALLICSPECGLOSSMAP"); else m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", .75f); // scales the map's smoothness: the baked arena should not read as plastic
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            var glow = T("_emission.jpg");
            if (glow != null)
            {
                m.SetTexture("_EmissionMap", glow);
                m.SetColor("_EmissionColor", new Color(1.5f, 1.5f, 1.5f, 1f));
                m.EnableKeyword("_EMISSION");
                // URP 17.7 derives _EMISSION from this flag alone whenever it saves the material: with only the realtime GI
                // flag the arena's lit panels went dark after the first run
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            }
            else
            {
                m.SetColor("_EmissionColor", Color.black);
                m.DisableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            EditorUtility.SetDirty(m);
        }
    }
}
