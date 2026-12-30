using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 008: the grip battle of a hold, a panel above the right thumb buttons (wherever the player has put them), never a ring round
    /// the fighters. A needle sweeps the gauge; a tap (any button) while it is over the gold cranks the hold, or peels it for the one
    /// caught in it, and a tap off the gold slips. Under the gauge the two bars race: the attacker's to the tap, the defender's to the
    /// escape, and a thin line runs out with the time the hold has left.
    /// </summary>
    public sealed partial class OctagonHud
    {
        RectTransform holdRt, holdNeedle, holdGold, holdTime;
        RectTransform[] holdFill = new RectTransform[2];
        Image holdGoldImg, holdNeedleImg, holdPlate;
        Text holdTitle, holdRole;
        Text[] holdBarT = new Text[2];
        float holdAlpha, holdShake, holdPop, holdGood;
        Vector2 holdBase;
        int holdTaps = -1;
        Sprite subIcon, kickIcon;
        string holdKey;
        CanvasGroup holdGroup;
        const float HoldW = 470f, HoldH = 132f, TrackW = 426f, BarW = 340f;
        static readonly Color GoldColor = new Color(1f, .76f, .22f, .95f);

        void BuildHold()
        {
            holdRt = Anchored(fightRoot.transform, "Grip battle", new Vector2(1, 0), new Vector2(-330, 510), new Vector2(HoldW, HoldH));
            holdGroup = holdRt.gameObject.AddComponent<CanvasGroup>();
            holdGroup.blocksRaycasts = false; holdGroup.interactable = false; holdGroup.alpha = 0f;
            holdPlate = Img(holdRt, "Plate", new Color(.02f, .02f, .03f, .86f), rounded);
            holdTitle = Label(holdRt, "", 24, TextAnchor.MiddleLeft, Color.white, FontStyle.Bold);
            Top(holdTitle.rectTransform, 22, 8, 280, 32);
            holdRole = Label(holdRt, "", 17, TextAnchor.MiddleRight, GoldColor, FontStyle.Bold);
            Top(holdRole.rectTransform, HoldW - 22 - 170, 10, 170, 30);
            // the gauge: a dark track, the gold, the needle
            var track = Img(holdRt, "Track", new Color(.13f, .13f, .15f, .96f), rounded);
            Top(track.rectTransform, (HoldW - TrackW) * .5f, 44, TrackW, 34);
            holdGoldImg = Img(track.rectTransform, "Gold", GoldColor, rounded);
            holdGold = holdGoldImg.rectTransform;
            holdGold.anchorMin = holdGold.anchorMax = new Vector2(.5f, .5f); holdGold.pivot = new Vector2(.5f, .5f); holdGold.sizeDelta = new Vector2(70, 28);
            var core = Img(holdGold, "Middle", new Color(1f, .96f, .78f, .9f), null);
            core.rectTransform.anchorMin = new Vector2(.5f, 0); core.rectTransform.anchorMax = new Vector2(.5f, 1);
            core.rectTransform.sizeDelta = new Vector2(3, -6); core.rectTransform.anchoredPosition = Vector2.zero;
            holdNeedleImg = Img(track.rectTransform, "Needle", Color.white, null);
            holdNeedle = holdNeedleImg.rectTransform;
            holdNeedle.anchorMin = holdNeedle.anchorMax = new Vector2(.5f, .5f); holdNeedle.pivot = new Vector2(.5f, .5f); holdNeedle.sizeDelta = new Vector2(9, 48);
            var edge = holdNeedle.gameObject.AddComponent<Outline>(); edge.effectColor = new Color(0, 0, 0, .8f); edge.effectDistance = new Vector2(1.5f, -1.5f);
            // the two bars: the hold (attacker) and the escape (defender)
            for (int k = 0; k < 2; k++)
            {
                float y = 88 + k * 18;
                holdBarT[k] = Label(holdRt, k == 0 ? "SUBMIT" : "ESCAPE", 13, TextAnchor.MiddleLeft, new Color(.85f, .85f, .9f), FontStyle.Bold);
                Top(holdBarT[k].rectTransform, 22, y - 3, 80, 18);
                var back = Img(holdRt, "Bar back " + k, new Color(.16f, .16f, .19f, .95f), null);
                Top(back.rectTransform, HoldW - 22 - BarW, y, BarW, 11);
                var fill = Img(back.rectTransform, "Fill", Color.white, null);
                holdFill[k] = fill.rectTransform;
                holdFill[k].anchorMin = new Vector2(0, 0); holdFill[k].anchorMax = new Vector2(0, 1); holdFill[k].pivot = new Vector2(0, .5f);
                holdFill[k].anchoredPosition = Vector2.zero; holdFill[k].sizeDelta = new Vector2(0, 0);
            }
            var timeImg = Img(holdRt, "Time left", new Color(1f, 1f, 1f, .55f), null);
            holdTime = timeImg.rectTransform;
            Top(holdTime, (HoldW - TrackW) * .5f, HoldH - 9, TrackW, 3);
            holdRt.gameObject.SetActive(false);
            subIcon = Resources.Load<Sprite>("Octagon/UI/Icons/ic_sub");
            kickIcon = Resources.Load<Sprite>("Octagon/UI/Icons/ic_kick");
        }

        /// <summary>Places a child by its top-left corner inside the panel (panel units, y down).</summary>
        static void Top(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Where the panel goes: above the action buttons (their middle, clear of the highest one), or low in the middle for keys
        /// and gamepads. It stays inside the free area of the screen, under the fighter plates, and off every button.</summary>
        void PlaceHold()
        {
            var parent = holdRt.parent as RectTransform;
            var pr = parent.rect;
            Vector2 at = new Vector2(pr.center.x, pr.yMin + 190f);
            var buttons = new System.Collections.Generic.List<Rect>(); // every touch button on the screen, in the panel's parent
            if (ShowTouchControls && touchBtns != null && touchBtns.Length > 0)
            {
                foreach (var b in touchBtns)
                {
                    if (b == null || b.rt == null || !b.rt.gameObject.activeInHierarchy) continue;
                    var r = b.rt.rect;
                    Vector2 p = parent.InverseTransformPoint(b.rt.TransformPoint(r.min)), q = parent.InverseTransformPoint(b.rt.TransformPoint(r.max));
                    buttons.Add(Rect.MinMaxRect(Mathf.Min(p.x, q.x), Mathf.Min(p.y, q.y), Mathf.Max(p.x, q.x), Mathf.Max(p.y, q.y)));
                }
                // only the cluster of action buttons: the side of the screen with more of them (the right, or the left in a left-handed
                // layout). Taken with the stick and LEVEL on the other side, the panel went to the middle of the top, under the callouts.
                int right = 0, left = 0;
                foreach (var r in buttons) if (r.center.x >= pr.center.x) right++; else left++;
                float top = float.MinValue, lo = float.MaxValue, hi = float.MinValue;
                foreach (var r in buttons)
                {
                    if ((r.center.x >= pr.center.x) != (right >= left)) continue;
                    top = Mathf.Max(top, r.yMax); lo = Mathf.Min(lo, r.xMin); hi = Mathf.Max(hi, r.xMax);
                }
                if (top > float.MinValue) at = new Vector2((lo + hi) * .5f, top + 14f + HoldH * .5f);
            }
            float xLo = pr.xMin + HoldW * .5f + 8f, xHi = pr.xMax - HoldW * .5f - 8f;
            at.x = Mathf.Clamp(at.x, xLo, xHi);
            at.y = Mathf.Clamp(at.y, pr.yMin + HoldH * .5f + 8f, pr.yMax - HoldH * .5f - 150f); // under the fighter plates at the top
            // Build 008: where the free area is short (an iPhone's notch and home bar) there is no room between the plates and the highest
            // buttons, and the panel lay over GRAB: it goes aside, toward the middle, until it is clear of them all
            bool Clear(float x)
            {
                var r = new Rect(x - HoldW * .5f - 6f, at.y - HoldH * .5f - 6f, HoldW + 12f, HoldH + 12f);
                foreach (var q in buttons) if (q.Overlaps(r)) return false;
                return true;
            }
            if (buttons.Count > 0 && !Clear(at.x))
            {
                float step = at.x > pr.center.x ? -8f : 8f;
                for (float x = at.x + step; x >= xLo - 1f && x <= xHi + 1f; x += step)
                    if (Clear(x)) { at.x = x; break; }
            }
            holdRt.anchorMin = holdRt.anchorMax = new Vector2(.5f, .5f);
            holdRt.anchoredPosition = holdBase = at - pr.center;
        }

        /// <summary>Once a frame in a fight: shows the player's side of a grip battle while a hold is on.</summary>
        void UpdateHold(FightSim sim, float dt)
        {
            var hs = sim.hold;
            bool on = hs != null && hs.tapAt < 0f && sim.phase == FightPhase.Fighting;
            // Build 008 (the robot): when the hold is over, so is the panel, at once: "ESCAPED THE REAR-NAKED CHOKE" and the tap come in its place
            if (!on) holdAlpha = 0f;
            holdAlpha = Mathf.MoveTowards(holdAlpha, on ? 1f : 0f, dt * 7f);
            if (holdAlpha <= 0f) { if (holdRt.gameObject.activeSelf) holdRt.gameObject.SetActive(false); holdTaps = -1; return; }
            if (!holdRt.gameObject.activeSelf) { holdRt.gameObject.SetActive(true); PlaceHold(); }
            holdGroup.alpha = holdAlpha;
            if (hs == null) return; // fading out
            int me = 0;
            var gg = hs.gauge[me];
            bool att = hs.attacker == me;
            string key = hs.Named + (att ? "a" : "d");
            if (key != holdKey)
            {
                holdKey = key; holdTaps = gg.taps;
                holdTitle.text = FightSim.HoldName(hs.Named);
                holdRole.text = watching ? "" : att ? "CRANK IT" : "FIGHT IT";
                holdBarT[0].color = Corner(hs.attacker); holdBarT[1].color = Corner(1 - hs.attacker);
                holdFill[0].GetComponent<Image>().color = Corner(hs.attacker);
                holdFill[1].GetComponent<Image>().color = Corner(1 - hs.attacker);
                PlaceHold();
            }
            // a tap of the player's: in the gold the gold flashes and the panel pops, off it the needle goes red and the panel shakes
            if (gg.taps != holdTaps)
            {
                holdTaps = gg.taps;
                if (gg.last > 0) { holdGood = 1f; holdPop = 1f; } else { holdShake = 1f; }
            }
            holdGood = Mathf.MoveTowards(holdGood, 0f, dt * 4f);
            holdPop = Mathf.MoveTowards(holdPop, 0f, dt * 6f);
            holdShake = Mathf.MoveTowards(holdShake, 0f, dt * 4f);
            holdRt.localScale = Vector3.one * (1f + .05f * holdPop);
            holdRt.anchoredPosition = holdBase + new Vector2(Mathf.Sin(Time.unscaledTime * 70f) * 7f * holdShake, 0);
            holdGold.sizeDelta = new Vector2(Mathf.Max(8f, gg.width * TrackW), 28);
            holdGold.anchoredPosition = new Vector2((gg.gold - .5f) * TrackW, 0);
            holdGoldImg.color = Color.Lerp(GoldColor, Color.white, holdGood * .8f);
            holdNeedle.anchoredPosition = new Vector2((gg.needle - .5f) * TrackW, 0);
            holdNeedleImg.color = gg.lockout > 0f ? new Color(1f, .3f, .25f) : gg.InGold ? new Color(1f, .97f, .8f) : Color.white;
            holdNeedle.sizeDelta = new Vector2(gg.InGold ? 11f : 9f, 48f);
            holdFill[0].sizeDelta = new Vector2(BarW * Mathf.Clamp01(hs.gauge[hs.attacker].fill / 100f), 0);
            holdFill[1].sizeDelta = new Vector2(BarW * Mathf.Clamp01(hs.gauge[1 - hs.attacker].fill / 100f), 0);
            holdTime.sizeDelta = new Vector2(TrackW * Mathf.Clamp01(1f - hs.timer / Mathf.Max(.1f, hs.limit)), 3);
        }

        static Color Corner(int i) => i == 0 ? new Color(.95f, .32f, .3f) : new Color(.42f, .62f, 1f);

        /// <summary>Tests: what the panel shows (alpha, title, role, needle and gold in track units).</summary>
        public string DebugHoldPanel => holdRt == null || !holdRt.gameObject.activeSelf ? "hidden"
            : $"{holdGroup.alpha:0.00} {holdTitle.text} · {holdRole.text} · needle {holdNeedle.anchoredPosition.x:0} gold {holdGold.anchoredPosition.x:0}±{holdGold.sizeDelta.x * .5f:0} at {holdRt.anchoredPosition}";
        public RectTransform DebugHoldRect => holdRt;

        // ---- Build 008 (the robot): the callouts beside the panel. Over the action buttons the panel reaches into the band at the top
        // where the callouts and the announcer's line stand; in the middle of a 16:9 phone or a tablet "ESCAPED THE REAR-NAKED CHOKE"
        // lay over the panel's own words. While the panel is up they move aside, as far as they must, in smaller letters if they must.
        float bandBanner = 1100f; bool bandMoved; string bandCallout, bandAnnounce; float bandFrom = float.NaN, bandTo = float.NaN;
        const int CalloutSize = 47, AnnounceSize = 26;

        /// <summary>Once a frame, after the panel: the callout and the announcer's line keep clear of it.</summary>
        void ClearOfHold()
        {
            if (holdRt == null || calloutRt == null || announceT == null) return;
            var parent = holdRt.parent as RectTransform; var pr = parent.rect;
            bool inBand = false; float from = 0f, to = 0f;
            if (holdRt.gameObject.activeSelf && holdAlpha > 0f && screen == "fight")
            {
                Vector2 c = holdBase + pr.center; // the middle of the panel in its parent
                float lo = pr.yMax + CalloutY - CalloutH * .5f - 6f, hi = pr.yMax + CalloutY + CalloutH * .5f + 6f; // the announcer's line lies inside it
                if (c.y + HoldH * .5f > lo && c.y - HoldH * .5f < hi)
                {
                    // the free part of the band: the wider side of the panel
                    float l0 = pr.xMin + 12f, l1 = c.x - HoldW * .5f - 16f, r0 = c.x + HoldW * .5f + 16f, r1 = pr.xMax - 12f;
                    bool left = l1 - l0 >= r1 - r0;
                    from = left ? l0 : r0; to = left ? l1 : r1; inBand = to - from > 60f;
                }
            }
            if (!inBand) { UnclearOfHold(); return; }
            if (bandMoved && from == bandFrom && to == bandTo && calloutT.text == bandCallout && announceT.text == bandAnnounce) return; // nothing new
            bandMoved = true; bandFrom = from; bandTo = to; bandCallout = calloutT.text; bandAnnounce = announceT.text;
            float room = to - from, middle = pr.center.x;
            // the callout and its banner (90 wider than the words)
            calloutT.fontSize = CalloutSize;
            float words = string.IsNullOrEmpty(calloutT.text) ? 0f : calloutT.preferredWidth;
            if (words + 90f > room && words > 1f) calloutT.fontSize = Mathf.Max(20, Mathf.FloorToInt(CalloutSize * (room - 90f) / words));
            words = string.IsNullOrEmpty(calloutT.text) ? 0f : calloutT.preferredWidth;
            bandBanner = Mathf.Min(1100f, room);
            float half = Mathf.Min(bandBanner, words + 90f) * .5f;
            float x = Mathf.Clamp(middle, from + half, Mathf.Max(from + half, to - half)) - middle;
            calloutRt.anchoredPosition = new Vector2(x, calloutRt.anchoredPosition.y);
            calloutRt.sizeDelta = new Vector2(Mathf.Min(1200f, room), calloutRt.sizeDelta.y);
            if (calloutBack != null) calloutBack.rectTransform.anchoredPosition = new Vector2(x, calloutBack.rectTransform.anchoredPosition.y);
            // the announcer's line (no banner)
            announceT.fontSize = AnnounceSize;
            float said = string.IsNullOrEmpty(announceT.text) ? 0f : announceT.preferredWidth;
            if (said + 24f > room && said > 1f) announceT.fontSize = Mathf.Max(14, Mathf.FloorToInt(AnnounceSize * (room - 24f) / said));
            said = string.IsNullOrEmpty(announceT.text) ? 0f : announceT.preferredWidth;
            float halfA = Mathf.Min(room, said + 24f) * .5f;
            float xa = Mathf.Clamp(middle, from + halfA, Mathf.Max(from + halfA, to - halfA)) - middle;
            var art = announceT.rectTransform;
            art.anchoredPosition = new Vector2(xa, art.anchoredPosition.y);
            art.sizeDelta = new Vector2(Mathf.Min(1100f, room), art.sizeDelta.y);
        }

        /// <summary>The callout and the announcer's line back in the middle of the band, in their own letters.</summary>
        void UnclearOfHold()
        {
            if (!bandMoved) return;
            bandMoved = false; bandBanner = 1100f; bandFrom = bandTo = float.NaN; bandCallout = bandAnnounce = null;
            calloutT.fontSize = CalloutSize; announceT.fontSize = AnnounceSize;
            calloutRt.anchoredPosition = new Vector2(0f, calloutRt.anchoredPosition.y); calloutRt.sizeDelta = new Vector2(1200f, calloutRt.sizeDelta.y);
            if (calloutBack != null) calloutBack.rectTransform.anchoredPosition = new Vector2(0f, calloutBack.rectTransform.anchoredPosition.y);
            var art = announceT.rectTransform;
            art.anchoredPosition = new Vector2(0f, art.anchoredPosition.y); art.sizeDelta = new Vector2(1100f, art.sizeDelta.y);
        }

        /// <summary>CI: what is wrong with the place of the grip panel now: outside the free area, or over a touch button ("" when it is
        /// fine, or hidden).</summary>
        public string DebugHoldProblems()
        {
            if (holdRt == null || !holdRt.gameObject.activeSelf) return "";
            Canvas.ForceUpdateCanvases();
            var bad = new System.Text.StringBuilder();
            var parent = holdRt.parent as RectTransform; var pr = parent.rect;
            var panel = new Rect(holdBase + pr.center - new Vector2(HoldW, HoldH) * .5f, new Vector2(HoldW, HoldH));
            if (panel.xMin < pr.xMin - 1f || panel.xMax > pr.xMax + 1f || panel.yMin < pr.yMin - 1f || panel.yMax > pr.yMax + 1f)
                bad.Append($"outside the free area ({panel.xMin:0}..{panel.xMax:0} x {panel.yMin:0}..{panel.yMax:0} in {pr.xMin:0}..{pr.xMax:0} x {pr.yMin:0}..{pr.yMax:0}); ");
            if (ShowTouchControls && touchBtns != null)
                foreach (var b in touchBtns)
                {
                    if (b == null || b.rt == null || !b.rt.gameObject.activeInHierarchy) continue;
                    var r = b.rt.rect;
                    Vector2 p = parent.InverseTransformPoint(b.rt.TransformPoint(r.min)), q = parent.InverseTransformPoint(b.rt.TransformPoint(r.max));
                    if (Rect.MinMaxRect(Mathf.Min(p.x, q.x), Mathf.Min(p.y, q.y), Mathf.Max(p.x, q.x), Mathf.Max(p.y, q.y)).Overlaps(panel))
                        bad.Append("over the button ").Append(b.label != null ? b.label.text.Replace('\n', ' ') : b.rt.name).Append("; ");
                }
            return bad.ToString();
        }

        /// <summary>CI: the words under a fighter's plate (FULL MOUNT, BACK TAKEN...).</summary>
        public string DebugStatus(int i) => statusT[i].text;

        /// <summary>CI: the help line at the bottom of the picture as it reads now ("" while it is hidden).</summary>
        public string DebugHelpLine => promptBack != null && promptBack.gameObject.activeSelf ? promptT.text : "";
        /// <summary>CI: where the callout and the announcer's line stand now (x of their middles, their letter sizes).</summary>
        public string DebugBand => $"callout x {calloutRt.anchoredPosition.x:0} size {calloutT.fontSize}, line x {announceT.rectTransform.anchoredPosition.x:0} size {announceT.fontSize}";
    }
}
