using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TBC.Octagon
{
    public struct TouchState
    {
        public bool active;
        public Vector2 stick;
        public bool block, level;                                   // held
        public bool jab, cross, hook, uppercut, kick, lowKick, grapple, slip, pause; // edges this frame
    }

    /// <summary>
    /// Runtime-built uGUI HUD and menus. Landscape, laid out inside Screen.safeArea (notch / Dynamic Island / home bar).
    /// Pointer handling is custom and fully multi-touch: move, block, level and a strike can all be held at once.
    /// </summary>
    public sealed partial class OctagonHud
    {
        // ------------------------------------------------------------ primitives
        public sealed class Btn
        {
            public RectTransform rt; public Image bg; public Text label; public Action click;
            public bool round, hold, held, wasHeld, visible = true; public int pointer = int.MinValue;
            public Color idle = new Color(.10f, .12f, .16f, .78f), active = new Color(.95f, .55f, .18f, .95f);
            public bool Edge => held && !wasHeld;
        }

        public TouchState Touch;
        public Action<string> OnAction;
        public bool ShowTouchControls;

        readonly GameObject canvasGo;
        readonly Canvas canvas;
        readonly RectTransform safe;
        Rect lastSafe;
        Vector2 lastScreen;
        readonly Font font, display;
        readonly Sprite circle, rounded;
        readonly List<Btn> fightButtons = new List<Btn>();
        readonly List<Btn> menuButtons = new List<Btn>();

        // fight hud
        readonly GameObject fightRoot, touchRoot, menuRoot, pauseRoot, resultRoot, breakRoot;
        readonly Image[] barPortrait = new Image[2];
        readonly Text[] nameT = new Text[2], styleT = new Text[2], statusT = new Text[2];
        readonly RectTransform[] hpFill = new RectTransform[2], hpGhost = new RectTransform[2], stFill = new RectTransform[2], legFill = new RectTransform[2];
        readonly float[] ghost = { 1, 1 };
        readonly Text clockT, roundT, calloutT, announceT, promptT, trainingT, debugT, buildT;
        readonly RectTransform calloutRt;
        float calloutAge = 9, announceAge = 9;
        readonly RectTransform stickBase, stickKnob;
        int stickPointer = int.MinValue;
        Vector2 stickOrigin;
        readonly Btn bJab, bCross, bHook, bUpper, bKick, bLow, bBlock, bLevel, bSlip, bGrab, bPause;

        // menu
        readonly Text[] cardName = new Text[2], cardStyle = new Text[2], cardDesc = new Text[2];
        readonly Btn optMode, optDiff, optRounds, optQuality, fightBtn;
        readonly Text menuFooter;
        // pause / results / break
        readonly Text pauseHelp, resultTitle, resultDetail, resultCards, resultStats, breakTitle, breakBody;
        readonly Btn pQuality, pSound;

        public const float RefHeight = 760f;

        public OctagonHud(Transform parent)
        {
            font = OctagonFonts.Body;
            display = OctagonFonts.Display;
            circle = MakeCircle(128);
            rounded = MakeRounded(64, 16);

            canvasGo = new GameObject("Octagon HUD", typeof(RectTransform));
            canvasGo.transform.SetParent(parent, false);
            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, RefHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;

            safe = R(canvasGo.transform as RectTransform, "Safe area", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fightRoot = R(safe, "Fight HUD", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            touchRoot = R(safe, "Touch controls", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            menuRoot = R(safe, "Fighter select", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            pauseRoot = R(safe, "Pause", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            resultRoot = R(safe, "Results", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            breakRoot = R(safe, "Round break", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;

            // ---- fighter bars
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                var group = Anchored(fightRoot.transform, "Bars " + i, left ? new Vector2(0, 1) : new Vector2(1, 1), new Vector2(left ? 22 : -22, -16), new Vector2(560, 112));
                group.pivot = left ? new Vector2(0, 1) : new Vector2(1, 1);
                var plate = Img(group, "Plate", new Color(.02f, .03f, .05f, .72f), rounded);
                Stretch(plate.rectTransform, 0, 0, 0, 0);
                nameT[i] = Label(group, "NAME", 30, left ? TextAnchor.UpperLeft : TextAnchor.UpperRight, Color.white, FontStyle.Bold);
                Stretch(nameT[i].rectTransform, 16, 6, 16, 70);
                styleT[i] = Label(group, "STYLE", 17, left ? TextAnchor.UpperRight : TextAnchor.UpperLeft, new Color(.75f, .80f, .88f), FontStyle.Normal);
                Stretch(styleT[i].rectTransform, 16, 12, 16, 70);
                var hpBg = Bar(group, left, 16, 46, 528, 26, new Color(.13f, .03f, .04f, .95f));
                hpGhost[i] = Bar(hpBg.transform, left, 0, 0, 528, 26, new Color(1f, .85f, .6f, .9f)).rectTransform;
                hpFill[i] = Bar(hpBg.transform, left, 0, 0, 528, 26, left ? new Color(.86f, .10f, .16f) : new Color(.18f, .40f, .92f)).rectTransform;
                var stBg = Bar(group, left, 16, 78, 400, 12, new Color(.04f, .10f, .06f, .95f));
                stFill[i] = Bar(stBg.transform, left, 0, 0, 400, 12, new Color(.30f, .86f, .48f)).rectTransform;
                var legBg = Bar(group, left, 428, 78, 116, 12, new Color(.12f, .08f, .03f, .95f));
                legFill[i] = Bar(legBg.transform, left, 0, 0, 116, 12, new Color(.98f, .55f, .12f)).rectTransform;
                statusT[i] = Label(group, "", 16, left ? TextAnchor.UpperLeft : TextAnchor.UpperRight, new Color(1f, .78f, .35f), FontStyle.Bold);
                var srt = statusT[i].rectTransform; srt.anchorMin = new Vector2(0, 0); srt.anchorMax = new Vector2(1, 0); srt.pivot = new Vector2(.5f, 1); srt.anchoredPosition = new Vector2(0, -4); srt.sizeDelta = new Vector2(-32, 26);
            }
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                barPortrait[i] = Img(fightRoot.transform, "Portrait " + i, Color.white, null);
                barPortrait[i].preserveAspect = true; barPortrait[i].enabled = false;
                var prt = barPortrait[i].rectTransform;
                prt.anchorMin = prt.anchorMax = prt.pivot = left ? new Vector2(0, 1) : new Vector2(1, 1);
                prt.anchoredPosition = new Vector2(left ? 22 : -22, -158); prt.sizeDelta = new Vector2(84, 105);
            }
            var clockPlate = Anchored(fightRoot.transform, "Clock", new Vector2(.5f, 1), new Vector2(0, -12), new Vector2(190, 92));
            var cp = Img(clockPlate, "Plate", new Color(.02f, .03f, .05f, .8f), rounded); Stretch(cp.rectTransform, 0, 0, 0, 0);
            roundT = Label(clockPlate, "ROUND 1", 18, TextAnchor.UpperCenter, new Color(.95f, .55f, .18f), FontStyle.Bold); Stretch(roundT.rectTransform, 0, 6, 0, 0);
            clockT = Label(clockPlate, "1:30", 42, TextAnchor.LowerCenter, Color.white, FontStyle.Bold); Stretch(clockT.rectTransform, 0, 0, 0, 6);
            buildT = Label(fightRoot.transform, "OCTAGON CLASH · MOTOR CITY MMA · BUILD 003", 13, TextAnchor.UpperCenter, new Color(1, 1, 1, .45f), FontStyle.Normal);
            Place(buildT.rectTransform, new Vector2(.5f, 1), new Vector2(0, -150), new Vector2(600, 20));
            bPause = MakeButton(fightRoot.transform, "II", new Vector2(.5f, 1), new Vector2(0, -126), new Vector2(64, 40), false, false, 20, fightButtons);

            calloutT = Label(fightRoot.transform, "", 58, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            calloutRt = calloutT.rectTransform;
            Place(calloutRt, new Vector2(.5f, .5f), new Vector2(0, 150), new Vector2(1200, 90));
            announceT = Label(fightRoot.transform, "", 26, TextAnchor.MiddleCenter, new Color(.95f, .92f, .85f), FontStyle.Italic);
            Place(announceT.rectTransform, new Vector2(.5f, 1), new Vector2(0, -190), new Vector2(1100, 40));
            promptT = Label(fightRoot.transform, "", 21, TextAnchor.MiddleCenter, new Color(1f, .85f, .45f), FontStyle.Bold);
            Place(promptT.rectTransform, new Vector2(.5f, 0), new Vector2(0, 30), new Vector2(1000, 34));
            trainingT = Label(fightRoot.transform, "", 17, TextAnchor.UpperLeft, new Color(.85f, .93f, 1f), FontStyle.Normal);
            Place(trainingT.rectTransform, new Vector2(0, 1), new Vector2(170, -200), new Vector2(320, 300));
            debugT = Label(safe, "", 14, TextAnchor.LowerLeft, new Color(.7f, 1f, .7f, .9f), FontStyle.Normal);
            Place(debugT.rectTransform, new Vector2(0, 0), new Vector2(330, 120), new Vector2(640, 220));

            // ---- touch controls (bottom-right cluster, positions in canvas units from the safe-area corner)
            Vector2 br = new Vector2(1, 0);
            bBlock = MakeButton(touchRoot.transform, "BLOCK", br, new Vector2(-125, 125), new Vector2(150, 150), true, true, 22, fightButtons);
            bJab = MakeButton(touchRoot.transform, "JAB", br, new Vector2(-305, 110), new Vector2(112, 112), true, false, 20, fightButtons);
            bCross = MakeButton(touchRoot.transform, "CROSS", br, new Vector2(-285, 240), new Vector2(112, 112), true, false, 19, fightButtons);
            bHook = MakeButton(touchRoot.transform, "HOOK", br, new Vector2(-195, 340), new Vector2(104, 104), true, false, 19, fightButtons);
            bUpper = MakeButton(touchRoot.transform, "UPPER", br, new Vector2(-70, 300), new Vector2(104, 104), true, false, 18, fightButtons);
            bKick = MakeButton(touchRoot.transform, "KICK", br, new Vector2(-430, 170), new Vector2(104, 104), true, false, 19, fightButtons);
            bLow = MakeButton(touchRoot.transform, "LOW\nKICK", br, new Vector2(-430, 295), new Vector2(104, 104), true, false, 17, fightButtons);
            bGrab = MakeButton(touchRoot.transform, "GRAB", br, new Vector2(-330, 385), new Vector2(100, 100), true, false, 18, fightButtons);
            bSlip = MakeButton(touchRoot.transform, "SLIP", br, new Vector2(-450, 52), new Vector2(92, 92), true, false, 17, fightButtons);
            bLevel = MakeButton(touchRoot.transform, "LEVEL\n(hold)", br, new Vector2(-565, 110), new Vector2(98, 98), true, true, 15, fightButtons);
            bLevel.active = new Color(.30f, .65f, 1f, .95f); bBlock.active = new Color(.30f, .80f, .55f, .95f);
            // owner's touch icons (Babylon build) above each label
            Icon(bBlock, "ic_block"); Icon(bJab, "ic_jab"); Icon(bCross, "ic_jab"); Icon(bHook, "ic_hook"); Icon(bUpper, "ic_upper");
            Icon(bKick, "ic_kick"); Icon(bLow, "ic_kick"); Icon(bGrab, "ic_shoot"); Icon(bSlip, "ic_slip"); Icon(bLevel, "ic_special");
            var stickSpr = Resources.Load<Sprite>("Octagon/UI/Icons/stick_base"); var knobSpr = Resources.Load<Sprite>("Octagon/UI/Icons/knob");
            stickBase = Img(touchRoot.transform, "Stick base", stickSpr != null ? new Color(1, 1, 1, .8f) : new Color(.08f, .10f, .14f, .55f), stickSpr != null ? stickSpr : circle).rectTransform;
            Place(stickBase, new Vector2(0, 0), new Vector2(150, 150), new Vector2(190, 190));
            stickKnob = Img(stickBase, "Stick knob", knobSpr != null ? Color.white : new Color(.70f, .78f, .88f, .85f), knobSpr != null ? knobSpr : circle).rectTransform;
            Place(stickKnob, new Vector2(.5f, .5f), Vector2.zero, new Vector2(80, 80));

            // ---- fighter select
            var shade = Img(menuRoot.transform, "Shade", new Color(.01f, .015f, .03f, .55f), null); Stretch(shade.rectTransform, -400, -400, -400, -400);
            var title = Label(menuRoot.transform, "OCTAGON CLASH", 64, TextAnchor.UpperCenter, Color.white, FontStyle.Bold);
            Place(title.rectTransform, new Vector2(.5f, 1), new Vector2(0, -24), new Vector2(1000, 80));
            var sub = Label(menuRoot.transform, "MOTOR CITY MMA · BUILD 003", 18, TextAnchor.UpperCenter, new Color(.95f, .55f, .18f), FontStyle.Bold);
            Place(sub.rectTransform, new Vector2(.5f, 1), new Vector2(0, -104), new Vector2(1000, 28));
            for (int i = 0; i < 2; i++)
            {
                var card = Anchored(menuRoot.transform, "Card " + i, new Vector2(.5f, .5f), new Vector2(i == 0 ? -330 : 330, 40), new Vector2(520, 330));
                var plate = Img(card, "Plate", new Color(.03f, .04f, .07f, .86f), rounded); Stretch(plate.rectTransform, 0, 0, 0, 0);
                var head = Label(card, i == 0 ? "YOU" : "OPPONENT (CPU)", 18, TextAnchor.UpperCenter, i == 0 ? new Color(.95f, .3f, .3f) : new Color(.4f, .6f, 1f), FontStyle.Bold);
                Stretch(head.rectTransform, 0, 12, 0, 0);
                cardName[i] = Label(card, "", 46, TextAnchor.UpperCenter, Color.white, FontStyle.Bold); Stretch(cardName[i].rectTransform, 60, 42, 60, 0);
                cardStyle[i] = Label(card, "", 20, TextAnchor.UpperCenter, new Color(.95f, .75f, .45f), FontStyle.Bold); Stretch(cardStyle[i].rectTransform, 20, 104, 20, 0);
                cardDesc[i] = Label(card, "", 17, TextAnchor.UpperCenter, new Color(.82f, .86f, .92f), FontStyle.Normal); Stretch(cardDesc[i].rectTransform, 26, 176, 26, 12);
                string side = i == 0 ? "p" : "c";
                MakeButton(card, "<", new Vector2(0, 1), new Vector2(40, -66), new Vector2(64, 64), true, false, 30, menuButtons).click = () => OnAction?.Invoke(side + "-prev");
                MakeButton(card, ">", new Vector2(1, 1), new Vector2(-40, -66), new Vector2(64, 64), true, false, 30, menuButtons).click = () => OnAction?.Invoke(side + "-next");
            }
            optMode = MakeButton(menuRoot.transform, "MODE", new Vector2(.5f, 0), new Vector2(-480, 150), new Vector2(300, 64), false, false, 19, menuButtons);
            optMode.click = () => OnAction?.Invoke("mode");
            optDiff = MakeButton(menuRoot.transform, "CPU", new Vector2(.5f, 0), new Vector2(-160, 150), new Vector2(300, 64), false, false, 19, menuButtons);
            optDiff.click = () => OnAction?.Invoke("difficulty");
            optRounds = MakeButton(menuRoot.transform, "ROUNDS", new Vector2(.5f, 0), new Vector2(160, 150), new Vector2(300, 64), false, false, 19, menuButtons);
            optRounds.click = () => OnAction?.Invoke("rounds");
            optQuality = MakeButton(menuRoot.transform, "QUALITY", new Vector2(.5f, 0), new Vector2(480, 150), new Vector2(300, 64), false, false, 19, menuButtons);
            optQuality.click = () => OnAction?.Invoke("quality");
            fightBtn = MakeButton(menuRoot.transform, "FIGHT", new Vector2(.5f, 0), new Vector2(0, 62), new Vector2(380, 84), false, false, 36, menuButtons);
            fightBtn.idle = new Color(.75f, .10f, .14f, .95f);
            fightBtn.click = () => OnAction?.Invoke("start");
            menuFooter = Label(menuRoot.transform, "", 14, TextAnchor.LowerCenter, new Color(1, 1, 1, .6f), FontStyle.Normal);
            Place(menuFooter.rectTransform, new Vector2(.5f, 0), new Vector2(0, 4), new Vector2(1500, 22));

            // ---- pause
            var pShade = Img(pauseRoot.transform, "Shade", new Color(0, 0, 0, .62f), null); Stretch(pShade.rectTransform, -400, -400, -400, -400);
            var pTitle = Label(pauseRoot.transform, "PAUSED", 56, TextAnchor.UpperCenter, Color.white, FontStyle.Bold);
            Place(pTitle.rectTransform, new Vector2(.5f, 1), new Vector2(-330, -40), new Vector2(600, 70));
            string[] pIds = { "resume", "restart", "select" }, pLabels = { "RESUME", "RESTART FIGHT", "FIGHTER SELECT" };
            for (int i = 0; i < pIds.Length; i++)
            {
                string id = pIds[i];
                MakeButton(pauseRoot.transform, pLabels[i], new Vector2(.5f, 1), new Vector2(-330, -160 - i * 86), new Vector2(420, 70), false, false, 24, menuButtons).click = () => OnAction?.Invoke(id);
            }
            pQuality = MakeButton(pauseRoot.transform, "QUALITY", new Vector2(.5f, 1), new Vector2(-330, -418), new Vector2(420, 62), false, false, 20, menuButtons);
            pQuality.click = () => OnAction?.Invoke("quality");
            pSound = MakeButton(pauseRoot.transform, "SOUND", new Vector2(.5f, 1), new Vector2(-330, -490), new Vector2(420, 62), false, false, 20, menuButtons);
            pSound.click = () => OnAction?.Invoke("mute");
            pauseHelp = Label(pauseRoot.transform, "", 16, TextAnchor.UpperLeft, new Color(.88f, .92f, 1f), FontStyle.Normal);
            Place(pauseHelp.rectTransform, new Vector2(.5f, 1), new Vector2(330, -362), new Vector2(620, 640)); // rect centre: spans 42–682 px from the top

            // ---- results
            var rShade = Img(resultRoot.transform, "Shade", new Color(0, 0, 0, .66f), null); Stretch(rShade.rectTransform, -400, -400, -400, -400);
            resultTitle = Label(resultRoot.transform, "", 56, TextAnchor.UpperCenter, Color.white, FontStyle.Bold);
            Place(resultTitle.rectTransform, new Vector2(.5f, 1), new Vector2(0, -64), new Vector2(1400, 72));   // positions are rect centres
            resultDetail = Label(resultRoot.transform, "", 24, TextAnchor.UpperCenter, new Color(.95f, .6f, .2f), FontStyle.Bold);
            Place(resultDetail.rectTransform, new Vector2(.5f, 1), new Vector2(0, -124), new Vector2(1400, 34));
            resultCards = Label(resultRoot.transform, "", 18, TextAnchor.UpperCenter, new Color(.9f, .92f, .96f), FontStyle.Normal);
            Place(resultCards.rectTransform, new Vector2(.5f, 1), new Vector2(0, -208), new Vector2(1200, 110));
            resultStats = Label(resultRoot.transform, "", 18, TextAnchor.UpperCenter, new Color(.85f, .9f, 1f), FontStyle.Normal);
            Place(resultStats.rectTransform, new Vector2(.5f, 1), new Vector2(0, -440), new Vector2(1000, 330));
            MakeButton(resultRoot.transform, "REMATCH", new Vector2(.5f, 0), new Vector2(-220, 60), new Vector2(380, 78), false, false, 28, menuButtons).click = () => OnAction?.Invoke("rematch");
            MakeButton(resultRoot.transform, "FIGHTER SELECT", new Vector2(.5f, 0), new Vector2(220, 60), new Vector2(380, 78), false, false, 24, menuButtons).click = () => OnAction?.Invoke("select");

            // ---- round break
            var bPlate = Anchored(breakRoot.transform, "Break plate", new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(760, 300));
            var bp = Img(bPlate, "Plate", new Color(.02f, .03f, .05f, .86f), rounded); Stretch(bp.rectTransform, 0, 0, 0, 0);
            breakTitle = Label(bPlate, "", 38, TextAnchor.UpperCenter, Color.white, FontStyle.Bold); Stretch(breakTitle.rectTransform, 0, 16, 0, 0);
            breakBody = Label(bPlate, "", 19, TextAnchor.UpperCenter, new Color(.85f, .9f, 1f), FontStyle.Normal); Stretch(breakBody.rectTransform, 24, 76, 24, 10);

            BuildFrontEnd(canvasGo.transform as RectTransform);
            foreach (var t in canvasGo.GetComponentsInChildren<Text>(true)) if (t.fontStyle == FontStyle.Bold && t.font == font) t.fontStyle = FontStyle.Normal; // Barlow Bold is already bold
            ShowScreen("title");
            UpdateSafeArea(true);
        }

        // ------------------------------------------------------------ builders
        static RectTransform R(RectTransform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax;
            return rt;
        }

        static RectTransform Anchored(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rt = R(parent as RectTransform, name, anchor, anchor, Vector2.zero, Vector2.zero);
            rt.pivot = new Vector2(.5f, .5f); rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(.5f, .5f); rt.anchoredPosition = pos; rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt, float l, float t, float r, float b)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
        }

        Image Img(Transform parent, string name, Color c, Sprite sprite)
        {
            var rt = R(parent as RectTransform, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c; img.raycastTarget = false;
            if (sprite != null) { img.sprite = sprite; img.type = sprite == rounded ? Image.Type.Sliced : Image.Type.Simple; }
            return img;
        }

        Image Bar(Transform parent, bool left, float x, float y, float w, float h, Color c)
        {
            var img = Img(parent, "Bar", c, null);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = left ? new Vector2(0, 1) : new Vector2(1, 1);
            rt.pivot = left ? new Vector2(0, 1) : new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(left ? x : -x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return img;
        }

        Text Label(Transform parent, string s, int size, TextAnchor a, Color c, FontStyle style)
        {
            var rt = R(parent as RectTransform, "Text", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font; t.text = s; t.fontSize = size; t.alignment = a; t.color = c; t.fontStyle = style;
            t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            var o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, .7f); o.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        Btn MakeButton(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, bool round, bool hold, int fontSize, List<Btn> list)
        {
            var b = new Btn { round = round, hold = hold };
            b.rt = Anchored(parent, "Button " + text.Replace("\n", " "), anchor, pos, size);
            b.bg = Img(b.rt, "Bg", b.idle, round ? circle : rounded);
            b.label = Label(b.rt, text, fontSize, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            list.Add(b);
            return b;
        }

        void Icon(Btn b, string name)
        {
            var spr = Resources.Load<Sprite>("Octagon/UI/Icons/" + name);
            if (spr == null) return;
            var img = Img(b.rt, "Icon", new Color(1, 1, 1, .95f), spr);
            img.preserveAspect = true;
            Stretch(img.rectTransform, b.rt.sizeDelta.x * .26f, b.rt.sizeDelta.y * .14f, b.rt.sizeDelta.x * .26f, b.rt.sizeDelta.y * .40f);
            b.label.rectTransform.anchorMin = new Vector2(0, 0); b.label.rectTransform.anchorMax = new Vector2(1, .42f);
            b.label.rectTransform.offsetMin = b.label.rectTransform.offsetMax = Vector2.zero;
            b.label.fontSize = Mathf.RoundToInt(b.label.fontSize * .8f);
            b.label.transform.SetAsLastSibling();
        }

        static Sprite MakeCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "HUD circle", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size * .5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x + .5f - r, y + .5f - r).magnitude;
                float a = Mathf.Clamp01(r - d);
                float rim = Mathf.Clamp01(1 - Mathf.Abs(d - (r - 4)) / 2.5f) * .5f;
                byte v = (byte)(255 * (1 - rim * .4f));
                px[y * size + x] = new Color32(v, v, v, (byte)(a * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100);
        }

        static Sprite MakeRounded(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "HUD rounded", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(radius - x - .5f, x + .5f - (size - radius)));
                float dy = Mathf.Max(0, Mathf.Max(radius - y - .5f, y + .5f - (size - radius)));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(radius - d);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        // ------------------------------------------------------------ screens
        string screen = "";
        public string CurrentScreen => screen;

        public void ShowScreen(string s)
        {
            screen = s;
            menuRoot.SetActive(s == "menu");
            ShowFrontEnd(s);
            fightRoot.SetActive(s == "fight" || s == "pause" || s == "break" || s == "replay");
            touchRoot.SetActive(s == "fight" && ShowTouchControls);
            pauseRoot.SetActive(s == "pause");
            resultRoot.SetActive(s == "results");
            breakRoot.SetActive(s == "break");
            foreach (var b in fightButtons) { b.held = b.wasHeld = false; b.pointer = int.MinValue; }
            stickPointer = int.MinValue;
            Touch = new TouchState();
        }

        /// <summary>Editor capture only: render the HUD through a camera so batch-mode screenshots include it.</summary>
        public void AttachToCamera(Camera c)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = c; canvas.planeDistance = .5f;
            UpdateSafeArea(true);
            Canvas.ForceUpdateCanvases();
        }

        public void ShowScreenIfChanged(string s) { if (screen != s) ShowScreen(s); }

        public void UpdateSafeArea(bool force = false)
        {
            var sa = UnityEngine.Screen.safeArea;
            var scr = new Vector2(UnityEngine.Screen.width, UnityEngine.Screen.height);
            if (!force && sa == lastSafe && scr == lastScreen) return;
            lastSafe = sa; lastScreen = scr;
            if (scr.x < 1 || scr.y < 1) return;
            safe.anchorMin = new Vector2(sa.xMin / scr.x, sa.yMin / scr.y);
            safe.anchorMax = new Vector2(sa.xMax / scr.x, sa.yMax / scr.y);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
        }

        // ------------------------------------------------------------ pointers
        struct Pointer { public int id; public Vector2 pos; public bool began, ended, held; }
        readonly List<Pointer> pointers = new List<Pointer>(12);

        void GatherPointers()
        {
            pointers.Clear();
            var ts = Touchscreen.current;
            bool anyTouch = false;
            if (ts != null)
            {
                foreach (var t in ts.touches)
                {
                    var phase = t.phase.ReadValue();
                    if (phase == UnityEngine.InputSystem.TouchPhase.None) continue;
                    bool began = phase == UnityEngine.InputSystem.TouchPhase.Began;
                    bool ended = phase == UnityEngine.InputSystem.TouchPhase.Ended || phase == UnityEngine.InputSystem.TouchPhase.Canceled;
                    if (!began && !ended && !t.press.isPressed) continue;
                    pointers.Add(new Pointer { id = t.touchId.ReadValue(), pos = t.position.ReadValue(), began = began || t.press.wasPressedThisFrame, ended = ended || t.press.wasReleasedThisFrame, held = t.press.isPressed && !ended });
                    anyTouch = true;
                }
            }
            if (anyTouch && !ShowTouchControls) { ShowTouchControls = true; if (screen == "fight") touchRoot.SetActive(true); }
            var m = Mouse.current;
            if (m != null && (m.leftButton.isPressed || m.leftButton.wasReleasedThisFrame) && !anyTouch)
                pointers.Add(new Pointer { id = -1, pos = m.position.ReadValue(), began = m.leftButton.wasPressedThisFrame, ended = m.leftButton.wasReleasedThisFrame, held = m.leftButton.isPressed });
        }

        bool Hit(Btn b, Vector2 screenPos)
        {
            if (!b.visible || !b.rt.gameObject.activeInHierarchy) return false;
            if (!RectTransformUtility.RectangleContainsScreenPoint(b.rt, screenPos, null)) return false;
            if (!b.round) return true;
            var corners = new Vector3[4];
            b.rt.GetWorldCorners(corners);
            Vector2 c = (corners[0] + corners[2]) * .5f;
            float r = (corners[2].x - corners[0].x) * .5f;
            return (screenPos - c).magnitude <= r * 1.05f;
        }

        public void ProcessPointers()
        {
            GatherPointers();
            var t = new TouchState { active = pointers.Count > 0 };
            foreach (var b in fightButtons) b.wasHeld = b.held;

            if (screen == "fight")
            {
                foreach (var p in pointers)
                {
                    if (p.began)
                    {
                        bool used = false;
                        foreach (var b in fightButtons)
                            if (b.pointer == int.MinValue && Hit(b, p.pos)) { b.pointer = p.id; used = true; break; }
                        if (!used && stickPointer == int.MinValue && ShowTouchControls && p.pos.x < UnityEngine.Screen.width * .42f && p.pos.y < UnityEngine.Screen.height * .78f)
                        { stickPointer = p.id; stickOrigin = p.pos; }
                    }
                }
                foreach (var b in fightButtons)
                {
                    bool found = false;
                    foreach (var p in pointers) if (p.id == b.pointer && p.held) found = true;
                    if (!found) b.pointer = int.MinValue;
                    b.held = b.pointer != int.MinValue;
                    b.bg.color = b.held ? b.active : b.idle;
                }
                bool stickFound = false;
                foreach (var p in pointers)
                    if (p.id == stickPointer && p.held)
                    {
                        stickFound = true;
                        float radius = 80f * CanvasScale;
                        Vector2 d = (p.pos - stickOrigin) / radius;
                        t.stick = Vector2.ClampMagnitude(d, 1);
                        if (t.stick.magnitude < .12f) t.stick = Vector2.zero;
                    }
                if (!stickFound) stickPointer = int.MinValue;
                // floating stick visual
                if (stickPointer != int.MinValue)
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(touchRoot.transform as RectTransform, stickOrigin, null, out var local);
                    var parentRt = touchRoot.transform as RectTransform;
                    stickBase.anchoredPosition = local - new Vector2(parentRt.rect.xMin, parentRt.rect.yMin);
                }
                else stickBase.anchoredPosition = new Vector2(150, 150);
                stickKnob.anchoredPosition = t.stick * 62f;

                t.block = bBlock.held; t.level = bLevel.held;
                t.jab = bJab.Edge; t.cross = bCross.Edge; t.hook = bHook.Edge; t.uppercut = bUpper.Edge;
                t.kick = bKick.Edge; t.lowKick = bLow.Edge; t.grapple = bGrab.Edge; t.slip = bSlip.Edge; t.pause = bPause.Edge;
            }
            else
            {
                foreach (var p in pointers)
                {
                    if (p.began) foreach (var b in menuButtons) if (Hit(b, p.pos)) { b.pointer = p.id; b.bg.color = b.active; }
                    if (p.ended)
                        foreach (var b in menuButtons)
                            if (b.pointer == p.id)
                            {
                                b.pointer = int.MinValue; b.bg.color = b.idle;
                                if (Hit(b, p.pos)) b.click?.Invoke();
                            }
                }
            }
            Touch = t;
        }

        float CanvasScale => UnityEngine.Screen.height / RefHeight;

        // ------------------------------------------------------------ fight hud
        public void SetContextLabels(FighterState me)
        {
            bool clinch = me.mode == FighterMode.Clinch, ground = me.mode == FighterMode.Ground;
            bool dom = me.role == GrappleRole.Dominant, top = me.role == GrappleRole.Top;
            bKick.label.text = clinch ? (dom ? "KNEE" : "—") : ground ? "—" : "KICK";
            bLow.label.text = clinch || ground ? "—" : "LOW\nKICK";
            bHook.label.text = clinch || ground ? "ELBOW" : "HOOK";
            bUpper.label.text = clinch || ground ? "ELBOW" : "UPPER";
            bJab.label.text = ground ? (top ? "PUNCH" : "—") : clinch ? "SHORT" : "JAB";
            bCross.label.text = ground ? (top ? "PUNCH" : "—") : clinch ? "SHORT" : "CROSS";
            bGrab.label.text = clinch ? (dom ? "TRIP" : "PUMMEL") : ground ? (top ? "PASS" : "SWEEP") : "GRAB";
            bSlip.label.text = clinch ? (dom ? "LET GO" : "BREAK") : ground ? (top ? "STAND" : "ESCAPE") : "SLIP";
            bBlock.label.text = ground && !top ? "COVER" : "BLOCK";
        }

        public void UpdateFight(FightSim sim, float dt, bool showTraining, string trainingText)
        {
            for (int i = 0; i < 2; i++)
            {
                var s = sim.f[i];
                nameT[i].text = s.def.name;
                var ps = Portrait(s.def);
                if (barPortrait[i].sprite != ps) { barPortrait[i].sprite = ps; barPortrait[i].enabled = ps != null; }
                styleT[i].text = s.style.name.ToUpperInvariant() + " · " + (s.stance == Stance.Orthodox ? "ORTHODOX" : "SOUTHPAW");
                float hp = Mathf.Clamp01(s.hp / 100f);
                ghost[i] = Mathf.MoveTowards(ghost[i], hp, dt * (ghost[i] > hp ? .25f : 5f));
                SetFill(hpFill[i], hp, 528); SetFill(hpGhost[i], Mathf.Max(hp, ghost[i]), 528);
                stFill[i].sizeDelta = new Vector2(400 * Mathf.Clamp01(s.stamina / 100f), 12);
                legFill[i].sizeDelta = new Vector2(116 * Mathf.Clamp01(s.legDamage / 100f), 12);
                string status = "";
                if (s.stamina < 15) status = "GASSED";
                else if (s.legDamage > 55) status = "LEG COMPROMISED";
                else if (s.daze > 60) status = "HURT";
                else if (s.mode == FighterMode.Clinch) status = s.role == GrappleRole.Dominant ? "CLINCH CONTROL" : "IN THE CLINCH";
                else if (s.role == GrappleRole.Top) status = sim.ground != null && sim.ground.position == GroundPosition.Mount ? "FULL MOUNT" : "TOP · GUARD";
                else if (s.role == GrappleRole.Bottom) status = "ON BACK";
                statusT[i].text = status;
            }
            roundT.text = sim.config.training ? "TRAINING" : "ROUND " + sim.round + " / " + sim.config.rounds;
            int secs = Mathf.CeilToInt(sim.clock);
            clockT.text = (secs / 60) + ":" + (secs % 60).ToString("00");
            calloutAge += dt; announceAge += dt;
            float pop = calloutAge < .12f ? Mathf.Lerp(1.35f, 1f, calloutAge / .12f) : 1f;
            calloutRt.localScale = Vector3.one * pop;
            var cc = calloutT.color; cc.a = Mathf.Clamp01(1.6f - calloutAge * 1.1f); calloutT.color = cc;
            var ac = announceT.color; ac.a = Mathf.Clamp01(3.2f - announceAge); announceT.color = ac;
            trainingT.gameObject.SetActive(showTraining);
            if (showTraining) trainingT.text = trainingText;
            SetContextLabels(sim.f[0]);
            var me = sim.f[0];
            string prompt = "";
            if (me.mode == FighterMode.Clinch)
                prompt = me.role == GrappleRole.Dominant ? "CLINCH CONTROL — KNEE [O] · ELBOW [U] · SHORT [J/K] · TRIP [G] · LET GO [Q/E]"
                                                        : "CONTROLLED — TAP BLOCK or SLIP TO BREAK · PUMMEL FOR POSITION [G] · SHORT [J/K]";
            else if (me.mode == FighterMode.Ground)
                prompt = me.role == GrappleRole.Top ? "TOP — PUNCH [J/K] · ELBOW [U/I] · PASS TO MOUNT [G] · STAND UP [Q/E]"
                                                     : "BOTTOM — HOLD BLOCK TO COVER · TAP SLIP TO ESCAPE · SWEEP [G]";
            else if (sim.f[1].mode == FighterMode.Shoot) prompt = "TAKEDOWN! — SPRAWL [G] or LOW GUARD [SHIFT+SPACE]";
            else if (sim.f[1].mode == FighterMode.Knockdown && sim.phase == FightPhase.Fighting) prompt = "HE'S DOWN — POUNCE [G]";
            promptT.text = prompt;
        }

        static void SetFill(RectTransform rt, float v, float width) { rt.sizeDelta = new Vector2(width * Mathf.Clamp01(v), rt.sizeDelta.y); }

        public void Callout(string text, Color color)
        {
            calloutT.text = text; calloutT.color = color; calloutAge = 0;
        }

        public void Announce(string text) { announceT.text = text; announceAge = 0; }
        public void ClearCallouts() { calloutT.text = ""; announceT.text = ""; }
        public void SetDebug(string text) { debugT.text = text; }

        // ------------------------------------------------------------ menu / pause / results
        public void SetMenu(FighterDef p, FighterDef c, string pNote, string cNote, string mode, string diff, string rounds, string quality, string footer)
        {
            FighterDef[] f = { p, c }; string[] n = { pNote, cNote };
            for (int i = 0; i < 2; i++)
            {
                cardName[i].text = f[i].name;
                cardStyle[i].text = f[i].Style.name.ToUpperInvariant() + " · " + f[i].stance.ToUpperInvariant() + (string.IsNullOrEmpty(f[i].nickname) ? "" : "\n" + f[i].nickname);
                cardDesc[i].text = f[i].Style.desc + "\n\n<size=14><color=#9fb0c8>Model: " + n[i] + "</color></size>";
                cardDesc[i].supportRichText = true;
            }
            optMode.label.text = mode; optDiff.label.text = diff; optRounds.label.text = rounds; optQuality.label.text = quality;
            menuFooter.text = footer;
        }

        public void SetPause(string quality, bool muted, string help)
        {
            pQuality.label.text = quality; pSound.label.text = muted ? "SOUND: OFF" : "SOUND: ON"; pauseHelp.text = help;
        }

        public void SetResults(string title, string detail, string cards, string stats)
        {
            resultTitle.text = title; resultDetail.text = detail; resultCards.text = cards; resultStats.text = stats;
        }

        public void SetBreak(string title, string body) { breakTitle.text = title; breakBody.text = body; }

        public void Dispose()
        {
            if (canvasGo != null) OctagonUtil.Kill(canvasGo);
            if (circle != null) { OctagonUtil.Kill(circle.texture); OctagonUtil.Kill(circle); }
            if (rounded != null) { OctagonUtil.Kill(rounded.texture); OctagonUtil.Kill(rounded); }
        }
    }
}
