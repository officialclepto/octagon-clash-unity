using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>Which control scheme the prompts should name.</summary>
    public enum PromptDevice { Keyboard, Gamepad, Touch }

    /// <summary>
    /// Build 004 broadcast layer: tale of the tape for the walkout, round banner, combo counters, letterbox for
    /// cinematic shots, knockdown flash, replay tag, stat-comparison panels for the round break and the results, and
    /// the console-style touch buttons. Everything is generated uGUI (no prefabs), styled after a live MMA broadcast.
    /// </summary>
    public sealed partial class OctagonHud
    {
        static readonly Color CornerRed = new Color(.84f, .11f, .16f), CornerBlue = new Color(.12f, .45f, .92f), BroadcastGold = new Color(1f, .76f, .28f);

        GameObject taleRoot, replayBug, breakPanel, resultPanel;
        RectTransform letterTop, letterBottom, replaySkip;
        Image flashImg, replayDot;
        Text replayTagText, replayLine; // Build 014: REPLAY or HIGHLIGHTS, and which moment it is
        RectTransform replayTagRt;
        Sprite ringSprite;
        float flashA, letterK, letterTarget, replayT;
        // tale of the tape
        readonly RectTransform[] taleCard = new RectTransform[2];
        readonly Image[] talePortrait = new Image[2];
        readonly Text[] taleName = new Text[2], taleNick = new Text[2], taleInfo = new Text[2], taleCorner = new Text[2];
        Text taleEvent, taleBilling, taleVs;
        // round banner
        RectTransform roundBanner;
        Text roundBannerT, roundBannerSub;
        Image roundLineA, roundLineB, roundSubBack;
        float roundBannerAge = 9;
        // combos
        readonly Text[] comboT = new Text[2];
        readonly float[] comboAge = { 9, 9 };
        // stat comparison rows
        sealed class StatRow { public Text label, a, b; public RectTransform fa, fb; }
        readonly List<StatRow> breakRows = new List<StatRow>(), resultRows = new List<StatRow>();
        Text breakHeader, breakJudges, breakNext;
        readonly Text[] breakNames = new Text[2];
        Text resWinner, resMethod, resCards, resTag;
        readonly Text[] resNames = new Text[2];
        Image resPortrait, resBelt;

        public PromptDevice Device = PromptDevice.Keyboard;
        public bool TaleVisible => taleRoot != null && taleRoot.activeSelf;
        public float LetterboxAmount => letterK;

        // ------------------------------------------------------------------ build
        static Sprite MakeGloss(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "HUD gloss", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + .5f) / h; // 0 bottom .. 1 top
                byte a = (byte)(255 * Mathf.Pow(v, 1.6f));
                for (int x = 0; x < w; x++) px[y * w + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, .5f), 100);
        }

        void FitBars()
        {
            if (barGroup[0] == null) return;
            float w = safe.rect.width;
            if (w < 1) return;
            float s = Mathf.Clamp((w - 236f) * .5f / BarPlateW, .58f, 1f);
            for (int i = 0; i < 2; i++) barGroup[i].localScale = Vector3.one * s;
        }

        void BuildBroadcast()
        {
            var canvasRt = canvasGo.transform as RectTransform;
            // letterbox + flash sit above the 3D view but under every panel
            letterTop = Img(canvasRt, "Letterbox top", Color.black, null).rectTransform;
            letterTop.anchorMin = new Vector2(0, 1); letterTop.anchorMax = Vector2.one; letterTop.pivot = new Vector2(.5f, 1); letterTop.sizeDelta = new Vector2(0, 0);
            letterBottom = Img(canvasRt, "Letterbox bottom", Color.black, null).rectTransform;
            letterBottom.anchorMin = Vector2.zero; letterBottom.anchorMax = new Vector2(1, 0); letterBottom.pivot = new Vector2(.5f, 0); letterBottom.sizeDelta = new Vector2(0, 0);
            if (artFace == null) BuildArt();
            flashImg = Img(canvasRt, "Knockdown flash", new Color(1, 1, 1, 0), artGlow);
            Stretch(flashImg.rectTransform, 0, 0, 0, 0);
            // draw order: 3D view, letterbox, flash, then every HUD panel (the safe area) on top
            flashImg.transform.SetSiblingIndex(0); letterBottom.SetSiblingIndex(0); letterTop.SetSiblingIndex(0);

            // ---- replay tag (bottom left, clear of the fighter plates) + skip hint inside the bottom bar
            replayBug = R(safe, "Replay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            var tag = Anchored(replayBug.transform, "Replay tag", new Vector2(0, 0), new Vector2(146, 122), new Vector2(230, 54));
            var rb = Img(tag, "Plate", new Color(.02f, .02f, .03f, .85f), rounded); Stretch(rb.rectTransform, 0, 0, 0, 0);
            replayDot = Img(tag, "Rec", CornerRed, circle); Place(replayDot.rectTransform, new Vector2(0, .5f), new Vector2(30, 0), new Vector2(18, 18));
            var rt = Big(tag, "REPLAY", 34, TextAnchor.MiddleLeft, Color.white); Stretch(rt.rectTransform, 50, 0, 8, 0);
            replayTagText = rt; replayTagRt = tag;
            replayLine = Label(replayBug.transform, "", 20, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, .92f), FontStyle.Bold);
            Place(replayLine.rectTransform, new Vector2(.5f, 1), new Vector2(0, -37), new Vector2(1500, 30)); // in the upper black bar
            replaySkip = Label(replayBug.transform, "TAP OR PRESS ANY BUTTON TO SKIP", 15, TextAnchor.MiddleRight, new Color(1, 1, 1, .6f), FontStyle.Normal).rectTransform;
            Place(replaySkip, new Vector2(1, 0), new Vector2(-230, 37), new Vector2(420, 22));

            // ---- round banner
            roundBanner = Anchored(fightRoot.transform, "Round banner", new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(900, 200));
            roundLineA = Img(roundBanner, "Line A", CornerRed, null); Place(roundLineA.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 62), new Vector2(620, 4));
            roundLineB = Img(roundBanner, "Line B", CornerBlue, null); Place(roundLineB.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -62), new Vector2(620, 4));
            roundBannerT = Big(roundBanner, "", 110, TextAnchor.MiddleCenter, Color.white); Stretch(roundBannerT.rectTransform, 0, 30, 0, 30);
            roundSubBack = Img(roundBanner, "Names plate", new Color(.01f, .01f, .02f, .9f), rounded); roundSubBack.type = Image.Type.Sliced; // gold on the white canvas could hardly be read
            Place(roundSubBack.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -88), new Vector2(600, 36));
            roundBannerSub = Label(roundBanner, "", 22, TextAnchor.MiddleCenter, BroadcastGold, FontStyle.Normal);
            Place(roundBannerSub.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -88), new Vector2(900, 30));
            roundBanner.gameObject.SetActive(false);

            // ---- combo counters under each plate
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                comboT[i] = Big(fightRoot.transform, "", 30, left ? TextAnchor.UpperLeft : TextAnchor.UpperRight, BroadcastGold);
                var crt = comboT[i].rectTransform;
                crt.anchorMin = crt.anchorMax = crt.pivot = left ? new Vector2(0, 1) : new Vector2(1, 1);
                crt.anchoredPosition = new Vector2(left ? 24 : -24, -150); crt.sizeDelta = new Vector2(420, 40);
            }

            // ---- tale of the tape (walkout)
            taleRoot = R(safe, "Tale of the tape", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            taleEvent = Label(taleRoot.transform, "", 22, TextAnchor.UpperCenter, BroadcastGold, FontStyle.Normal);
            Place(taleEvent.rectTransform, new Vector2(.5f, 1), new Vector2(0, -92), new Vector2(1200, 30));
            taleBilling = Big(taleRoot.transform, "", 44, TextAnchor.UpperCenter, Color.white);
            Place(taleBilling.rectTransform, new Vector2(.5f, 1), new Vector2(0, -130), new Vector2(1300, 56));
            taleVs = Big(taleRoot.transform, "VS", 120, TextAnchor.MiddleCenter, Color.white);
            Place(taleVs.rectTransform, new Vector2(.5f, 0), new Vector2(0, 150), new Vector2(300, 140));
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                Color corner = left ? CornerRed : CornerBlue;
                var card = Anchored(taleRoot.transform, "Lower third " + i, left ? new Vector2(0, 0) : new Vector2(1, 0), Vector2.zero, new Vector2(640, 190));
                card.pivot = left ? new Vector2(0, 0) : new Vector2(1, 0);
                taleCard[i] = card;
                var plate = Img(card, "Plate", new Color(.012f, .016f, .03f, .95f), rounded); Stretch(plate.rectTransform, 0, 0, 0, 0);
                var sheenImg = Img(card, "Sheen", new Color(1, 1, 1, .05f), gloss); Stretch(sheenImg.rectTransform, 0, 0, 0, 95);
                Bar(card, left, 0, 0, 10, 190, corner);
                var portBg = Bar(card, left, 18, 12, 150, 166, new Color(corner.r * .3f, corner.g * .3f, corner.b * .3f, .95f));
                talePortrait[i] = Img(portBg.transform, "Portrait", Color.white, null); talePortrait[i].preserveAspect = true;
                Stretch(talePortrait[i].rectTransform, 0, 0, 0, 0);
                var anchor = left ? TextAnchor.UpperLeft : TextAnchor.UpperRight;
                taleCorner[i] = Label(card, left ? "RED CORNER" : "BLUE CORNER", 16, anchor, corner, FontStyle.Normal);
                Stretch(taleCorner[i].rectTransform, left ? 186 : 20, 12, left ? 20 : 186, 0);
                taleName[i] = Big(card, "", 58, anchor, Color.white);
                Stretch(taleName[i].rectTransform, left ? 184 : 18, 30, left ? 18 : 184, 0);
                taleNick[i] = Label(card, "", 22, anchor, BroadcastGold, FontStyle.Normal);
                Stretch(taleNick[i].rectTransform, left ? 186 : 20, 100, left ? 20 : 186, 0);
                taleInfo[i] = Label(card, "", 18, anchor, new Color(.86f, .9f, .97f), FontStyle.Normal);
                Stretch(taleInfo[i].rectTransform, left ? 186 : 20, 128, left ? 20 : 186, 0);
            }
            BuildWalkoutUi(taleRoot.transform); // Build 007: ramp walkouts and the full tale of the tape
            taleRoot.SetActive(false);

            // ---- round break: stat comparison
            breakPanel = Anchored(breakRoot.transform, "Round stats", new Vector2(.5f, .5f), new Vector2(0, 10), new Vector2(820, 470)).gameObject;
            var bpRt = breakPanel.transform as RectTransform;
            var bpPlate = Img(bpRt, "Plate", new Color(.012f, .016f, .03f, .96f), rounded); Stretch(bpPlate.rectTransform, 0, 0, 0, 0);
            var bpSheen = Img(bpRt, "Sheen", new Color(1, 1, 1, .04f), gloss); Stretch(bpSheen.rectTransform, 0, 0, 0, 380);
            breakHeader = Big(bpRt, "END OF ROUND 1", 46, TextAnchor.UpperCenter, Color.white); Stretch(breakHeader.rectTransform, 0, 12, 0, 0);
            for (int i = 0; i < 2; i++)
            {
                breakNames[i] = Big(bpRt, "", 30, i == 0 ? TextAnchor.UpperLeft : TextAnchor.UpperRight, i == 0 ? CornerRed : CornerBlue);
                Stretch(breakNames[i].rectTransform, 16, 64, 16, 0);
            }
            for (int k = 0; k < 6; k++) breakRows.Add(Row(bpRt, 132 + k * 42, 820));
            breakJudges = Label(bpRt, "", 18, TextAnchor.UpperCenter, new Color(.9f, .92f, .97f), FontStyle.Normal); Stretch(breakJudges.rectTransform, 0, 392, 0, 0);
            breakNext = Label(bpRt, "", 18, TextAnchor.UpperCenter, BroadcastGold, FontStyle.Normal); Stretch(breakNext.rectTransform, 0, 426, 0, 0);
            // the Build 002 text block stays as the fallback, hidden under the new panel
            breakTitle.gameObject.SetActive(false); breakBody.gameObject.SetActive(false);
            breakTitle.transform.parent.gameObject.SetActive(false);

            // ---- results: winner hero + stat comparison + scorecards
            resultPanel = R(resultRoot.transform as RectTransform, "Results (broadcast)", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            var rp = resultPanel.transform as RectTransform;
            // centred block (fits 4:3 at 1013 units wide up to 21:9): portrait left of centre, title + stats right of it
            resBelt = Img(rp, "Belt glow", new Color(1f, .78f, .3f, .0f), circle);
            Place(resBelt.rectTransform, new Vector2(.5f, .5f), new Vector2(-330, 30), new Vector2(660, 660));
            var frame = Anchored(rp, "Winner frame", new Vector2(.5f, .5f), new Vector2(-330, 20), new Vector2(320, 400));
            frame.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(34, 46);
            resPortrait = Img(frame, "Winner portrait", Color.white, null); resPortrait.preserveAspect = true;
            Stretch(resPortrait.rectTransform, 0, 0, 0, 0);
            resTag = Label(rp, "WINNER", 22, TextAnchor.MiddleLeft, BroadcastGold, FontStyle.Normal);
            Place(resTag.rectTransform, new Vector2(.5f, .5f), new Vector2(150, 262), new Vector2(640, 30));
            resWinner = Big(rp, "", 72, TextAnchor.MiddleLeft, Color.white);
            Place(resWinner.rectTransform, new Vector2(.5f, .5f), new Vector2(150, 208), new Vector2(640, 84));
            resMethod = Label(rp, "", 24, TextAnchor.MiddleLeft, new Color(1f, .62f, .22f), FontStyle.Normal);
            Place(resMethod.rectTransform, new Vector2(.5f, .5f), new Vector2(150, 156), new Vector2(640, 32));
            var statsPlate = Anchored(rp, "Stats plate", new Vector2(.5f, .5f), new Vector2(150, -60), new Vector2(640, 350));
            var sp = Img(statsPlate, "Plate", new Color(.012f, .016f, .03f, .94f), rounded); Stretch(sp.rectTransform, 0, 0, 0, 0);
            for (int i = 0; i < 2; i++)
            {
                resNames[i] = Big(statsPlate, "", 24, i == 0 ? TextAnchor.UpperLeft : TextAnchor.UpperRight, i == 0 ? CornerRed : CornerBlue);
                Stretch(resNames[i].rectTransform, 16, 9, 16, 0);
            }
            for (int k = 0; k < 7; k++) resultRows.Add(Row(statsPlate, 66 + k * 41, 640));
            resCards = Label(rp, "", 16, TextAnchor.UpperCenter, new Color(.9f, .92f, .97f), FontStyle.Normal);
            Place(resCards.rectTransform, new Vector2(.5f, .5f), new Vector2(-330, -222), new Vector2(330, 66));
            resultPanel.SetActive(false);
            ShowBroadcast(screen);
        }

        StatRow Row(RectTransform parent, float y, float width)
        {
            var r = new StatRow();
            float half = width * .5f;
            r.label = Label(parent, "", 17, TextAnchor.MiddleCenter, new Color(.78f, .83f, .92f), FontStyle.Normal);
            Place(r.label.rectTransform, new Vector2(.5f, 1), new Vector2(0, -y), new Vector2(220, 30));
            r.a = Big(parent, "", 26, TextAnchor.MiddleLeft, Color.white);
            Place(r.a.rectTransform, new Vector2(.5f, 1), new Vector2(-half + 90, -y), new Vector2(150, 34));
            r.b = Big(parent, "", 26, TextAnchor.MiddleRight, Color.white);
            Place(r.b.rectTransform, new Vector2(.5f, 1), new Vector2(half - 90, -y), new Vector2(150, 34));
            var aBg = Img(parent, "Bar bg A", new Color(1, 1, 1, .06f), null);
            aBg.rectTransform.anchorMin = aBg.rectTransform.anchorMax = new Vector2(.5f, 1); aBg.rectTransform.pivot = new Vector2(1, .5f);
            aBg.rectTransform.anchoredPosition = new Vector2(-118, -y - 15); aBg.rectTransform.sizeDelta = new Vector2(half - 250, 6);
            var bBg = Img(parent, "Bar bg B", new Color(1, 1, 1, .06f), null);
            bBg.rectTransform.anchorMin = bBg.rectTransform.anchorMax = new Vector2(.5f, 1); bBg.rectTransform.pivot = new Vector2(0, .5f);
            bBg.rectTransform.anchoredPosition = new Vector2(118, -y - 15); bBg.rectTransform.sizeDelta = new Vector2(half - 250, 6);
            r.fa = Img(aBg.transform, "A", CornerRed, null).rectTransform; r.fa.anchorMin = new Vector2(1, 0); r.fa.anchorMax = Vector2.one; r.fa.pivot = new Vector2(1, .5f); r.fa.offsetMin = r.fa.offsetMax = Vector2.zero;
            r.fb = Img(bBg.transform, "B", CornerBlue, null).rectTransform; r.fb.anchorMin = Vector2.zero; r.fb.anchorMax = new Vector2(0, 1); r.fb.pivot = new Vector2(0, .5f); r.fb.offsetMin = r.fb.offsetMax = Vector2.zero;
            r.fa.sizeDelta = new Vector2(0, 0); r.fb.sizeDelta = new Vector2(0, 0);
            return r;
        }

        static void SetRow(StatRow r, string label, string a, string b, float va, float vb)
        {
            r.label.text = label; r.a.text = a; r.b.text = b;
            float max = Mathf.Max(.0001f, Mathf.Max(va, vb));
            float wa = (r.fa.parent as RectTransform).rect.width, wb = (r.fb.parent as RectTransform).rect.width;
            r.fa.sizeDelta = new Vector2(wa * Mathf.Clamp01(va / max), 0);
            r.fb.sizeDelta = new Vector2(wb * Mathf.Clamp01(vb / max), 0);
            r.a.color = va > vb ? Color.white : new Color(.75f, .78f, .85f);
            r.b.color = vb > va ? Color.white : new Color(.75f, .78f, .85f);
        }

        /// <summary>The ring sprite the touch layout editor uses, and the pause button's glass fill. Build 004 also restyled the
        /// fight buttons here; since Build 006 they are drawn by <c>StyleTouchButtons</c> (OctagonHudArt.cs) and left alone.</summary>
        void StyleTouch()
        {
            ringSprite = MakeRing(128, 5f);
            if (bPause != null) { bPause.idle = new Color(.03f, .04f, .07f, .7f); bPause.bg.color = bPause.idle; }
        }

        static Sprite MakeRing(int size, float width)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "HUD ring", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size * .5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x + .5f - r, y + .5f - r).magnitude;
                float a = Mathf.Clamp01(width * .5f + .75f - Mathf.Abs(d - (r - width * .5f - 1f)));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100);
        }

        /// <summary>Build 014: the replay's tag (REPLAY, HIGHLIGHTS) and a line in the upper black bar (which moment it is).</summary>
        public void SetReplayTag(string tag, string line)
        {
            if (replayTagText == null) return;
            replayTagText.text = tag ?? "REPLAY";
            float w = replayTagText.text.Length > 7 ? 300f : 230f;
            replayTagRt.sizeDelta = new Vector2(w, 54f); replayTagRt.anchoredPosition = new Vector2(31f + w * .5f, 122f);
            replayLine.text = line ?? "";
            var hint = replaySkip.GetComponent<Text>();
            if (hint != null) hint.text = replayTagText.text == "HIGHLIGHTS" ? "TAP FOR THE NEXT ONE" : replayTagText.text == "SHARE" ? "TAP TO STOP" : "TAP OR PRESS ANY BUTTON TO SKIP";
        }
        public string ReplayTag => replayTagText != null ? replayTagText.text : "";
        public string ReplayLine => replayLine != null ? replayLine.text : "";

        // ------------------------------------------------------------------ runtime
        void ShowBroadcast(string s)
        {
            if (taleRoot == null) return;
            taleRoot.SetActive(s == "tale");
            replayBug.SetActive(s == "replay");
            replaySkip.anchoredPosition = new Vector2(-230, InLowerBar);
            letterTarget = s == "tale" || s == "finish" || s == "replay" ? 1f : 0f;
            if (s == "share") { letterK = 0f; letterTop.sizeDelta = letterBottom.sizeDelta = Vector2.zero; } // Build 011: the clip of a finish is the fight alone from its first frame (no bars sliding away)
            if (s != "fight" && s != "finish" && s != "replay") roundBanner.gameObject.SetActive(false);
            if (s == "break") ClearCallouts();
            if (s == "results") { resultTitle.gameObject.SetActive(!resultPanel.activeSelf); }
            if (s == "replay") replayT = 0;
        }

        /// <summary>Cinematic black bars (0..1), eased.</summary>
        public void Letterbox(bool on, bool snap = false) { letterTarget = on ? 1f : 0f; if (snap) letterK = letterTarget; }
        /// <summary>The root canvas (editor captures switch it between overlay and camera space).</summary>
        public Canvas RootCanvas => canvas;
        public void Flash(float amount) { flashA = Mathf.Max(flashA, Mathf.Clamp01(amount * Comfort.FlashGain)); } // Build 019: FLASHES: REDUCED

        public void RoundBanner(string text, string sub)
        {
            roundBannerT.text = text; roundBannerSub.text = sub; roundBannerAge = 0;
            FitRoundNames();
            roundBanner.gameObject.SetActive(true);
        }

        const float NamesY = -88f; // the names under ROUND 1, below the middle of the banner

        /// <summary>Build 012: the names under ROUND 1 stand between the touch buttons, smaller if they must, then with the surnames alone, then
        /// without the names, which stand on the bars at the top anyway (the robot found a title fight's two long names under KICK).</summary>
        void FitRoundNames()
        {
            float room = RoomForRoundNames();
            bool Fits() => (roundBannerSub.preferredWidth + 44f) * 1.05f <= room; // the banner grows 4% as it stands
            string[] tries = ShorterNames(roundBannerSub.text);
            for (int i = 0; i < tries.Length; i++)
            {
                roundBannerSub.text = tries[i]; roundBannerSub.fontSize = 22;
                while (roundBannerSub.fontSize > 16 && !Fits()) roundBannerSub.fontSize--;
                if (Fits()) break;
                if (i == tries.Length - 1) roundBannerSub.fontSize = 15;
            }
            roundSubBack.rectTransform.sizeDelta = new Vector2(Mathf.Min(900f, roundBannerSub.preferredWidth + 44f), 36);
            roundSubBack.enabled = roundBannerSub.text.Length > 0;
        }

        /// <summary>"TITLE FIGHT  ·  A B  vs  C D  ·  5 ROUNDS", then with "B  vs  D", then without the names.</summary>
        static string[] ShorterNames(string sub)
        {
            const string dot = "  ·  ", vs = "  vs  ";
            var parts = sub.Split(new[] { dot }, System.StringSplitOptions.None);
            int at = System.Array.FindIndex(parts, p => p.Contains(vs));
            if (at < 0) return new[] { sub };
            var two = parts[at].Split(new[] { vs }, System.StringSplitOptions.None);
            string Last(string n) { var w = n.Trim().Split(' '); return w[w.Length - 1]; }
            var surnames = (string[])parts.Clone(); surnames[at] = Last(two[0]) + vs + Last(two[two.Length - 1]);
            var rest = new System.Collections.Generic.List<string>(parts); rest.RemoveAt(at);
            return new[] { sub, string.Join(dot, surnames), string.Join(dot, rest) };
        }

        public int DebugRoundNamesSize => roundBannerSub.fontSize;

        /// <summary>How wide the names under the round banner may be, centred, without running into a touch button at their height (measured as
        /// the banner stands once ROUND 1 has punched in: the names come in only then).</summary>
        float RoomForRoundNames()
        {
            if (!ShowTouchControls || touchBtns == null) return 900f;
            var keep = roundBanner.localScale; roundBanner.localScale = Vector3.one;
            float half = 450f, band = 22f; var c = new Vector3[4];
            // each button as the box round it, and its label too: the word sits low in the circle, where the circle itself is narrow, and two
            // lines of it may stand a little out of the button
            void Clear(RectTransform rt, float spill = 0f)
            {
                if (rt == null || !rt.gameObject.activeSelf) return;
                rt.GetWorldCorners(c);
                Vector3 a = roundBanner.InverseTransformPoint(c[0]), b = roundBanner.InverseTransformPoint(c[2]);
                float x0 = Mathf.Min(a.x, b.x), x1 = Mathf.Max(a.x, b.x), y0 = Mathf.Min(a.y, b.y), y1 = Mathf.Max(a.y, b.y);
                if (y1 + spill < NamesY - band || y0 - spill > NamesY + band) return; // above or below the line of names
                half = Mathf.Min(half, x0 > 0f ? x0 - 12f : x1 < 0f ? -x1 - 12f : 0f);
            }
            foreach (var b in touchBtns)
            {
                if (b.rt == null || !b.rt.gameObject.activeSelf) continue;
                Clear(b.rt); if (b.label != null) Clear(b.label.rectTransform, b.label.fontSize * .7f);
            }
            if (wheelPad != null && wheelPad.gameObject.activeSelf) Clear(wheelPad);
            if (swipePad != null && swipePad.gameObject.activeSelf) Clear(swipePad);
            roundBanner.localScale = keep;
            return Mathf.Max(0f, half) * 2f;
        }

        public void Combo(int fighter, int hits)
        {
            if (fighter < 0 || fighter > 1) return;
            if (hits < 2) { comboAge[fighter] = 9; comboT[fighter].text = ""; return; }
            comboT[fighter].text = hits + " HITS";
            comboAge[fighter] = 0;
        }

        /// <summary>Per-frame animation for the broadcast pieces. Called from UpdateFight and from the walkout.</summary>
        public void UpdateBroadcastOnly(float dt)
        {
            UpdateWipe(dt);
            letterK = Mathf.MoveTowards(letterK, letterTarget, dt * 2.6f);
            float bar = 74f * (1 - (1 - letterK) * (1 - letterK));
            letterTop.sizeDelta = new Vector2(0, bar); letterBottom.sizeDelta = new Vector2(0, bar);
            flashA = Mathf.MoveTowards(flashA, 0, dt * 2.4f);
            flashImg.color = new Color(1f, .95f, .86f, flashA * flashA * .16f); // a pop of warm light round the fighters (the picture itself brightens too: BroadcastLook.Flash); an even sheet of white turned the black arena grey
            flashImg.enabled = flashA > .001f;
            replayT += dt;
            if (replayBug.activeSelf) SetAlpha(replayDot, .55f + .45f * Mathf.Sin(replayT * 6f));
        }

        void UpdateBroadcast(FightSim sim, float dt)
        {
            UpdateBroadcastOnly(dt);
            // round banner: punch in, hold, fade
            if (roundBanner.gameObject.activeSelf)
            {
                roundBannerAge += dt;
                float a = roundBannerAge < .15f ? roundBannerAge / .15f : Mathf.Clamp01((1.75f - roundBannerAge) / .35f);
                float s = roundBannerAge < .18f ? Mathf.Lerp(1.4f, 1f, roundBannerAge / .18f) : 1f + (roundBannerAge - .18f) * .025f;
                roundBanner.localScale = Vector3.one * s;
                // Build 012: the names come in once ROUND 1 has punched in, at the size that keeps them clear of the buttons beside them
                float names = Mathf.Clamp01((roundBannerAge - .18f) / .12f) * Mathf.Clamp01((1.75f - roundBannerAge) / .35f);
                SetAlpha(roundBannerT, a); SetAlpha(roundBannerSub, names); SetAlpha(roundSubBack, names * .9f);
                float line = Mathf.Clamp01(roundBannerAge / .35f);
                roundLineA.rectTransform.sizeDelta = new Vector2(760 * line, 4); roundLineB.rectTransform.sizeDelta = new Vector2(760 * line, 4);
                SetAlpha(roundLineA, a); SetAlpha(roundLineB, a);
                if (roundBannerAge > 1.8f) roundBanner.gameObject.SetActive(false);
            }
            for (int i = 0; i < 2; i++)
            {
                comboAge[i] += dt;
                if (comboT[i].text.Length > 0)
                {
                    float a = Mathf.Clamp01(1.4f - comboAge[i]);
                    SetAlpha(comboT[i], a);
                    comboT[i].rectTransform.localScale = Vector3.one * (comboAge[i] < .1f ? Mathf.Lerp(1.3f, 1f, comboAge[i] / .1f) : 1f);
                    if (a <= 0) comboT[i].text = "";
                }
            }
        }

        static void SetAlpha(Graphic g, float a) { var c = g.color; c.a = a; g.color = c; }

        static string Join(params string[] parts)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var p in parts)
            {
                if (string.IsNullOrEmpty(p)) continue;
                if (sb.Length > 0) sb.Append("  ·  ");
                sb.Append(p.ToUpperInvariant());
            }
            return sb.ToString();
        }

        void DisposeBroadcast()
        {
            if (gloss != null) { OctagonUtil.Kill(gloss.texture); OctagonUtil.Kill(gloss); }
            if (ringSprite != null) { OctagonUtil.Kill(ringSprite.texture); OctagonUtil.Kill(ringSprite); }
        }

        // ------------------------------------------------------------------ tale of the tape
        public void SetTale(FighterDef a, FighterDef b, string eventLine, string billing)
        {
            FighterDef[] f = { a, b };
            for (int i = 0; i < 2; i++)
            {
                var d = f[i];
                talePortrait[i].sprite = Portrait(d);
                talePortrait[i].enabled = talePortrait[i].sprite != null;
                FitName(taleName[i], string.IsNullOrEmpty(d.fullName) ? d.name : d.fullName, 58);
                taleNick[i].text = string.IsNullOrEmpty(d.nickname) ? (d.Style != null ? d.Style.name.ToUpperInvariant() : "") : "“" + d.nickname.Trim('"', '“', '”') + "”";
                taleInfo[i].text = Join(d.record, d.weightClass, d.heightText, d.weightText) + "\n" + Join(d.hometown, d.Style != null ? d.Style.name : "", d.stance);
            }
            taleEvent.text = eventLine;
            taleBilling.text = billing;
            FillTape(a, b);
        }

        /// <summary>t: seconds into the walkout. Red corner card first, blue second, then both with VS.</summary>
        public void UpdateTale(float t, float split)
        {
            if (faceOffLine != null) SetAlpha(faceOffLine, 0); // Build 014
            tapeRoot.SetActive(false);
            SetAlpha(skipHint, 0);
            for (int i = 0; i < 2; i++)
            {
                float start = i == 0 ? .15f : split + .1f;
                float k = Ease(Mathf.Clamp01((t - start) / .45f));
                bool left = i == 0;
                float hide = left ? -700 : 700;
                float shown = left ? 26 : -26;
                taleCard[i].anchoredPosition = new Vector2(Mathf.Lerp(hide, shown, k), 98);
            }
            float vs = Mathf.Clamp01((t - split * 2f + .2f) / .3f);
            taleVs.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.8f, 1f, Ease(vs));
            SetAlpha(taleVs, vs);
            SetAlpha(taleBilling, Mathf.Clamp01(t / .4f));
            SetAlpha(taleEvent, Mathf.Clamp01(t / .4f));
        }

        // ------------------------------------------------------------------ break / results panels
        public struct Stat { public string label, a, b; public float va, vb; public Stat(string l, string a, string b, float va, float vb) { label = l; this.a = a; this.b = b; this.va = va; this.vb = vb; } }

        public void SetBreakStats(string header, string nameA, string nameB, Stat[] stats, string judges, string next)
        {
            breakHeader.text = header; FitName(breakNames[0], nameA, 30, 380f); FitName(breakNames[1], nameB, 30, 380f);
            for (int k = 0; k < breakRows.Count; k++)
            {
                bool on = k < stats.Length;
                breakRows[k].label.transform.parent.gameObject.SetActive(true);
                SetRowVisible(breakRows[k], on);
                if (on) SetRow(breakRows[k], stats[k].label, stats[k].a, stats[k].b, stats[k].va, stats[k].vb);
            }
            breakJudges.text = judges; breakNext.text = next;
        }

        static void SetRowVisible(StatRow r, bool on)
        {
            r.label.gameObject.SetActive(on); r.a.gameObject.SetActive(on); r.b.gameObject.SetActive(on);
            r.fa.parent.gameObject.SetActive(on); r.fb.parent.gameObject.SetActive(on);
        }

        /// <param name="belt">"AND NEW..." or "AND STILL..." after a title fight, or null.</param>
        public void SetResultsRich(FighterDef winner, string belt, string title, string method, string nameA, string nameB, Stat[] stats, string cards)
        {
            resultPanel.SetActive(true);
            resultTitle.gameObject.SetActive(false); resultDetail.gameObject.SetActive(false);
            resultCards.gameObject.SetActive(false); resultStats.gameObject.SetActive(false);
            resPortrait.sprite = winner != null ? Portrait(winner) : null;
            resPortrait.enabled = resPortrait.sprite != null;
            if (artGlow != null) resBelt.sprite = artGlow;
            resBelt.color = new Color(1f, .72f, .24f, belt != null ? .62f : .16f);
            resTag.text = winner == null ? "OFFICIAL RESULT" : belt != null ? belt + " UNDISPUTED CHAMPION" : "WINNER";
            FitName(resWinner, title, 72);
            resMethod.text = method;
            FitName(resNames[0], nameA, 24, 290f); FitName(resNames[1], nameB, 24, 290f);
            for (int k = 0; k < resultRows.Count; k++)
            {
                bool on = k < stats.Length;
                SetRowVisible(resultRows[k], on);
                if (on) SetRow(resultRows[k], stats[k].label, stats[k].a, stats[k].b, stats[k].va, stats[k].vb);
            }
            resCards.text = cards;
        }

        // ------------------------------------------------------------------ prompts
        /// <summary>The control for an action on the current device, e.g. Key("jab") → "J", "X" or "JAB".</summary>
        public string Key(string action)
        {
            switch (Device)
            {
                case PromptDevice.Gamepad:
                    switch (action)
                    {
                        case "jab": return "X"; case "cross": return "Y"; case "hook": return "B"; case "upper": return "RB";
                        case "kick": return "A"; case "low": return "RT"; case "grab": return "D-PAD DOWN"; case "slip": return "R-STICK";
                        case "block": return "LT"; case "level": return "LB"; case "punches": return "X/Y"; case "elbows": return "B/RB";
                    }
                    break;
                case PromptDevice.Touch:
                    switch (action)
                    {
                        case "jab": return "JAB"; case "cross": return "CROSS"; case "hook": return "HOOK"; case "upper": return "UPPER";
                        case "kick": return "KICK"; case "low": return "LOW KICK"; case "grab": return "GRAB"; case "slip": return "SLIP";
                        case "block": return "BLOCK"; case "level": return "LEVEL"; case "punches": return "JAB/CROSS"; case "elbows": return "HOOK/UPPER";
                    }
                    break;
            }
            switch (action)
            {
                case "jab": return "J"; case "cross": return "K"; case "hook": return "U"; case "upper": return "I";
                case "kick": return "O"; case "low": return "L"; case "grab": return "G"; case "slip": return "Q/E";
                case "block": return "SPACE"; case "level": return "SHIFT"; case "punches": return "J/K"; case "elbows": return "U/I";
            }
            return action.ToUpperInvariant();
        }
    }
}
