using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 014: the pictures SHARE makes (<see cref="KoClip"/>): every frame of the vertical clip of a finish and the KO poster.
    /// A lens of its own films the replay in the shape of a phone held upright, from the broadcast camera's own angle, backed off until
    /// both fighters fit between the titles; the titles (the game's fonts and the promotion's badge) are drawn once on a card and laid
    /// over every frame, so the clip needs nothing on the phone but a video writer.
    /// </summary>
    public sealed class ShareArt : IDisposable
    {
        /// <summary>The titles' own layer: no other camera draws them.</summary>
        public const int CardLayer = 31;
        /// <summary>Unity's UI layer.</summary>
        const int UiLayer = 5;
        /// <summary>The lens's height of view; its width comes from the upright frame.</summary>
        public const float LensFov = 52f;
        /// <summary>Where the fighters stay across the frame (as a part of the half-frame).</summary>
        public const float KeepAcross = .8f;
        /// <summary>Where they stay up and down (-1 the bottom edge, 1 the top): in the clip, in the gap between its titles; on the poster,
        /// under its badge with their feet behind the top of its big title.</summary>
        public const float ClipLow = -.46f, ClipHigh = .6f, PosterLow = -.3f, PosterHigh = .58f;

        public struct Words
        {
            /// <summary>"KNOCKOUT", "TKO", "SUBMISSION".</summary>
            public string method;
            /// <summary>"SPINNING BACK FIST  ·  ROUND 2  ·  1:06".</summary>
            public string detail;
            public string winner, loser;
        }

        readonly Camera lens;
        readonly RenderTexture clipRt, posterRt;
        readonly Texture2D clipRead, posterRead;
        readonly Card clipCard, posterCard;
        readonly byte[] clipPx, posterPx;
        Vector3 center; float dist; bool placed;
        Quaternion lastTurn;
        List<Vector3> lastPoints;

        public Camera Lens => lens;
        public Vector3 LensPosition => lens.transform.position;

        public ShareArt(Camera main, Words words, Texture badge)
        {
            var go = new GameObject("Share lens");
            lens = go.AddComponent<Camera>();
            lens.CopyFrom(main);
            lens.enabled = false;
            var from = main.GetUniversalAdditionalCameraData();
            var to = lens.GetUniversalAdditionalCameraData();
            if (from != null && to != null)
            {
                to.renderPostProcessing = from.renderPostProcessing;
                to.antialiasing = from.antialiasing;
                to.antialiasingQuality = from.antialiasingQuality;
                to.renderShadows = from.renderShadows;
                to.requiresColorOption = from.requiresColorOption;
                to.requiresDepthOption = from.requiresDepthOption;
                to.volumeLayerMask = from.volumeLayerMask;
                to.stopNaN = from.stopNaN;
                to.dithering = from.dithering;
            }
            lens.cullingMask &= ~(1 << CardLayer | 1 << UiLayer); // the titles' own layer, and the HUD's when the PC's tests draw it through the main camera
            lens.rect = new Rect(0f, 0f, 1f, 1f);
            lens.aspect = (float)KoClip.Width / KoClip.Height; // the shape of a phone held upright, whatever the screen's
            lens.targetTexture = null;
            clipRt = NewTarget(KoClip.Width, KoClip.Height, 24);
            posterRt = NewTarget(KoClip.PosterWidth, KoClip.PosterHeight, 24);
            clipRead = new Texture2D(KoClip.Width, KoClip.Height, TextureFormat.RGBA32, false);
            posterRead = new Texture2D(KoClip.PosterWidth, KoClip.PosterHeight, TextureFormat.RGBA32, false);
            clipPx = new byte[KoClip.Width * KoClip.Height * 4];
            posterPx = new byte[KoClip.PosterWidth * KoClip.PosterHeight * 4];
            clipCard = Card.Make(KoClip.Width, KoClip.Height, root => ClipTitles(root, words, badge));
            posterCard = Card.Make(KoClip.PosterWidth, KoClip.PosterHeight, root => PosterTitles(root, words, badge));
        }

        static RenderTexture NewTarget(int w, int h, int depth)
        {
            var rt = new RenderTexture(w, h, depth, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Share " + w + "x" + h };
            rt.Create();
            return rt;
        }

        // ------------------------------------------------------------ the lens
        /// <summary>From the main camera's angle, backed off (or in) until every point is inside the upright frame, between the titles.
        /// The middle follows the fighters smoothly and the distance is worked out from where the lens really is, so it backs off at once
        /// and never cuts a fighter off; it comes in slowly. cut: the main camera has just cut, so the lens jumps with it.</summary>
        public void Aim(Camera main, List<Vector3> points, bool cut, float dt)
        {
            var rot = main.transform.rotation;
            if (placed && Quaternion.Angle(lastTurn, rot) > 12f) cut = true; // the main camera cut without saying so: jump with it
            lastTurn = rot;
            lastPoints = points;
            Vector3 f = rot * Vector3.forward, r = rot * Vector3.right, u = rot * Vector3.up;
            if (points == null || points.Count == 0) { lens.transform.SetPositionAndRotation(main.transform.position, rot); return; }
            Vector3 c = Middle(points, r, u, f);
            bool snap = !placed || cut;
            center = snap ? c : Vector3.Lerp(center, c, 1f - Mathf.Exp(-dt / .15f));
            float need = Need(points, center, r, u, f, ClipLow, ClipHigh);
            dist = snap || need > dist ? need : Mathf.Lerp(dist, need, 1f - Mathf.Exp(-dt / .5f)); // out at once, in slowly
            placed = true;
            lens.transform.SetPositionAndRotation(Place(center, u, f, dist, ClipLow, ClipHigh), rot);
            lens.fieldOfView = LensFov;
        }

        /// <summary>Where the poster is taken from: the lens's angle, the fighters framed above its big titles (not smoothed: one picture).</summary>
        public Vector3 PosterSpot()
        {
            var rot = lens.transform.rotation;
            if (lastPoints == null || lastPoints.Count == 0) return lens.transform.position;
            Vector3 f = rot * Vector3.forward, r = rot * Vector3.right, u = rot * Vector3.up;
            Vector3 c = Middle(lastPoints, r, u, f);
            return Place(c, u, f, Need(lastPoints, c, r, u, f, PosterLow, PosterHigh), PosterLow, PosterHigh);
        }

        static float TanV => Mathf.Tan(LensFov * .5f * Mathf.Deg2Rad);
        static float TanH => TanV * KoClip.Width / KoClip.Height;

        /// <summary>The middle of the points' box, in the lens's own axes.</summary>
        static Vector3 Middle(List<Vector3> points, Vector3 r, Vector3 u, Vector3 f)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var p in points)
            {
                float x = Vector3.Dot(p, r), y = Vector3.Dot(p, u), z = Vector3.Dot(p, f);
                x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); z0 = Mathf.Min(z0, z); z1 = Mathf.Max(z1, z);
            }
            return r * ((x0 + x1) * .5f) + u * ((y0 + y1) * .5f) + f * ((z0 + z1) * .5f);
        }

        /// <summary>How far back from c the lens must stand for every point to be inside the frame: across within <see cref="KeepAcross"/>,
        /// up and down between lo and hi (as parts of the half-frame, -1 the bottom edge, 1 the top).</summary>
        static float Need(List<Vector3> points, Vector3 c, Vector3 r, Vector3 u, Vector3 f, float lo, float hi)
        {
            float tanV = TanV, tanH = TanH, half = (hi - lo) * .5f;
            float need = 1.4f;
            foreach (var p in points)
            {
                Vector3 q = p - c;
                float x = Vector3.Dot(q, r), y = Vector3.Dot(q, u), z = Vector3.Dot(q, f);
                need = Mathf.Max(need, Mathf.Abs(x) / (tanH * KeepAcross) - z, Mathf.Max(y / (half * tanV) - z * hi / half, -y / (half * tanV) + z * lo / half));
            }
            return Mathf.Min(need, 12f);
        }

        /// <summary>The lens d back from c, and low enough for c to stand in the middle of the window between lo and hi.</summary>
        static Vector3 Place(Vector3 c, Vector3 u, Vector3 f, float d, float lo, float hi)
        {
            Vector3 at = c - f * d - u * ((lo + hi) * .5f * d * TanV);
            at.y = Mathf.Max(at.y, .22f); // never under the mat
            return at;
        }

        /// <summary>A frame of the clip as it is now, with its titles: RGBA, the bottom row first (the array is reused).</summary>
        public byte[] ClipFrame()
        {
            Render(clipRt, clipRead, clipPx);
            clipCard.Over(clipPx);
            return clipPx;
        }

        /// <summary>The poster as it is now from this spot (<see cref="PosterSpot"/>), with its titles, as a PNG file's bytes.</summary>
        public byte[] PosterPng(Vector3 spot)
        {
            var was = lens.transform.position;
            lens.transform.position = spot;
            try { Render(posterRt, posterRead, posterPx); }
            finally { lens.transform.position = was; }
            posterCard.Over(posterPx);
            posterRead.LoadRawTextureData(posterPx);
            posterRead.Apply(false);
            return posterRead.EncodeToPNG();
        }

        void Render(RenderTexture rt, Texture2D read, byte[] into)
        {
            lens.targetTexture = rt;
            lens.Render();
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            read.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
            RenderTexture.active = was;
            read.GetPixelData<byte>(0).CopyTo(into);
            lens.targetTexture = null;
        }

        public void Dispose()
        {
            if (lens != null) OctagonUtil.Kill(lens.gameObject);
            foreach (var rt in new[] { clipRt, posterRt }) if (rt != null) { rt.Release(); OctagonUtil.Kill(rt); }
            if (clipRead != null) OctagonUtil.Kill(clipRead);
            if (posterRead != null) OctagonUtil.Kill(posterRead);
        }

        // ------------------------------------------------------------ the titles
        static void ClipTitles(RectTransform root, Words w, Texture badge)
        {
            Shade(root, true, 330f, .86f);
            Shade(root, false, 380f, .9f);
            var title = Words1(root, w.method, OctagonFonts.Display, 112, Color.white, new Vector2(.5f, 1f), new Vector2(0f, -38f), new Vector2(660f, 132f));
            Bar(root, new Vector2(.5f, 1f), new Vector2(0f, -176f), new Vector2(150f, 7f), new Color(.86f, .1f, .08f));
            Words1(root, w.detail, OctagonFonts.Body, 34, new Color(1f, .82f, .3f), new Vector2(.5f, 1f), new Vector2(0f, -196f), new Vector2(660f, 44f));
            Words1(root, w.winner, OctagonFonts.Display, 88, Color.white, new Vector2(.5f, 0f), new Vector2(0f, 238f), new Vector2(660f, 104f));
            Words1(root, string.IsNullOrEmpty(w.loser) ? "" : "DEF. " + w.loser, OctagonFonts.Body, 36, new Color(1f, 1f, 1f, .82f), new Vector2(.5f, 0f), new Vector2(0f, 186f), new Vector2(660f, 46f));
            if (badge != null) Picture(root, badge, new Vector2(0f, 0f), new Vector2(34f, 30f), new Vector2(104f, 104f));
            Words1(root, "OCTAGON CLASH", OctagonFonts.Display, 40, Color.white, new Vector2(0f, 0f), new Vector2(150f, 62f), new Vector2(420f, 50f), TextAnchor.MiddleLeft);
            Words1(root, "MOTOR CITY MMA", OctagonFonts.Body, 24, new Color(1f, 1f, 1f, .7f), new Vector2(0f, 0f), new Vector2(150f, 32f), new Vector2(420f, 30f), TextAnchor.MiddleLeft);
            title.GetComponent<Outline>().effectDistance = new Vector2(3f, -3f);
        }

        static void PosterTitles(RectTransform root, Words w, Texture badge)
        {
            Shade(root, true, 560f, .82f);
            Shade(root, false, 980f, .94f);
            if (badge != null) Picture(root, badge, new Vector2(.5f, 1f), new Vector2(0f, -56f), new Vector2(230f, 230f));
            Words1(root, "OCTAGON CLASH", OctagonFonts.Display, 64, Color.white, new Vector2(.5f, 1f), new Vector2(0f, -300f), new Vector2(1000f, 76f));
            Words1(root, w.method, OctagonFonts.Display, 210, Color.white, new Vector2(.5f, 0f), new Vector2(0f, 560f), new Vector2(1020f, 240f)).GetComponent<Outline>().effectDistance = new Vector2(5f, -5f);
            Bar(root, new Vector2(.5f, 0f), new Vector2(0f, 540f), new Vector2(300f, 14f), new Color(.86f, .1f, .08f));
            Words1(root, w.winner, OctagonFonts.Display, 132, new Color(1f, .82f, .3f), new Vector2(.5f, 0f), new Vector2(0f, 360f), new Vector2(1000f, 150f));
            Words1(root, string.IsNullOrEmpty(w.loser) ? "" : "DEF. " + w.loser, OctagonFonts.Body, 60, new Color(1f, 1f, 1f, .88f), new Vector2(.5f, 0f), new Vector2(0f, 276f), new Vector2(1000f, 72f));
            Words1(root, w.detail, OctagonFonts.Body, 48, new Color(1f, 1f, 1f, .8f), new Vector2(.5f, 0f), new Vector2(0f, 196f), new Vector2(1000f, 60f));
            Words1(root, "MOTOR CITY MMA  ·  PORT HURON", OctagonFonts.Body, 34, new Color(1f, 1f, 1f, .55f), new Vector2(.5f, 0f), new Vector2(0f, 74f), new Vector2(1000f, 44f));
        }

        static Text Words1(RectTransform root, string s, Font font, int size, Color color, Vector2 anchor, Vector2 pos, Vector2 box, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var go = new GameObject("Words", typeof(RectTransform));
            var rt = (RectTransform)go.transform; rt.SetParent(root, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(align == TextAnchor.MiddleLeft ? 0f : .5f, anchor.y);
            rt.anchoredPosition = pos; rt.sizeDelta = box;
            var t = go.AddComponent<Text>();
            t.font = font; t.text = s ?? ""; t.fontSize = size; t.color = color; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(10, size / 3); t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            var o = go.AddComponent<Outline>(); o.effectColor = new Color(0f, 0f, 0f, .85f); o.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        static void Picture(RectTransform root, Texture tex, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject("Picture", typeof(RectTransform));
            var rt = (RectTransform)go.transform; rt.SetParent(root, false);
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(anchor.x, anchor.y);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.AddComponent<RawImage>(); img.texture = tex; img.raycastTarget = false;
        }

        static void Bar(RectTransform root, Vector2 anchor, Vector2 pos, Vector2 size, Color c)
        {
            var go = new GameObject("Bar", typeof(RectTransform));
            var rt = (RectTransform)go.transform; rt.SetParent(root, false);
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(.5f, .5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.AddComponent<Image>(); img.color = c; img.raycastTarget = false;
        }

        /// <summary>A band of shade from the top or the bottom edge, dark at the edge and gone at depth.</summary>
        static void Shade(RectTransform root, bool top, float depth, float dark)
        {
            var tex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Share shade" };
            for (int y = 0; y < 64; y++)
            {
                float k = y / 63f; // 0 at the texture's bottom
                float edge = top ? k : 1f - k;
                tex.SetPixel(0, y, new Color(0f, 0f, 0f, dark * Mathf.SmoothStep(0f, 1f, edge)));
            }
            tex.Apply(false);
            var go = new GameObject("Shade", typeof(RectTransform));
            var rt = (RectTransform)go.transform; rt.SetParent(root, false);
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f); rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(.5f, top ? 1f : 0f); rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(0f, depth);
            var img = go.AddComponent<RawImage>(); img.texture = tex; img.raycastTarget = false;
            go.AddComponent<OwnedTexture>().tex = tex;
        }

        /// <summary>Frees a texture made for a card when the card goes.</summary>
        sealed class OwnedTexture : MonoBehaviour
        {
            public Texture2D tex;
            void OnDestroy() { if (tex != null) OctagonUtil.Kill(tex); }
        }

        /// <summary>
        /// Titles drawn once (on black and on white, so each pixel's cover and colour are known exactly, in linear light as the GPU
        /// blends) and then laid over any frame of the same size: only the pixels the titles touch are worked on.
        /// </summary>
        sealed class Card
        {
            int[] at;      // the pixels the titles touch
            byte[] onBlack, onWhite; // their colour over black and over white (3 a pixel)

            public static Card Make(int w, int h, Action<RectTransform> draw)
            {
                var card = new Card();
                var root = new GameObject("Share card", typeof(RectTransform));
                var camGo = new GameObject("Share card lens");
                RenderTexture rt = null; Texture2D read = null;
                try
                {
                    var cam = camGo.AddComponent<Camera>();
                    cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.cullingMask = 1 << CardLayer;
                    cam.orthographic = true; cam.nearClipPlane = .01f; cam.farClipPlane = 10f;
                    var data = cam.GetUniversalAdditionalCameraData();
                    if (data != null) { data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None; data.renderShadows = false; }
                    camGo.transform.position = new Vector3(0f, -500f, 0f); // out of the way of everything
                    rt = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Share card" };
                    rt.Create();
                    cam.targetTexture = rt;
                    var canvas = root.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
                    draw((RectTransform)root.transform);
                    SetLayer(root.transform, CardLayer);
                    read = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    var black = Shoot(cam, rt, read, Color.black);
                    var white = Shoot(cam, rt, read, Color.white);
                    var idx = new List<int>();
                    for (int i = 0, p = 0; i < w * h; i++, p += 4)
                        if (black[p] > 1 || black[p + 1] > 1 || black[p + 2] > 1 || white[p] < 254 || white[p + 1] < 254 || white[p + 2] < 254) idx.Add(i);
                    card.at = idx.ToArray();
                    card.onBlack = new byte[card.at.Length * 3]; card.onWhite = new byte[card.at.Length * 3];
                    for (int k = 0; k < card.at.Length; k++)
                        for (int c = 0; c < 3; c++) { card.onBlack[k * 3 + c] = black[card.at[k] * 4 + c]; card.onWhite[k * 3 + c] = white[card.at[k] * 4 + c]; }
                }
                finally
                {
                    if (rt != null) { rt.Release(); OctagonUtil.Kill(rt); }
                    if (read != null) OctagonUtil.Kill(read);
                    OctagonUtil.Kill(root); OctagonUtil.Kill(camGo);
                }
                return card;
            }

            static byte[] Shoot(Camera cam, RenderTexture rt, Texture2D read, Color bg)
            {
                cam.backgroundColor = bg;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                var was = RenderTexture.active;
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
                RenderTexture.active = was;
                return read.GetPixelData<byte>(0).ToArray();
            }

            static void SetLayer(Transform t, int layer) { t.gameObject.layer = layer; for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer); }

            /// <summary>How many pixels the titles touch.</summary>
            public int Touched => at != null ? at.Length : 0;

            /// <summary>The titles over this frame (RGBA, the same size and the same way up).</summary>
            public void Over(byte[] px)
            {
                var lin = Linear; var gam = Gamma;
                for (int k = 0, j = 0; k < at.Length; k++, j += 3)
                {
                    int i = at[k] * 4;
                    for (int c = 0; c < 3; c++)
                    {
                        byte b = onBlack[j + c], w = onWhite[j + c];
                        if (b == w) { px[i + c] = b; continue; } // solid
                        float lb = lin[b], v = lb + lin[px[i + c]] * (lin[w] - lb);
                        px[i + c] = gam[(int)(Mathf.Clamp01(v) * 4095f + .5f)];
                    }
                }
            }
        }

        static float[] linear;
        static byte[] gamma;
        static float[] Linear
        {
            get
            {
                if (linear == null) { linear = new float[256]; for (int i = 0; i < 256; i++) linear[i] = Mathf.GammaToLinearSpace(i / 255f); }
                return linear;
            }
        }
        static byte[] Gamma
        {
            get
            {
                if (gamma == null) { gamma = new byte[4096]; for (int i = 0; i < 4096; i++) gamma[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(i / 4095f) * 255f), 0, 255); }
                return gamma;
            }
        }

        /// <summary>Tests: how many pixels of the clip's titles and of the poster's are laid over the picture.</summary>
        public int ClipTitlePixels => clipCard.Touched;
        public int PosterTitlePixels => posterCard.Touched;
    }
}
