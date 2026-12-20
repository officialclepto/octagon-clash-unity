using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 007: the broadcast wipe. A slanted band with the Motor City MMA badge sweeps across the picture, the way fight broadcasts go
    /// into a replay or to the ring girl. While it covers the screen, the picture behind it changes unseen. It makes no sound.
    /// </summary>
    public sealed partial class OctagonHud
    {
        const float WipeTime = .9f, WipeSlant = 14f, WipeSlack = 220f;
        RectTransform wipe, wipeBand, wipeBadge, wipeGhost;
        float wipeT = 9f, wipeX, wipeWide = 1f;

        public bool WipeRunning => wipeT < WipeTime;
        /// <summary>Half way: the band is over the middle of the picture.</summary>
        public bool WipeHalf => wipeT >= WipeTime * .5f;
        /// <summary>The band hides the whole picture.</summary>
        public bool WipeCovers => WipeRunning && Mathf.Abs(wipeX) <= WipeSlack * .5f;

        public void Wipe()
        {
            if (wipe == null) BuildWipe();
            wipeT = 0; LayWipe(0);
            wipe.gameObject.SetActive(true);
            wipe.SetAsLastSibling();
        }

        public void ClearWipe()
        {
            wipeT = 9f;
            if (wipe != null) wipe.gameObject.SetActive(false);
        }

        void BuildWipe()
        {
            wipe = R(canvasGo.transform as RectTransform, "Broadcast wipe", new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            wipeBand = Anchored(wipe, "Band", new Vector2(.5f, .5f), Vector2.zero, Vector2.one);
            wipeBand.localRotation = Quaternion.Euler(0, 0, -WipeSlant);
            void Strip(string name, float side, float at, float width, Color c)
            {
                var rt = Img(wipeBand, name, c, null).rectTransform;
                rt.anchorMin = new Vector2(side < 0 ? 0 : 1, 0); rt.anchorMax = new Vector2(side < 0 ? 0 : 1, 1); rt.pivot = new Vector2(.5f, .5f);
                rt.anchoredPosition = new Vector2(side * at, 0); rt.sizeDelta = new Vector2(width, 0);
            }
            Stretch(Img(wipeBand, "Fill", new Color(.030f, .034f, .046f), null).rectTransform, 0, 0, 0, 0);
            // the corners' colours on their own sides: a wide edge, a white line and a thin stripe that runs ahead
            for (int s = -1; s <= 1; s += 2)
            {
                Strip("Edge", s, 26, 52, s < 0 ? CornerRed : CornerBlue);
                Strip("Line", s, 57, 6, Color.white);
                Strip("Stripe", s, 84, 14, s < 0 ? CornerRed : CornerBlue);
            }
            var badge = Spr("badge");
            wipeGhost = Img(wipe, "Badge ghost", new Color(1, 1, 1, .07f), badge).rectTransform; Place(wipeGhost, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1150, 1150));
            wipeBadge = Img(wipe, "Badge", badge != null ? Color.white : Color.clear, badge).rectTransform; Place(wipeBadge, new Vector2(.5f, .5f), Vector2.zero, new Vector2(400, 400));
        }

        void UpdateWipe(float dt)
        {
            if (!WipeRunning) return;
            wipeT += dt;
            if (!WipeRunning) { ClearWipe(); return; }
            LayWipe(wipeT / WipeTime);
        }

        /// <param name="k">0..1 through the sweep: in fast, slow over the middle, out fast.</param>
        void LayWipe(float k)
        {
            var screen = (canvasGo.transform as RectTransform).rect;
            float rad = WipeSlant * Mathf.Deg2Rad, w = Mathf.Max(400f, screen.width), h = Mathf.Max(300f, screen.height);
            wipeWide = (w * Mathf.Cos(rad) + h * Mathf.Sin(rad) + WipeSlack) / Mathf.Cos(rad); // what covers the picture with some way to go
            wipeBand.sizeDelta = new Vector2(wipeWide * Mathf.Cos(rad), h * 1.6f + w * .3f);
            float p = k * 2f - 1f, far = (w + wipeWide) * .5f + h * .5f * Mathf.Tan(rad) + 120f;
            wipeX = far * (.18f * p + .82f * p * p * p);
            wipe.anchoredPosition = new Vector2(wipeX, 0);
            wipeBadge.localScale = Vector3.one * (1.12f - .24f * k);
            wipeBadge.localRotation = Quaternion.Euler(0, 0, -5f * p);
            wipeBadge.anchoredPosition = new Vector2(-wipeX * .35f, 0); // the badge hangs back a little: depth
            wipeGhost.anchoredPosition = new Vector2(-wipeX * .6f, 0);
        }
    }
}
