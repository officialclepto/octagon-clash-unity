using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 007: takes a picture of a fighter as they look in the cage (created hair and shorts), so career mode shows the
    /// fighter the player made instead of the stock picture of the body they started from. Head and chest (framed like the stock
    /// portraits) or the full body (framed like the pose photos), on a transparent background, with its own three lights so it
    /// looks the same on every quality setting.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // tables that never change
    public static class PortraitBooth
    {
        public const int Width = 320, Height = 400, PoseWidth = 540, PoseHeight = 960;
        const int Layer = 30; // not used by anything else in the project, and only while the shutter is open

        /// <summary>The fighter has to be posed already (the picture is taken from their front, <paramref name="turn"/> degrees off-axis,
        /// so that they look to the right or the left of it). Null when there is no head to aim at.</summary>
        public static Texture2D Shoot(FighterView v, float bodyHeight, bool full = false, bool looksRight = true, float turn = -1f)
        {
            if (turn < 0f) turn = full ? 24f : 13f;
            int width = full ? PoseWidth : Width, height = full ? PoseHeight : Height;
            var head = v?.Bone(HumanBodyBones.Head);
            if (head == null) return null;
            var layers = new List<(GameObject go, int layer)>();
            var lights = new List<Light>();
            var skins = new List<(SkinnedMeshRenderer smr, bool force)>();
            var prevActive = RenderTexture.active;
            GameObject booth = null;
            RenderTexture rt = null;
            try
            {
                foreach (var t in v.root.GetComponentsInChildren<Transform>(true)) { layers.Add((t.gameObject, t.gameObject.layer)); t.gameObject.layer = Layer; }
                foreach (var s in v.root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { skins.Add((s, s.forceMatrixRecalculationPerRender)); s.forceMatrixRecalculationPerRender = true; }
                foreach (var l in Object.FindObjectsByType<Light>()) if (l.enabled) { lights.Add(l); l.enabled = false; }

                booth = new GameObject("Portrait booth") { hideFlags = HideFlags.HideAndDontSave };
                // frame: the crown a sixth of the way down (room for a mohawk or a bun), the chest at the bottom edge; or head to toe
                float crown = head.position.y + .115f * bodyHeight, tall = .41f * bodyHeight;
                Vector3 aim = new Vector3(head.position.x, crown + tall * .16f - tall * .5f, head.position.z);
                if (full)
                {
                    tall = 1.2f * bodyHeight; // the lead foot comes toward the camera, so it needs room below
                    aim = new Vector3(v.root.position.x, v.root.position.y + tall * .5f - .09f * bodyHeight, v.root.position.z);
                }
                Vector3 from = Quaternion.AngleAxis((looksRight ? 1f : -1f) * turn, Vector3.up) * v.root.forward;
                const float fov = 20f;
                float dist = tall * .5f / Mathf.Tan(fov * .5f * Mathf.Deg2Rad);
                var cam = booth.AddComponent<Camera>();
                cam.enabled = false;
                cam.transform.SetPositionAndRotation(aim + from * dist, Quaternion.LookRotation(-from, Vector3.up));
                cam.fieldOfView = fov; cam.nearClipPlane = .2f; cam.farClipPlane = dist + 2f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.cullingMask = 1 << Layer;
                cam.allowHDR = false; cam.allowMSAA = true;
                var ucd = cam.GetUniversalAdditionalCameraData();
                if (ucd != null) { ucd.renderPostProcessing = false; ucd.renderShadows = false; ucd.antialiasing = AntialiasingMode.None; }

                // the key comes from the side they look to, so the face is lit and the far side models the body
                Vector3 right = cam.transform.right * (looksRight ? -1f : 1f);
                Lamp(booth.transform, "Key", -(from * .80f - right * .85f + Vector3.up * .80f), new Color(1f, .94f, .85f), 1.55f);
                Lamp(booth.transform, "Fill", -(from * .8f + right * .9f + Vector3.up * .10f), new Color(.82f, .90f, 1f), .42f);
                Lamp(booth.transform, "Rim", -(-from * .9f + right * .60f + Vector3.up * .7f), new Color(.82f, .90f, 1f), 1.7f);

                rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
                cam.targetTexture = rt;
                // the first picture after the lights change can come out dark; taken over black it would make the fighter see-through
                cam.Render();
                // once over black and once over white: what differs is the background showing through. That needs no alpha in
                // the frame buffer, which not every phone's render path keeps
                var black = Take(cam, rt, Color.black);
                var white = Take(cam, rt, Color.white);
                cam.targetTexture = null;
                var px = black.GetPixels32(); var wp = white.GetPixels32();
                OctagonUtil.Kill(white);
                for (int i = 0; i < px.Length; i++) px[i] = Cut(px[i], wp[i]);
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Fighter picture", wrapMode = TextureWrapMode.Clamp };
                tex.SetPixels32(px);
                tex.Apply(false, false); // stays readable: it is saved next to the career
                OctagonUtil.Kill(black);
                return tex;
            }
            catch (System.Exception e) { Debug.LogWarning("[Octagon] fighter picture skipped: " + e.Message); return null; }
            finally
            {
                foreach (var (go, layer) in layers) if (go != null) go.layer = layer;
                foreach (var (smr, force) in skins) if (smr != null) smr.forceMatrixRecalculationPerRender = force;
                foreach (var l in lights) if (l != null) l.enabled = true;
                RenderTexture.active = prevActive;
                if (booth != null) Object.DestroyImmediate(booth); // now: its lights must not reach the next frame
                if (rt != null) { rt.Release(); OctagonUtil.Kill(rt); }
            }
        }

        static void Lamp(Transform booth, string name, Vector3 shine, Color c, float intensity)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(booth, false);
            go.transform.rotation = Quaternion.LookRotation(shine);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional; l.color = c; l.intensity = intensity; l.shadows = LightShadows.None;
        }

        static Texture2D Take(Camera cam, RenderTexture rt, Color background)
        {
            cam.backgroundColor = background;
            cam.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
            RenderTexture.active = null;
            return t;
        }

        // one full-body picture has half a million pixels, and the start of a career fight takes three pictures: the curves are worked out once
        const int Steps = 8192;
        static readonly float[] linear = Linear();
        static readonly byte[] toneR = Tone(1.02f), toneG = Tone(1f), toneB = Tone(.97f);

        /// <summary>A colour value (sRGB) as light.</summary>
        static float[] Linear()
        {
            var t = new float[256];
            for (int i = 0; i < t.Length; i++) t[i] = Mathf.GammaToLinearSpace(i / 255f);
            return t;
        }

        /// <summary>Light as a colour value, with a little contrast and warmth so that the picture sits next to the roster's.</summary>
        static byte[] Tone(float warm)
        {
            var t = new byte[Steps + 1];
            for (int i = 0; i < t.Length; i++)
            {
                float g = Mathf.Clamp01(Mathf.LinearToGammaSpace(i / (float)Steps) * warm);
                t[i] = (byte)(Mathf.Lerp(g, g * g * (3f - 2f * g), .35f) * 255f);
            }
            return t;
        }

        /// <summary>One pixel over black and over white (sRGB) to straight colour and alpha.</summary>
        static Color32 Cut(Color32 b, Color32 w)
        {
            float r = linear[b.r], g = linear[b.g], u = linear[b.b];
            float a = Mathf.Min(1f, 1f - (linear[w.r] - r + linear[w.g] - g + linear[w.b] - u) / 3f);
            if (a < .004f) return default;
            float k = Steps / a;
            return new Color32(toneR[(int)Mathf.Min(Steps, r * k + .5f)], toneG[(int)Mathf.Min(Steps, g * k + .5f)], toneB[(int)Mathf.Min(Steps, u * k + .5f)], (byte)(a * 255f));
        }
    }
}
