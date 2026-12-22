using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>
    /// Career screens. One broadcast-style layout serves create-a-fighter, the weekly hub, training, fight offers, rankings,
    /// story events and fight reports: a header with the fighter's money, fans, hype and sessions; a menu column on the
    /// left (touch, keyboard and gamepad); a detail panel on the right with portrait, text and the eleven skill bars.
    /// Build 007: a stage view (create-a-fighter) leaves the middle of the screen open for the 3D fighter: no backdrop, a narrow
    /// card on the right (a strip along the bottom on 4:3 tablets), and dragging in the open part turns the fighter.
    /// </summary>
    public sealed partial class OctagonHud
    {
        public sealed class CareerItem
        {
            public string label = "", value = "", hint = "";
            public bool enabled = true, adjust;
        }

        public sealed class CareerView
        {
            public string title = "", subtitle = "";
            public readonly List<CareerItem> items = new List<CareerItem>();
            public int focus;
            public string heading = "", headingSub = "", body = "";
            public string portrait = "";                 // Portraits/<id>; empty hides it
            public int[] attrs, attrsGhost;               // ghost: earlier values (the gain shows in gold)
            public float[] attrsProgress;                 // XP towards the next point, 0..1
            public string attrsTitle = "";
            public bool header = true;
            public string hName = "", hLine = "", hMoney = "", hFans = "", hDate = "", hPortrait = "";
            public float hHype;
            public int hEnergy = -1, hEnergyMax = 3;
            public Color accent = new Color(.84f, .11f, .16f);
            public string footer = "";
            public bool editing;                          // the focused item is being typed (caret shown)
            public bool stage;                            // the 3D fighter stands between the menu and a narrow card

            public CareerItem Add(string label, string value = "", string hint = "", bool enabled = true, bool adjust = false)
            {
                var it = new CareerItem { label = label, value = value, hint = hint, enabled = enabled, adjust = adjust };
                items.Add(it);
                return it;
            }
        }

        const int CareerRows = 10;
        const float CareerRowH = 46f, CareerRowStep = 50f, CareerListTop = 84f;
        float cStep = CareerRowStep; // from one row to the next; see SpaceRows
        GameObject careerRoot;
        RectTransform cHeader, cList, cPanel, cAttrBlock, cToastRt;
        Image cHeaderPortrait, cPanelPortrait, cPanelPortraitBg, cHypeFill, cListAccent, cPanelAccent, cToastBg;
        Text cName, cLine, cMoney, cFans, cDate, cTitle, cSubtitle, cHeading, cHeadingSub, cBody, cFooter, cAttrTitle, cToast, cHypeLabel, cSessLabel;
        readonly Image[] cPips = new Image[4];
        readonly Btn[] cRows = new Btn[CareerRows], cDec = new Btn[CareerRows], cInc = new Btn[CareerRows];
        readonly Text[] cRowValue = new Text[CareerRows];
        readonly RectTransform[] cRowLine = new RectTransform[CareerRows]; // a row with its buttons: it slides with the thumb
        readonly CanvasGroup[] cRowFade = new CanvasGroup[CareerRows];
        Btn cUp, cDown;
        GameObject cShade;
        Text cStageHint;
        bool cSkillsNarrow;
        int cFirst, cVisible = CareerRows;
        CareerView cView;
        readonly RectTransform[] cAttrFill = new RectTransform[CareerData.AttrCount], cAttrGain = new RectTransform[CareerData.AttrCount], cAttrXp = new RectTransform[CareerData.AttrCount];
        readonly Text[] cAttrName = new Text[CareerData.AttrCount], cAttrVal = new Text[CareerData.AttrCount];
        float cToastAge = 9, cCaret;
        const float AttrBarW = 1f; // bars stretch with their column

        void BuildCareer()
        {
            careerRoot = R(safe, "Career", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            var root = careerRoot.transform as RectTransform;
            var shade = Img(root, "Shade", new Color(0, 0, 0, .5f), null); Stretch(shade.rectTransform, -400, -400, -400, -400);
            cShade = shade.gameObject;

            // ---- header: who you are and what you have
            cHeader = R(root, "Header", new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -94), new Vector2(-16, -10));
            Glass(cHeader, .92f);
            var hs = Img(cHeader, "Accent", CornerRed, null); hs.rectTransform.anchorMin = Vector2.zero; hs.rectTransform.anchorMax = new Vector2(0, 1);
            hs.rectTransform.offsetMin = Vector2.zero; hs.rectTransform.offsetMax = new Vector2(6, 0);
            var pb = Img(cHeader, "Portrait bg", new Color(.25f, .03f, .05f, .9f), null);
            pb.rectTransform.anchorMin = pb.rectTransform.anchorMax = new Vector2(0, .5f); pb.rectTransform.pivot = new Vector2(0, .5f);
            pb.rectTransform.anchoredPosition = new Vector2(14, 0); pb.rectTransform.sizeDelta = new Vector2(68, 74);
            cHeaderPortrait = Img(pb.transform, "Portrait", Color.white, null); cHeaderPortrait.preserveAspect = true; Stretch(cHeaderPortrait.rectTransform, 0, 0, 0, 0);
            cName = Big(cHeader, "", 34, TextAnchor.UpperLeft, Color.white); Stretch(cName.rectTransform, 96, 4, 540, 0);
            cName.horizontalOverflow = HorizontalWrapMode.Overflow;
            cLine = Label(cHeader, "", 17, TextAnchor.UpperLeft, new Color(.85f, .89f, .96f), FontStyle.Normal); Stretch(cLine.rectTransform, 98, 50, 540, 0);
            cMoney = Big(cHeader, "", 30, TextAnchor.UpperRight, BroadcastGold);
            cMoney.rectTransform.anchorMin = cMoney.rectTransform.anchorMax = new Vector2(1, 1); cMoney.rectTransform.pivot = new Vector2(1, 1);
            cMoney.rectTransform.anchoredPosition = new Vector2(-18, -4); cMoney.rectTransform.sizeDelta = new Vector2(300, 40);
            cFans = Label(cHeader, "", 16, TextAnchor.UpperRight, Color.white, FontStyle.Normal);
            cFans.rectTransform.anchorMin = cFans.rectTransform.anchorMax = new Vector2(1, 1); cFans.rectTransform.pivot = new Vector2(1, 1);
            cFans.rectTransform.anchoredPosition = new Vector2(-18, -44); cFans.rectTransform.sizeDelta = new Vector2(330, 22);
            cDate = Label(cHeader, "", 14, TextAnchor.UpperRight, new Color(.7f, .76f, .86f), FontStyle.Normal);
            cDate.rectTransform.anchorMin = cDate.rectTransform.anchorMax = new Vector2(1, 1); cDate.rectTransform.pivot = new Vector2(1, 1);
            cDate.rectTransform.anchoredPosition = new Vector2(-18, -64); cDate.rectTransform.sizeDelta = new Vector2(330, 20);
            // hype meter and weekly sessions
            cHypeLabel = Label(cHeader, "HYPE", 13, TextAnchor.UpperLeft, new Color(1, 1, 1, .6f), FontStyle.Normal);
            cHypeLabel.rectTransform.anchorMin = cHypeLabel.rectTransform.anchorMax = new Vector2(1, 1); cHypeLabel.rectTransform.pivot = new Vector2(0, 1);
            cHypeLabel.rectTransform.anchoredPosition = new Vector2(-530, -10); cHypeLabel.rectTransform.sizeDelta = new Vector2(180, 18);
            var hypeBg = Img(cHeader, "Hype bg", new Color(1, 1, 1, .1f), null);
            hypeBg.rectTransform.anchorMin = hypeBg.rectTransform.anchorMax = new Vector2(1, 1); hypeBg.rectTransform.pivot = new Vector2(0, 1);
            hypeBg.rectTransform.anchoredPosition = new Vector2(-530, -30); hypeBg.rectTransform.sizeDelta = new Vector2(180, 10);
            cHypeFill = Img(hypeBg.transform, "Hype", new Color(1f, .45f, .15f), null);
            cHypeFill.rectTransform.anchorMin = Vector2.zero; cHypeFill.rectTransform.anchorMax = new Vector2(0, 1); cHypeFill.rectTransform.pivot = new Vector2(0, .5f);
            cHypeFill.rectTransform.offsetMin = cHypeFill.rectTransform.offsetMax = Vector2.zero;
            cSessLabel = Label(cHeader, "SESSIONS", 13, TextAnchor.UpperLeft, new Color(1, 1, 1, .6f), FontStyle.Normal);
            cSessLabel.rectTransform.anchorMin = cSessLabel.rectTransform.anchorMax = new Vector2(1, 1); cSessLabel.rectTransform.pivot = new Vector2(0, 1);
            cSessLabel.rectTransform.anchoredPosition = new Vector2(-530, -46); cSessLabel.rectTransform.sizeDelta = new Vector2(180, 18);
            for (int i = 0; i < cPips.Length; i++)
            {
                cPips[i] = Img(cHeader, "Session " + i, Color.white, circle);
                cPips[i].rectTransform.anchorMin = cPips[i].rectTransform.anchorMax = new Vector2(1, 1); cPips[i].rectTransform.pivot = new Vector2(0, 1);
                cPips[i].rectTransform.anchoredPosition = new Vector2(-530 + i * 24, -64); cPips[i].rectTransform.sizeDelta = new Vector2(16, 16);
            }

            // ---- menu column
            cList = R(root, "Menu", new Vector2(0, 0), new Vector2(0, 1), new Vector2(16, 12), new Vector2(456, -104));
            Glass(cList, .9f);
            cListAccent = Img(cList, "Accent", CornerRed, null); cListAccent.rectTransform.anchorMin = new Vector2(1, 0); cListAccent.rectTransform.anchorMax = Vector2.one;
            cListAccent.rectTransform.offsetMin = new Vector2(-4, 0); cListAccent.rectTransform.offsetMax = Vector2.zero;
            cTitle = Big(cList, "", 34, TextAnchor.UpperLeft, Color.white); Stretch(cTitle.rectTransform, 22, 8, 90, 0);
            cTitle.horizontalOverflow = HorizontalWrapMode.Overflow;
            cSubtitle = Label(cList, "", 15, TextAnchor.UpperLeft, BroadcastGold, FontStyle.Normal); Stretch(cSubtitle.rectTransform, 24, 52, 16, 0);
            for (int k = 0; k < CareerRows; k++)
            {
                int row = k;
                var line = cRowLine[k] = R(cList, "Row " + k, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                cRowFade[k] = line.gameObject.AddComponent<CanvasGroup>();
                var b = MakeButton(line, "", new Vector2(.5f, 1), new Vector2(-2, -(CareerListTop + CareerRowH * .5f + k * CareerRowStep)), new Vector2(404, CareerRowH), false, false, 21, menuButtons);
                b.label.alignment = TextAnchor.MiddleLeft; b.label.font = display; b.label.fontSize = 22;
                Stretch(b.label.rectTransform, 16, 0, 16, 0);
                b.label.horizontalOverflow = HorizontalWrapMode.Overflow;
                b.idle = new Color(.07f, .09f, .13f, .92f); b.bg.color = b.idle; b.active = new Color(.85f, .2f, .22f, .95f);
                b.click = () => OnAction?.Invoke("career-item-" + RowItem(row));
                cRows[k] = b;
                cRowValue[k] = Label(b.rt, "", 18, TextAnchor.MiddleRight, BroadcastGold, FontStyle.Normal); Stretch(cRowValue[k].rectTransform, 16, 0, 16, 0);
                cRowValue[k].horizontalOverflow = HorizontalWrapMode.Overflow;
                cDec[k] = MakeButton(line, "-", new Vector2(.5f, 1), new Vector2(124, -(CareerListTop + CareerRowH * .5f + k * CareerRowStep)), new Vector2(46, CareerRowH), false, false, 28, menuButtons);
                cDec[k].click = () => OnAction?.Invoke("career-dec-" + RowItem(row));
                cInc[k] = MakeButton(line, "+", new Vector2(.5f, 1), new Vector2(176, -(CareerListTop + CareerRowH * .5f + k * CareerRowStep)), new Vector2(46, CareerRowH), false, false, 28, menuButtons);
                cInc[k].click = () => OnAction?.Invoke("career-inc-" + RowItem(row));
                cDec[k].idle = cInc[k].idle = new Color(.12f, .14f, .2f, .95f); cDec[k].bg.color = cInc[k].bg.color = cDec[k].idle;
            }
            cUp = MakeButton(cList, "UP", new Vector2(1, 1), new Vector2(-48, -30), new Vector2(64, 34), false, false, 15, menuButtons);
            cUp.click = () => OnAction?.Invoke("career-scroll-up");
            cDown = MakeButton(cList, "MORE", new Vector2(1, 0), new Vector2(-64, 31), new Vector2(98, 38), false, false, 17, menuButtons);
            cDown.label.color = BroadcastGold;
            cDown.click = () => OnAction?.Invoke("career-scroll-down");
            cFooter = Label(cList, "", 14, TextAnchor.LowerLeft, new Color(.8f, .85f, .95f, .85f), FontStyle.Normal); Stretch(cFooter.rectTransform, 22, 0, 122, 10);

            // ---- detail panel
            cPanel = R(root, "Detail", Vector2.zero, Vector2.one, new Vector2(472, 12), new Vector2(-16, -104));
            Glass(cPanel, .9f);
            cPanelAccent = Img(cPanel, "Accent", CornerRed, null); cPanelAccent.rectTransform.anchorMin = new Vector2(0, 1); cPanelAccent.rectTransform.anchorMax = Vector2.one;
            cPanelAccent.rectTransform.offsetMin = new Vector2(0, -4); cPanelAccent.rectTransform.offsetMax = Vector2.zero;
            cPanelPortraitBg = Img(cPanel, "Portrait bg", new Color(1, 1, 1, .05f), rounded);
            cPanelPortraitBg.rectTransform.anchorMin = cPanelPortraitBg.rectTransform.anchorMax = new Vector2(0, 1); cPanelPortraitBg.rectTransform.pivot = new Vector2(0, 1);
            cPanelPortraitBg.rectTransform.anchoredPosition = new Vector2(14, -16); cPanelPortraitBg.rectTransform.sizeDelta = new Vector2(176, 220);
            cPanelPortrait = Img(cPanelPortraitBg.transform, "Portrait", Color.white, null); cPanelPortrait.preserveAspect = true; Stretch(cPanelPortrait.rectTransform, 4, 4, 4, 4);
            cHeading = Big(cPanel, "", 40, TextAnchor.UpperLeft, Color.white);
            cHeading.horizontalOverflow = HorizontalWrapMode.Overflow;
            cHeadingSub = Label(cPanel, "", 18, TextAnchor.UpperLeft, BroadcastGold, FontStyle.Normal);
            cBody = Label(cPanel, "", 18, TextAnchor.UpperLeft, new Color(.88f, .91f, .97f), FontStyle.Normal);
            cBody.supportRichText = true; cBody.lineSpacing = 1.05f;
            cAttrBlock = R(cPanel, "Skills", new Vector2(0, 0), new Vector2(1, 0), new Vector2(16, 12), new Vector2(-16, 12 + 214));
            cAttrTitle = Label(cAttrBlock, "", 15, TextAnchor.UpperLeft, BroadcastGold, FontStyle.Normal); Stretch(cAttrTitle.rectTransform, 2, 0, 2, 0);
            for (int i = 0; i < CareerData.AttrCount; i++)
            {
                int col = i < 6 ? 0 : 1, row = i < 6 ? i : i - 6;
                var cell = R(cAttrBlock, CareerData.AttrNames[i], new Vector2(col * .5f, 1), new Vector2(col * .5f + .5f, 1), new Vector2(col == 0 ? 0 : 12, -54 - row * 30), new Vector2(col == 0 ? -12 : 0, -26 - row * 30));
                cAttrName[i] = Label(cell, CareerData.AttrNames[i], 14, TextAnchor.MiddleLeft, new Color(.8f, .85f, .93f), FontStyle.Normal);
                cAttrName[i].rectTransform.anchorMin = new Vector2(0, 0); cAttrName[i].rectTransform.anchorMax = new Vector2(.44f, 1);
                cAttrName[i].rectTransform.offsetMin = cAttrName[i].rectTransform.offsetMax = Vector2.zero;
                var bg = Img(cell, "Bar bg", new Color(1, 1, 1, .08f), null);
                bg.rectTransform.anchorMin = new Vector2(.45f, .3f); bg.rectTransform.anchorMax = new Vector2(.86f, .7f);
                bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;
                cAttrGain[i] = Img(bg.transform, "Gain", BroadcastGold, null).rectTransform;
                cAttrFill[i] = Img(bg.transform, "Value", Color.white, null).rectTransform;
                foreach (var f in new[] { cAttrGain[i], cAttrFill[i] }) { f.anchorMin = Vector2.zero; f.anchorMax = new Vector2(.5f, 1); f.offsetMin = f.offsetMax = Vector2.zero; }
                var xpBg = Img(cell, "XP bg", new Color(1, 1, 1, .05f), null);
                xpBg.rectTransform.anchorMin = new Vector2(.45f, .12f); xpBg.rectTransform.anchorMax = new Vector2(.86f, .2f);
                xpBg.rectTransform.offsetMin = xpBg.rectTransform.offsetMax = Vector2.zero;
                cAttrXp[i] = Img(xpBg.transform, "XP", new Color(.45f, .8f, 1f, .9f), null).rectTransform;
                cAttrXp[i].anchorMin = Vector2.zero; cAttrXp[i].anchorMax = new Vector2(0, 1); cAttrXp[i].offsetMin = cAttrXp[i].offsetMax = Vector2.zero;
                cAttrVal[i] = Big(cell, "", 22, TextAnchor.MiddleRight, Color.white);
                cAttrVal[i].rectTransform.anchorMin = new Vector2(.86f, 0); cAttrVal[i].rectTransform.anchorMax = Vector2.one;
                cAttrVal[i].rectTransform.offsetMin = cAttrVal[i].rectTransform.offsetMax = Vector2.zero;
            }

            cStageHint = Label(root, "", 15, TextAnchor.LowerCenter, new Color(1, 1, 1, .62f), FontStyle.Normal);
            cStageHint.gameObject.SetActive(false);

            // ---- toast (training gains, bookings, story results)
            cToastRt = Anchored(root, "Toast", new Vector2(.5f, 1), new Vector2(0, ToastY), new Vector2(700, 60)); // over the header, not over the page's heading
            cToastBg = Img(cToastRt, "Plate", new Color(.02f, .03f, .05f, 1f), rounded); Stretch(cToastBg.rectTransform, 0, 0, 0, 0);
            var tEdge = Img(cToastRt, "Edge", BroadcastGold, null); tEdge.rectTransform.anchorMin = Vector2.zero; tEdge.rectTransform.anchorMax = new Vector2(0, 1);
            tEdge.rectTransform.offsetMin = Vector2.zero; tEdge.rectTransform.offsetMax = new Vector2(5, 0);
            cToast = Label(cToastRt, "", 19, TextAnchor.MiddleCenter, Color.white, FontStyle.Normal); Stretch(cToast.rectTransform, 18, 8, 18, 8);
            cToastRt.gameObject.SetActive(false);
            careerRoot.SetActive(false);
        }

        void Glass(RectTransform rt, float alpha)
        {
            var g = Img(rt, "Glass", new Color(.012f, .016f, .03f, alpha), rounded); Stretch(g.rectTransform, 0, 0, 0, 0);
            var sh = Img(rt, "Sheen", new Color(1, 1, 1, .035f), gloss); Stretch(sh.rectTransform, 0, 0, 0, 0);
            sh.rectTransform.anchorMin = new Vector2(0, 1); sh.rectTransform.offsetMin = new Vector2(0, -60);
        }

        void ShowCareer(string s)
        {
            if (careerRoot == null) return;
            careerRoot.SetActive(s == "career");
            if (s != "career") { cToastAge = 9; cToastRt.gameObject.SetActive(false); }
        }

        const float ToastY = -52f;
        public void CareerToast(string text)
        {
            if (cToast == null || string.IsNullOrEmpty(text)) return;
            cToast.text = text;
            float w = Mathf.Clamp(cToast.preferredWidth + 60, 360, 1100);
            int lines = 1; foreach (var ch in text) if (ch == '\n') lines++;
            cToastRt.sizeDelta = new Vector2(w, 30 + lines * 25);
            cToastAge = CareerToastVisible ? .2f : 0f; // one more while the last is still up: only the words change
            cToastRt.anchoredPosition = new Vector2(0, CareerToastVisible ? ToastY : cToastRt.sizeDelta.y * .5f + 24f);
            cToastRt.gameObject.SetActive(true);
        }

        public bool CareerToastVisible => cToastRt != null && cToastRt.gameObject.activeSelf;
        public string CareerToastText => cToast != null ? cToast.text : "";
        public int CareerFirstRow => cFirst;

        public int CareerFocus => cView != null ? cView.focus : 0;

        public void SetCareer(CareerView v, bool resetScroll = false)
        {
            if (resetScroll) { cFirst = 0; cPos = cFling = 0; listPointer = int.MinValue; listMoves = false; }
            if (resetScroll || v.focus != cKept) cKept = int.MinValue;
            int was = cFirst;
            cView = v;
            var accent = v.accent;
            cListAccent.color = accent; cPanelAccent.color = new Color(accent.r, accent.g, accent.b, .9f);

            // header
            cHeader.gameObject.SetActive(v.header);
            if (v.header)
            {
                cName.text = v.hName; cLine.text = v.hLine; cMoney.text = v.hMoney; cFans.text = v.hFans; cDate.text = v.hDate;
                var sp = string.IsNullOrEmpty(v.hPortrait) ? null : Spr("Portraits/" + v.hPortrait);
                cHeaderPortrait.sprite = sp; cHeaderPortrait.enabled = sp != null;
                cHypeFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(v.hHype / 100f), 1);
                cHypeFill.rectTransform.offsetMin = cHypeFill.rectTransform.offsetMax = Vector2.zero;
                bool pips = v.hEnergy >= 0;
                cSessLabel.gameObject.SetActive(pips);
                for (int i = 0; i < cPips.Length; i++)
                {
                    cPips[i].gameObject.SetActive(pips && i < Mathf.Max(v.hEnergyMax, v.hEnergy));
                    cPips[i].color = i < v.hEnergy ? new Color(.35f, .9f, .55f) : new Color(1, 1, 1, .15f);
                }
            }
            float top = v.header ? -104 : -12;
            cList.offsetMax = new Vector2(456, top);
            LayoutStage(v, top, out bool card, out bool strip);

            // list
            cTitle.text = v.title; cSubtitle.text = v.subtitle;
            int n = v.items.Count;
            // rows that fit above the footer (fewer on screens whose safe area is shorter)
            float h = cList.rect.height, room = h - CareerListTop - 58f + (CareerRowStep - CareerRowH), step = CareerRowStep;
            cVisible = h > 1 ? Mathf.Clamp(Mathf.FloorToInt(room / CareerRowStep), 4, CareerRows) : CareerRows;
            // when only one is left over, they stand a little closer: THIS WEEK has ten rows, and on an iPhone with a notch SAVE & EXIT was the one out of sight
            if (n == cVisible + 1 && n <= CareerRows && room / n >= 46f) { step = room / n; cVisible = n; }
            SpaceRows(step);
            v.focus = n == 0 ? 0 : Mathf.Clamp(v.focus, 0, n - 1);
            int moving = cVisible - Staying; // the rows that scroll
            if (cKept == int.MinValue && (n <= cVisible || v.focus < n - Staying))
            {
                if (v.focus < cFirst) cFirst = v.focus;
                if (v.focus >= cFirst + moving) cFirst = v.focus - moving + 1;
            }
            cFirst = Mathf.Clamp(cFirst, 0, LastFirst);
            if (cFirst != was) { cPos = cFirst; cFling = 0; }
            LayoutCareerRows();
            SlideRows();
            cUp.visible = cFirst > 0; cUp.rt.gameObject.SetActive(cUp.visible);
            cDown.visible = cFirst < LastFirst; cDown.rt.gameObject.SetActive(cDown.visible);
            if (cDown.visible) cDown.label.text = "MORE (" + (LastFirst - cFirst) + ")";
            var focused = n > 0 ? v.items[v.focus] : null;
            cFooter.text = !string.IsNullOrEmpty(v.footer) ? v.footer : focused != null ? focused.hint : "";

            // detail panel
            var ps = string.IsNullOrEmpty(v.portrait) ? null : Spr("Portraits/" + v.portrait);
            cPanelPortraitBg.gameObject.SetActive(ps != null);
            cPanelPortrait.sprite = ps;
            float left = ps != null ? 206 : 22;
            cHeading.text = v.heading; cHeadingSub.text = v.headingSub; cBody.text = v.body;
            TopBand(cHeading.rectTransform, left, 14, 18, 50);
            TopBand(cHeadingSub.rectTransform, left + 2, 64, 18, 28);
            bool attrs = v.attrs != null && v.attrs.Length >= CareerData.AttrCount && !strip;
            cAttrBlock.gameObject.SetActive(attrs);
            cBody.gameObject.SetActive(!strip);
            // the card is a third as wide as the panel: the name shrinks to fit, the line under it may wrap, smaller text
            cHeading.resizeTextForBestFit = card || strip; cHeading.resizeTextMinSize = 20; cHeading.resizeTextMaxSize = 36;
            cHeading.horizontalOverflow = card || strip ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            cHeading.verticalOverflow = card || strip ? VerticalWrapMode.Truncate : VerticalWrapMode.Overflow;
            cHeadingSub.fontSize = card ? 15 : 18; cBody.fontSize = card ? 16 : 18;
            Stretch(cBody.rectTransform, left + 2, string.IsNullOrEmpty(v.headingSub) ? 70 : card ? 106 : 100, 20, attrs ? (card ? 306 : 236) : 16);
            if (card) { TopBand(cHeading.rectTransform, 18, 12, 14, 46); TopBand(cHeadingSub.rectTransform, 20, 60, 14, 40); Stretch(cBody.rectTransform, 20, 106, 16, attrs ? 306 : 16); }
            LayoutSkills(card);
            if (attrs)
            {
                cAttrTitle.text = v.attrsTitle;
                for (int i = 0; i < CareerData.AttrCount; i++)
                {
                    int val = v.attrs[i];
                    int ghost = v.attrsGhost != null && i < v.attrsGhost.Length ? Mathf.Min(v.attrsGhost[i], val) : val;
                    float k = val / 100f;
                    cAttrFill[i].anchorMax = new Vector2(Mathf.Clamp01(ghost / 100f), 1);
                    cAttrGain[i].anchorMax = new Vector2(Mathf.Clamp01(k), 1);
                    cAttrFill[i].offsetMin = cAttrFill[i].offsetMax = cAttrGain[i].offsetMin = cAttrGain[i].offsetMax = Vector2.zero;
                    cAttrFill[i].GetComponent<Image>().color = SkillColor(val);
                    float xp = v.attrsProgress != null && i < v.attrsProgress.Length ? Mathf.Clamp01(v.attrsProgress[i]) : 0;
                    cAttrXp[i].anchorMax = new Vector2(xp, 1); cAttrXp[i].offsetMin = cAttrXp[i].offsetMax = Vector2.zero;
                    cAttrXp[i].parent.gameObject.SetActive(v.attrsProgress != null);
                    cAttrVal[i].text = val.ToString();
                    cAttrVal[i].color = val > ghost ? BroadcastGold : Color.white;
                }
            }
        }

        // ---- Build 007: the stage layout (create-a-fighter)
        const float StageLeft = 472f, StageMargin = 16f;

        /// <summary>How the space right of the menu is shared: a card on the right when the fighter still gets about 400 units
        /// of it, else (4:3 tablets) a strip along the bottom.</summary>
        static void StageSplit(float safeWidth, out float cardWidth, out bool strip)
        {
            float free = safeWidth - StageLeft - StageMargin;
            strip = free < 700f;
            cardWidth = strip ? 0f : Mathf.Clamp(free * .4f, 300f, 372f);
        }

        float stageLaidWidth;
        /// <summary>Every frame: a window that was resized, a phone that unfolded or an iPad in split view gets the other layout.</summary>
        void KeepStageLayout()
        {
            if (CareerStageOn && Mathf.Abs((careerRoot.transform as RectTransform).rect.width - stageLaidWidth) > 1f) SetCareer(cView);
        }
        /// <summary>Tests: the detail panel on the screen (viewport 0..1).</summary>
        public Rect DebugCareerPanel
        {
            get
            {
                var c = RootCanvas.transform as RectTransform; var r = c.rect;
                var w = new Vector3[4]; cPanel.GetWorldCorners(w);
                Vector3 a = c.InverseTransformPoint(w[0]), b = c.InverseTransformPoint(w[2]);
                return Rect.MinMaxRect((a.x - r.xMin) / r.width, (a.y - r.yMin) / r.height, (b.x - r.xMin) / r.width, (b.y - r.yMin) / r.height);
            }
        }

        void LayoutStage(CareerView v, float top, out bool card, out bool strip)
        {
            stageLaidWidth = (careerRoot.transform as RectTransform).rect.width;
            StageSplit(stageLaidWidth, out float cardW, out strip);
            strip &= v.stage;
            card = v.stage && !strip;
            cPanel.anchorMin = new Vector2(card ? 1 : 0, 0);
            cPanel.anchorMax = new Vector2(1, strip ? 0 : 1);
            cPanel.offsetMin = new Vector2(card ? -StageMargin - cardW : StageLeft, 12);
            cPanel.offsetMax = new Vector2(-StageMargin, strip ? 12 + 100 : top);
            cShade.SetActive(!v.stage);
            if (screen == "career") bgSelect.SetActive(!v.stage);
            cStageHint.gameObject.SetActive(v.stage);
            if (!v.stage) return;
            cStageHint.text = Device == PromptDevice.Gamepad ? "RIGHT STICK TURNS YOUR FIGHTER" : "DRAG TO TURN YOUR FIGHTER";
            var h = cStageHint.rectTransform;
            h.anchorMin = Vector2.zero; h.anchorMax = new Vector2(1, 0);
            h.offsetMin = new Vector2(StageLeft, strip ? 118 : 16); h.offsetMax = new Vector2(card ? -StageMargin * 2 - cardW : -StageMargin, strip ? 140 : 38);
        }

        /// <summary>The twelve skill bars (Build 008 added SUBMISSIONS): two columns of six in the wide panel, one column in the stage card.</summary>
        void LayoutSkills(bool narrow)
        {
            if (narrow == cSkillsNarrow) return;
            cSkillsNarrow = narrow;
            cAttrBlock.offsetMax = new Vector2(-16, 12 + (narrow ? 284 : 214));
            for (int i = 0; i < CareerData.AttrCount; i++)
            {
                var cell = cAttrName[i].rectTransform.parent as RectTransform;
                int col = narrow || i < 6 ? 0 : 1, row = narrow || i < 6 ? i : i - 6;
                float step = narrow ? Mathf.Min(23.4f, 258f / CareerData.AttrCount) : 30f, height = narrow ? step - .4f : 28f; // the one column fits the same 284 points
                cell.anchorMin = new Vector2(narrow ? 0 : col * .5f, 1); cell.anchorMax = new Vector2(narrow ? 1 : col * .5f + .5f, 1);
                cell.offsetMin = new Vector2(col == 0 ? 0 : 12, -26 - height - row * step);
                cell.offsetMax = new Vector2(narrow || col == 1 ? 0 : -12, -26 - row * step);
            }
        }

        /// <summary>The part of the screen (viewport 0..1) a stage view leaves open for the fighter.</summary>
        public Rect CareerStageArea(float aspect)
        {
            float w = RefHeight * aspect; // the canvas is RefHeight units high at any aspect ratio
            float x0 = safe.anchorMin.x * w, x1 = safe.anchorMax.x * w, y0 = safe.anchorMin.y * RefHeight, y1 = safe.anchorMax.y * RefHeight;
            StageSplit(x1 - x0, out float cardW, out bool strip);
            return Rect.MinMaxRect((x0 + StageLeft) / w, (y0 + (strip ? 140 : 38)) / RefHeight,
                                   (x1 - StageMargin - (strip ? 0 : cardW + StageMargin)) / w, (y1 - 8) / RefHeight);
        }

        public bool CareerStageOn => screen == "career" && cView != null && cView.stage;

        int stagePointer = int.MinValue;
        float stageLastX, stageTurn;
        /// <summary>Degrees the player has turned the fighter by dragging since the last call.</summary>
        public float TakeStageTurn() { float t = stageTurn; stageTurn = 0; return t; }

        /// <summary>From ProcessPointers: a drag that starts in the open part of the stage (not on a button) turns the fighter.</summary>
        void StagePointers()
        {
            bool held = false;
            if (CareerStageOn)
            {
                float sw = Mathf.Max(1f, UnityEngine.Screen.width), sh = Mathf.Max(1f, UnityEngine.Screen.height);
                foreach (var p in pointers)
                {
                    if (p.began && stagePointer == int.MinValue && CareerStageArea(sw / sh).Contains(new Vector2(p.pos.x / sw, p.pos.y / sh)))
                    { stagePointer = p.id; stageLastX = p.pos.x; }
                    if (p.id != stagePointer || !p.held) continue;
                    stageTurn -= (p.pos.x - stageLastX) / CanvasScale * .5f; // to the right: the near side of the body goes right
                    stageLastX = p.pos.x;
                    held = true;
                }
            }
            if (!held) stagePointer = int.MinValue;
        }

        static void TopBand(RectTransform rt, float left, float top, float right, float height)
        {
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(.5f, 1);
            rt.offsetMin = new Vector2(left, -top - height); rt.offsetMax = new Vector2(-right, -top);
        }

        static Color SkillColor(int v) =>
            v >= 90 ? new Color(1f, .8f, .3f) : v >= 75 ? new Color(.35f, .9f, .55f) : v >= 60 ? new Color(.55f, .78f, 1f) : v >= 45 ? new Color(.92f, .92f, .95f) : new Color(1f, .5f, .4f);

        void SpaceRows(float step)
        {
            if (Mathf.Abs(step - cStep) < .01f) return;
            cStep = step;
            float high = step - (CareerRowStep - CareerRowH);
            for (int k = 0; k < CareerRows; k++)
                foreach (var b in new[] { cRows[k], cDec[k], cInc[k] })
                {
                    b.rt.sizeDelta = new Vector2(b.rt.sizeDelta.x, high);
                    b.rt.anchoredPosition = new Vector2(b.rt.anchoredPosition.x, -(CareerListTop + high * .5f + k * step));
                }
        }

        void LayoutCareerRows()
        {
            var v = cView;
            for (int k = 0; k < CareerRows; k++)
            {
                int idx = RowItem(k);
                bool on = v != null && k < cVisible && idx < v.items.Count;
                var b = cRows[k];
                b.idle = k >= cVisible - Staying ? new Color(.11f, .15f, .22f, .96f) : new Color(.07f, .09f, .13f, .92f);
                b.visible = on; b.rt.gameObject.SetActive(on);
                bool adj = on && v.items[idx].adjust;
                cDec[k].visible = cInc[k].visible = adj;
                cDec[k].rt.gameObject.SetActive(adj); cInc[k].rt.gameObject.SetActive(adj);
                if (!on) continue;
                var it = v.items[idx];
                b.rt.sizeDelta = new Vector2(adj ? 300 : 404, b.rt.sizeDelta.y);
                b.rt.anchoredPosition = new Vector2(adj ? -54 : -2, b.rt.anchoredPosition.y);
                b.label.text = it.label;
                b.label.color = it.enabled ? Color.white : new Color(.5f, .54f, .62f);
                cRowValue[k].text = it.value + (v.editing && idx == v.focus ? (Mathf.Repeat(cCaret, 1f) < .55f ? "|" : " ") : "");
                cRowValue[k].color = it.enabled ? BroadcastGold : new Color(.5f, .54f, .62f);
            }
        }

        public void UpdateCareer(float dt)
        {
            if (careerRoot == null || !careerRoot.activeSelf || cView == null) return;
            cCaret += dt;
            for (int k = 0; k < CareerRows; k++)
            {
                var b = cRows[k];
                if (!b.visible || b.pointer != int.MinValue) continue;
                bool f = RowItem(k) == cView.focus;
                b.bg.color = f ? new Color(cView.accent.r * .75f, cView.accent.g * .75f, cView.accent.b * .75f, .96f) : b.idle;
                b.rt.localScale = Vector3.one * (f ? 1.02f : 1f);
            }
            if (cView.editing) LayoutCareerRows();
            RollList(dt);
            if (cToastAge < 9)
            {
                cToastAge += dt;
                // drops in from above and leaves the same way: a plate that faded out let the header's words through its own
                float inside = cToastAge < .2f ? Mathf.Sin(cToastAge / .2f * Mathf.PI * .5f) : 1f - Mathf.Pow(Mathf.Clamp01((cToastAge - 3f) / .25f), 2f);
                cToastRt.anchoredPosition = new Vector2(0, Mathf.Lerp(cToastRt.sizeDelta.y * .5f + 24f, ToastY, inside));
                if (inside <= 0) cToastRt.gameObject.SetActive(false);
            }
        }

        /// <summary>Scroll the list without moving focus (touch "UP" / "MORE" buttons).</summary>
        public void CareerScroll(int dir)
        {
            if (cView == null) return;
            cFirst = Mathf.Clamp(cFirst + dir * 3, 0, LastFirst); cPos = cFirst; cFling = 0; cKept = cView.focus;
            SetCareer(cView);
        }

        // ---- Build 007: a list longer than the screen follows the thumb, and the way on and the way out stay in view. (It had only two small buttons: on an
        // iPhone the hair and the shorts of a new fighter, and BACK in the training list, were out of sight behind MORE.)
        float cPos, cFling; // the first row shown as a fraction; rows a second once the thumb has let go
        int cKept = int.MinValue; // the row in focus when a thumb scrolled: it stays the one, also out of sight, until another is picked
        int listPointer = int.MinValue;
        float listFrom, listPos, listAt;
        bool listMoves;

        int LastFirst => cView == null ? 0 : Mathf.Max(0, cView.items.Count - cVisible);

        /// <summary>How many rows at the end of a longer list don't scroll: BACK, and the button that goes on.</summary>
        int Staying
        {
            get
            {
                int n = cView == null ? 0 : cView.items.Count;
                if (n <= cVisible || cView.items[n - 1].label != "BACK") return 0;
                string on = cView.items[n - 2].label;
                return on.StartsWith("NEXT: ") || on.StartsWith("START ") ? 2 : 1;
            }
        }

        /// <summary>The item in row k of the screen.</summary>
        int RowItem(int k) => k >= cVisible - Staying && k < cVisible ? cView.items.Count - cVisible + k : cFirst + k;

        /// <summary>From ProcessPointers, before the buttons see the touches: a swipe over the list scrolls it and presses nothing.</summary>
        void ListPointers()
        {
            bool held = false;
            float row = cStep * CanvasScale, dt = DebugFingers != null ? 1f / 60 : Mathf.Max(Time.unscaledDeltaTime, 1f / 120);
            foreach (var p in pointers)
            {
                if (p.began && listPointer == int.MinValue && LastFirst > 0 && !cView.editing && RectTransformUtility.RectangleContainsScreenPoint(cList, p.pos, null))
                {
                    listPointer = p.id; listFrom = listAt = p.pos.y; listPos = cPos;
                    listMoves = Mathf.Abs(cFling) > 2f; cFling = 0; // a thumb on a rolling list stops it, and presses nothing
                }
                if (p.id != listPointer) continue;
                held = p.held;
                if (!listMoves && Mathf.Abs(p.pos.y - listFrom) > .35f * row)
                {
                    listMoves = true; listFrom = listAt = p.pos.y; listPos = cPos;
                    foreach (var b in menuButtons) if (b.pointer == p.id) { b.pointer = int.MinValue; b.bg.color = b.idle; }
                }
                if (!listMoves) continue;
                float to = listPos + (p.pos.y - listFrom) / row, over = to - Mathf.Clamp(to, 0, LastFirst);
                if (!p.ended) { cFling = Mathf.Clamp(Mathf.Lerp(cFling, (p.pos.y - listAt) / row / dt, .5f), -25f, 25f); listAt = p.pos.y; }
                ScrollTo(to - over + Mathf.Clamp(over * .3f, -.4f, .4f)); // past the end it gives a little
            }
            if (!held) { listPointer = int.MinValue; listMoves = false; } // and what speed it has left, it rolls out
        }

        void ScrollTo(float pos)
        {
            cPos = pos;
            int first = Mathf.Clamp(Mathf.RoundToInt(pos), 0, LastFirst);
            if (first == cFirst) { SlideRows(); return; }
            cFirst = first; cKept = cView.focus;
            SetCareer(cView);
        }

        /// <summary>After a swipe the list rolls out and settles on a row.</summary>
        void RollList(float dt)
        {
            if (listPointer != int.MinValue || cFling == 0 && cPos == cFirst) return;
            float to = cPos + cFling * dt;
            cFling *= Mathf.Exp(-4.5f * dt);
            if (to < 0 || to > LastFirst || Mathf.Abs(cFling) < 1.6f)
            {
                cFling = 0;
                float rest = Mathf.Clamp(Mathf.RoundToInt(cPos), 0, LastFirst);
                to = Mathf.MoveTowards(Mathf.Lerp(cPos, rest, 1f - Mathf.Exp(-14f * dt)), rest, .01f);
            }
            ScrollTo(to);
        }

        void SlideRows()
        {
            float slide = Mathf.Clamp(cPos - cFirst, -.5f, .5f);
            int moving = cVisible - Staying;
            for (int k = 0; k < CareerRows; k++)
            {
                bool moves = k < moving;
                cRowLine[k].anchoredPosition = new Vector2(0, moves ? slide * cStep : moving < cVisible ? -4f : 0);
                // a row goes out at one end while the next one comes in at the other
                cRowFade[k].alpha = !moves ? 1 : k == 0 && slide > 0 ? 1f - 1.8f * slide : k == moving - 1 && slide < 0 ? 1f + 1.8f * slide : 1;
            }
        }

        /// <summary>Tests: what the rows of the list say now, from top to bottom, and where a row is on the screen.</summary>
        public string[] DebugCareerRows()
        {
            var rows = new System.Collections.Generic.List<string>();
            for (int k = 0; k < CareerRows; k++) if (cRows[k].visible) rows.Add(cRows[k].label.text);
            return rows.ToArray();
        }
        public Vector2 DebugCareerRowAt(int k) { var c = new Vector3[4]; cRows[k].rt.GetWorldCorners(c); return (c[0] + c[2]) * .5f; }
        public float DebugCareerScrollAt => cPos;

        /// <summary>Configurable results buttons (career fights show CONTINUE instead of REMATCH / FIGHTER SELECT).</summary>
        public void SetResultButtons(string labelA, string actionA, string labelB, string actionB)
        {
            if (resultA == null) return;
            resultA.label.text = labelA; resultA.click = () => OnAction?.Invoke(actionA);
            bool b = !string.IsNullOrEmpty(labelB);
            resultB.visible = b; resultB.rt.gameObject.SetActive(b);
            if (b) { resultB.label.text = labelB; resultB.click = () => OnAction?.Invoke(actionB); }
            LayoutResultButtons();
        }

        /// <summary>Build 011: SHARE beside the results' buttons after a finish (null or empty hides it).</summary>
        public void SetResultShare(string label)
        {
            if (resultShare == null) return;
            bool on = !string.IsNullOrEmpty(label);
            resultShare.visible = on; resultShare.rt.gameObject.SetActive(on);
            if (on) resultShare.label.text = label;
            LayoutResultButtons();
        }

        /// <summary>Build 014: HIGHLIGHTS beside the results' buttons when the fight has a reel.</summary>
        public void SetResultReel(bool on)
        {
            if (resultReel == null) return;
            resultReel.visible = on; resultReel.rt.gameObject.SetActive(on);
            LayoutResultButtons();
        }
        public bool ResultReelShown => resultReel != null && resultReel.visible;

        /// <summary>Build 011: a line over the results' buttons (how the sharing went).</summary>
        public void SetResultNote(string text) { if (resultNote != null) resultNote.text = text ?? ""; }
        public string ResultNote => resultNote != null ? resultNote.text : "";
        public bool ResultShareShown => resultShare != null && resultShare.visible;

        /// <summary>The results' buttons side by side, centred: one to four of them (Build 014: HIGHLIGHTS before SHARE).</summary>
        void LayoutResultButtons()
        {
            bool b = resultB.visible, s = resultShare != null && resultShare.visible, h = resultReel != null && resultReel.visible;
            int n = 1 + (b ? 1 : 0) + (s ? 1 : 0) + (h ? 1 : 0);
            float step = n == 4 ? 390f : n == 3 ? 420f : 440f, width = n == 4 ? 360f : 380f, x = -(n - 1) * step * .5f;
            foreach (var btn in new[] { resultA, resultB, resultReel, resultShare })
                if (btn != null) btn.rt.sizeDelta = new Vector2(width, btn.rt.sizeDelta.y);
            resultA.rt.anchoredPosition = new Vector2(x, 60); x += step;
            if (b) { resultB.rt.anchoredPosition = new Vector2(x, 60); x += step; }
            if (h) { resultReel.rt.anchoredPosition = new Vector2(x, 60); x += step; }
            if (s) resultShare.rt.anchoredPosition = new Vector2(x, 60);
        }

        /// <summary>Pause menu rows (career fights cannot be restarted; they can be forfeited).</summary>
        public void SetPauseButtons(bool career, bool drill)
        {
            if (pauseBtns[1] == null) return;
            pauseBtns[1].visible = !career; pauseBtns[1].rt.gameObject.SetActive(!career);
            pauseBtns[2].label.text = career ? (drill ? "END DRILL NOW" : "FORFEIT FIGHT (LOSS)") : "FIGHTER SELECT";
            pauseBtns[2].click = () => OnAction?.Invoke(career ? "career-forfeit" : "select");
        }
    }
}
