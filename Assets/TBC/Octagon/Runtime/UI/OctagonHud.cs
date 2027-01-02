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
        public bool jabHeld, crossHeld, hookHeld, uppercutHeld;     // Build 007: held punch buttons load power shots
        public int slipSide;                                        // Build 007: -1/+1 sway left/right, 2 pull back (0 = by stick)
        public int slipSteer;                                       // Build 007: a flick on SLIP steering the slip just started
        public int flick;                                           // Build 018: a swipe's direction (1 up, 2 right, 3 down, 4 left)
        public bool tap, skipAll;                                   // Build 007 walkouts: a tap anywhere / the SKIP button
    }

    /// <summary>
    /// Runtime-built uGUI HUD and menus. Landscape, laid out inside Screen.safeArea (notch / Dynamic Island / home bar).
    /// Pointer handling is custom and fully multi-touch: move, block, level and a strike can all be held at once.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // tables that never change; the test's DebugSafeArea is reset by the test
    public sealed partial class OctagonHud
    {
        // ------------------------------------------------------------ primitives
        public sealed class Btn
        {
            public RectTransform rt; public Image bg; public Text label; public Action click;
            public bool round, hold, held, wasHeld, visible = true; public int pointer = int.MinValue;
            public Image ring; public Color ringColor = new Color(1, 1, 1, .35f);
            public Image glow; public Color glowColor; // Build 006 button art: shown while held
            public Image icon; // Build 008: the KICK button shows a padlock when it is SUB
            public Color idle = new Color(.10f, .12f, .16f, .78f), active = new Color(.95f, .55f, .18f, .95f);
            public bool Edge => held && !wasHeld;
        }

        public TouchState Touch;
        public Action<string> OnAction;
        public bool ShowTouchControls;
        bool watching;
        /// <summary>The CPU plays both fighters: there is nothing to press, so no touch buttons and no help line over the fight.</summary>
        public bool Watching
        {
            get => watching;
            set { if (watching == value) return; watching = value; promptKey = -1; touchRoot.SetActive(TouchOn(screen)); }
        }
        bool resting;
        /// <summary>Between two rounds there is nothing to press either: the buttons go with the bell and come back with the next one, so the card girl has the picture to herself.</summary>
        public bool Resting
        {
            get => resting;
            set { if (resting == value) return; resting = value; touchRoot.SetActive(TouchOn(screen)); HomeCallout(); }
        }
        bool TouchOn(string s) => s == "fight" && ShowTouchControls && !watching && !resting || s == "layout";
        public bool TouchControlsVisible => touchRoot.activeInHierarchy;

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
        readonly Image calloutBack;
        const float CalloutY = -185f, CalloutH = 62f;
        readonly Image promptBack, trainingBack;
        /// <summary>CI: the line with the moves at the bottom of the picture, and the width of its plate (0: hidden).</summary>
        public string HelpLine => promptT.text;
        public float HelpPlateWidth => promptBack.gameObject.activeSelf ? promptBack.rectTransform.sizeDelta.x : 0;
        const float BarPlateW = 560f, BarX = 104f, HpW = 440f, StW = 330f, LegW = 102f;
        readonly RectTransform[] barGroup = new RectTransform[2];
        readonly Color[] hpBase = new Color[2];
        readonly float[] lastHp = { 1, 1 }, ghostHold = { 0, 0 };
        readonly Sprite gloss;
        float calloutAge = 9, announceAge = 9, announceWait;
        readonly RectTransform stickBase, stickKnob;
        int stickPointer = int.MinValue;
        Vector2 stickOrigin;
        readonly Btn bJab, bCross, bHook, bUpper, bKick, bLow, bBlock, bLevel, bSlip, bGrab, bPause;

        // menu
        readonly Text[] cardName = new Text[2], cardStyle = new Text[2], cardDesc = new Text[2];
        readonly Btn optMode, optDiff, optRounds, optQuality, fightBtn;
        readonly Text menuFooter;
        // results / break (the pause screen is OctagonHudPause.cs)
        readonly Text resultTitle, resultDetail, resultCards, resultStats, breakTitle, breakBody;
        Btn resultA, resultB, resultShare; // Build 011: SHARE after a finish (iPhone)
        Btn resultReel; // Build 014: HIGHLIGHTS
        Text resultNote;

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

            // ---- fighter bars (Build 004 broadcast plates: corner stripe, portrait, glossy damage bar with chip trail)
            gloss = MakeGloss(8, 32);
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                Color corner = left ? new Color(.84f, .11f, .16f) : new Color(.12f, .45f, .92f);
                var group = Anchored(fightRoot.transform, "Bars " + i, left ? new Vector2(0, 1) : new Vector2(1, 1), new Vector2(left ? 16 : -16, -12), new Vector2(BarPlateW, 112));
                group.pivot = left ? new Vector2(0, 1) : new Vector2(1, 1);
                barGroup[i] = group;
                var plate = Img(group, "Plate", new Color(.012f, .016f, .03f, .84f), rounded);
                Stretch(plate.rectTransform, 0, 0, 0, 0);
                var sheenTop = Img(group, "Plate sheen", new Color(1, 1, 1, .05f), gloss); Stretch(sheenTop.rectTransform, 0, 0, 0, 56);
                var stripe = Bar(group, left, 0, 0, 6, 112, corner);
                var portBg = Bar(group, left, 10, 8, 84, 96, new Color(corner.r * .35f, corner.g * .35f, corner.b * .35f, .9f));
                barPortrait[i] = Img(portBg.transform, "Portrait " + i, Color.white, null);
                barPortrait[i].preserveAspect = true; barPortrait[i].enabled = false;
                Stretch(barPortrait[i].rectTransform, 0, 0, 0, 0);
                nameT[i] = Label(group, "NAME", 34, left ? TextAnchor.UpperLeft : TextAnchor.UpperRight, Color.white, FontStyle.Normal);
                nameT[i].font = display;
                Stretch(nameT[i].rectTransform, left ? BarX : 14, 2, left ? 14 : BarX, 66);
                styleT[i] = Label(group, "STYLE", 16, left ? TextAnchor.UpperRight : TextAnchor.UpperLeft, new Color(.72f, .78f, .88f), FontStyle.Normal);
                Stretch(styleT[i].rectTransform, left ? BarX : 16, 14, left ? 16 : BarX, 66);
                var hpBg = Bar(group, left, BarX, 48, HpW, 24, new Color(.10f, .02f, .03f, .95f));
                hpGhost[i] = Bar(hpBg.transform, left, 0, 0, HpW, 24, new Color(1f, .93f, .78f, .95f)).rectTransform;
                hpFill[i] = Bar(hpBg.transform, left, 0, 0, HpW, 24, left ? new Color(.86f, .10f, .16f) : new Color(.18f, .42f, .95f)).rectTransform;
                hpBase[i] = hpFill[i].GetComponent<Image>().color;
                var hpGloss = Img(hpFill[i], "Gloss", new Color(1, 1, 1, .32f), gloss); Stretch(hpGloss.rectTransform, 0, 0, 0, 11);
                for (int k = 1; k < 10; k++) Bar(hpBg.transform, left, HpW * k / 10f - 1, 0, 2, 24, new Color(0, 0, 0, .35f)); // 10% ticks
                var stBg = Bar(group, left, BarX, 80, StW, 10, new Color(.03f, .08f, .05f, .95f));
                stFill[i] = Bar(stBg.transform, left, 0, 0, StW, 10, new Color(.30f, .86f, .48f)).rectTransform;
                var legBg = Bar(group, left, BarX + StW + 8, 80, LegW, 10, new Color(.12f, .08f, .03f, .95f));
                legFill[i] = Bar(legBg.transform, left, 0, 0, LegW, 10, new Color(.98f, .55f, .12f)).rectTransform;
                var gasT = Label(group, "STAMINA", 11, left ? TextAnchor.UpperLeft : TextAnchor.UpperRight, new Color(1, 1, 1, .45f), FontStyle.Normal);
                Stretch(gasT.rectTransform, left ? BarX : 14, 91, left ? 14 : BarX, 0);
                var legT = Label(group, "LEGS", 11, left ? TextAnchor.UpperRight : TextAnchor.UpperLeft, new Color(1, 1, 1, .45f), FontStyle.Normal);
                Stretch(legT.rectTransform, left ? BarX : 16, 91, left ? 16 : BarX, 0);
                statusT[i] = Label(group, "", 17, left ? TextAnchor.UpperLeft : TextAnchor.UpperRight, new Color(1f, .78f, .35f), FontStyle.Bold);
                var srt = statusT[i].rectTransform; srt.anchorMin = new Vector2(0, 0); srt.anchorMax = new Vector2(1, 0); srt.pivot = new Vector2(.5f, 1); srt.anchoredPosition = new Vector2(0, -4); srt.sizeDelta = new Vector2(-24, 26);
            }
            var clockPlate = Anchored(fightRoot.transform, "Clock", new Vector2(.5f, 1), new Vector2(0, -12), new Vector2(200, 96));
            clockPlate.pivot = new Vector2(.5f, 1); // hangs from the top edge like the fighter plates
            var cp = Img(clockPlate, "Plate", new Color(.012f, .016f, .03f, .86f), rounded); Stretch(cp.rectTransform, 0, 0, 0, 0);
            var cpSheen = Img(clockPlate, "Sheen", new Color(1, 1, 1, .05f), gloss); Stretch(cpSheen.rectTransform, 0, 0, 0, 48);
            var cpLine = Img(clockPlate, "Accent", new Color(.95f, .55f, .18f, .9f), null); cpLine.rectTransform.anchorMin = new Vector2(.2f, 0); cpLine.rectTransform.anchorMax = new Vector2(.8f, 0); cpLine.rectTransform.offsetMin = new Vector2(0, 0); cpLine.rectTransform.offsetMax = new Vector2(0, 3);
            roundT = Label(clockPlate, "ROUND 1", 17, TextAnchor.UpperCenter, new Color(1f, .72f, .3f), FontStyle.Bold); Stretch(roundT.rectTransform, 0, 7, 0, 0);
            clockT = Label(clockPlate, "1:30", 48, TextAnchor.LowerCenter, Color.white, FontStyle.Normal); Stretch(clockT.rectTransform, 0, 0, 0, 8);
            clockT.font = display;
            buildT = Label(fightRoot.transform, "OCTAGON CLASH · MOTOR CITY MMA · BUILD " + OctagonFightDirector.BuildNumber, 12, TextAnchor.LowerLeft, new Color(1, 1, 1, .28f), FontStyle.Normal);
            Place(buildT.rectTransform, new Vector2(0, 0), new Vector2(316, 12), new Vector2(600, 18));
            bPause = MakeButton(fightRoot.transform, "II", new Vector2(.5f, 1), new Vector2(0, -132), new Vector2(64, 40), false, false, 20, fightButtons);

            calloutBack = Img(fightRoot.transform, "Callout banner", new Color(.01f, .01f, .02f, .7f), rounded);
            // between the clock and the fighters' heads: it used to lie across their faces
            Place(calloutBack.rectTransform, new Vector2(.5f, 1), new Vector2(0, CalloutY), new Vector2(560, CalloutH));
            calloutT = Label(fightRoot.transform, "", 47, TextAnchor.MiddleCenter, Color.white, FontStyle.Normal);
            calloutT.font = display;
            calloutRt = calloutT.rectTransform;
            Place(calloutRt, new Vector2(.5f, 1), new Vector2(0, CalloutY), new Vector2(1200, CalloutH));
            announceT = Label(fightRoot.transform, "", 26, TextAnchor.MiddleCenter, new Color(.95f, .92f, .85f), FontStyle.Italic);
            Place(announceT.rectTransform, new Vector2(.5f, 1), new Vector2(0, -190), new Vector2(1100, 40));
            promptBack = Img(fightRoot.transform, "Help line plate", new Color(.01f, .01f, .02f, .9f), rounded); // yellow on the white canvas could hardly be read (blending is linear: .6 is still a pale grey)
            promptBack.type = Image.Type.Sliced; promptBack.gameObject.SetActive(false);
            Place(promptBack.rectTransform, new Vector2(.5f, 0), new Vector2(0, 30), new Vector2(600, 38));
            promptT = Label(fightRoot.transform, "", 21, TextAnchor.MiddleCenter, new Color(1f, .85f, .45f), FontStyle.Bold);
            Place(promptT.rectTransform, new Vector2(.5f, 0), new Vector2(0, 30), new Vector2(1000, 34));
            trainingBack = Img(fightRoot.transform, "Training plate", new Color(.01f, .015f, .03f, .88f), rounded); // Build 009: white words over the white canvas could hardly be read
            trainingBack.gameObject.SetActive(false);
            trainingT = Label(fightRoot.transform, "", 18, TextAnchor.UpperLeft, new Color(.85f, .93f, 1f), FontStyle.Normal);
            Place(trainingT.rectTransform, new Vector2(0, 1), new Vector2(190, -275), new Vector2(320, 300)); // below the fighter plate
            Place(trainingBack.rectTransform, new Vector2(0, 1), new Vector2(18, -125), new Vector2(320, 300)); trainingBack.rectTransform.pivot = new Vector2(0, 1);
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
            bLevel = MakeButton(touchRoot.transform, "LEVEL\nHEAD", br, new Vector2(-565, 110), new Vector2(98, 98), true, true, 15, fightButtons);
            bLevel.active = new Color(.30f, .65f, 1f, .95f); bBlock.active = new Color(.30f, .80f, .55f, .95f);
            // owner's touch icons (Babylon build) above each label
            // Build 018: the HD icons from the owner's Gemini pack (Icons/HD), the Babylon ones where there is none
            Icon(bBlock, "ic_block"); Icon(bJab, "ic_jab"); Icon(bCross, "ic_cross", "ic_jab"); Icon(bHook, "ic_hook"); Icon(bUpper, "ic_upper");
            Icon(bKick, "ic_kick"); Icon(bLow, "ic_lowkick", "ic_kick"); Icon(bGrab, "ic_grab", "ic_shoot"); Icon(bSlip, "ic_slip"); Icon(bLevel, "ic_level", "ic_special");
            StyleTouchButtons();
            var stickSpr = Resources.Load<Sprite>("Octagon/UI/Icons/stick_base"); var knobSpr = Resources.Load<Sprite>("Octagon/UI/Icons/knob");
            stickBase = Img(touchRoot.transform, "Stick base", stickSpr != null ? new Color(1, 1, 1, .8f) : new Color(.08f, .10f, .14f, .55f), stickSpr != null ? stickSpr : circle).rectTransform;
            Place(stickBase, new Vector2(0, 0), new Vector2(150, 150), new Vector2(190, 190));
            stickKnob = Img(stickBase, "Stick knob", knobSpr != null ? Color.white : new Color(.70f, .78f, .88f, .85f), knobSpr != null ? knobSpr : circle).rectTransform;
            Place(stickKnob, new Vector2(.5f, .5f), Vector2.zero, new Vector2(80, 80));

            // ---- fighter select
            var shade = Img(menuRoot.transform, "Shade", new Color(.01f, .015f, .03f, .55f), null); Stretch(shade.rectTransform, -400, -400, -400, -400);
            var title = Label(menuRoot.transform, "OCTAGON CLASH", 64, TextAnchor.UpperCenter, Color.white, FontStyle.Bold);
            Place(title.rectTransform, new Vector2(.5f, 1), new Vector2(0, -24), new Vector2(1000, 80));
            var sub = Label(menuRoot.transform, "MOTOR CITY MMA · BUILD " + OctagonFightDirector.BuildNumber, 18, TextAnchor.UpperCenter, new Color(.95f, .55f, .18f), FontStyle.Bold);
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
            resultA = MakeButton(resultRoot.transform, "REMATCH", new Vector2(.5f, 0), new Vector2(-220, 60), new Vector2(380, 78), false, false, 28, menuButtons);
            resultA.click = () => OnAction?.Invoke("rematch");
            resultB = MakeButton(resultRoot.transform, "FIGHTER SELECT", new Vector2(.5f, 0), new Vector2(220, 60), new Vector2(380, 78), false, false, 24, menuButtons);
            resultB.click = () => OnAction?.Invoke("select");
            resultShare = MakeButton(resultRoot.transform, "SHARE KO", new Vector2(.5f, 0), new Vector2(420, 60), new Vector2(380, 78), false, false, 26, menuButtons);
            resultShare.click = () => OnAction?.Invoke("share");
            resultShare.idle = new Color(.62f, .07f, .09f, .92f); resultShare.bg.color = resultShare.idle;
            resultShare.visible = false; resultShare.rt.gameObject.SetActive(false);
            resultReel = MakeButton(resultRoot.transform, "HIGHLIGHTS", new Vector2(.5f, 0), new Vector2(-420, 60), new Vector2(360, 78), false, false, 26, menuButtons);
            resultReel.click = () => OnAction?.Invoke("highlights");
            resultReel.idle = new Color(.55f, .4f, .08f, .92f); resultReel.bg.color = resultReel.idle;
            resultReel.visible = false; resultReel.rt.gameObject.SetActive(false);
            resultNote = Label(resultRoot.transform, "", 18, TextAnchor.MiddleCenter, new Color(1f, .8f, .55f), FontStyle.Bold);
            Place(resultNote.rectTransform, new Vector2(.5f, 0), new Vector2(0, 113), new Vector2(1300, 28)); // between the stats and the buttons

            // ---- round break
            var bPlate = Anchored(breakRoot.transform, "Break plate", new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(760, 300));
            var bp = Img(bPlate, "Plate", new Color(.02f, .03f, .05f, .86f), rounded); Stretch(bp.rectTransform, 0, 0, 0, 0);
            breakTitle = Label(bPlate, "", 38, TextAnchor.UpperCenter, Color.white, FontStyle.Bold); Stretch(breakTitle.rectTransform, 0, 16, 0, 0);
            breakBody = Label(bPlate, "", 19, TextAnchor.UpperCenter, new Color(.85f, .9f, 1f), FontStyle.Normal); Stretch(breakBody.rectTransform, 24, 76, 24, 10);

            BuildPause();
            BuildFrontEnd(canvasGo.transform as RectTransform);
            BuildChase(); // Build 016
            BuildBroadcast();
            BuildCareer();
            StyleTouch();
            BuildTouchLayout();
            BuildHold();
            BuildMap(); // Build 018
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
            t.font = font; t.text = s; t.fontSize = size; t.alignment = a; t.color = c;
            t.fontStyle = style == FontStyle.Bold ? FontStyle.Normal : style; // Barlow Bold and Anton are bold cuts already: Unity's fake bold on top filled the letters in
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

        /// <summary>Build 018: an icon by name, the HD one first (<paramref name="old"/>: the Babylon icon to use where there is no HD one).</summary>
        public static Sprite IconSprite(string name, string old = null) =>
            Resources.Load<Sprite>("Octagon/UI/Icons/HD/" + name) ?? Resources.Load<Sprite>("Octagon/UI/Icons/" + name) ?? (old != null ? Resources.Load<Sprite>("Octagon/UI/Icons/" + old) : null);

        void Icon(Btn b, string name, string old = null)
        {
            var spr = IconSprite(name, old);
            if (spr == null) return;
            var img = Img(b.rt, "Icon", new Color(1, 1, 1, .95f), spr);
            img.preserveAspect = true; b.icon = img;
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
            if (s == "select") selFocus = -1; // the photo grid opens on the page with the pick
            menuRoot.SetActive(s == "menu");
            ShowFrontEnd(s);
            ShowCareer(s);
            fightRoot.SetActive(s == "fight" || s == "break" || s == "finish" || s == "replay"); // the pause menu gets a clean screen
            bool bars = s != "finish" && s != "replay"; // so do the slow-motion finish and its replay: no bars, clock or buttons over them
            bool low = s == "finish"; // and the announcer's line goes into the lower black bar (it lay across the winner's back)
            if (announceT != null) Place(announceT.rectTransform, new Vector2(.5f, low ? 0 : 1), new Vector2(0, low ? InLowerBar : -190), new Vector2(1100, 40));
            HomeCallout();
            foreach (var g in barGroup) if (g != null) g.gameObject.SetActive(bars);
            if (clockT != null) clockT.transform.parent.gameObject.SetActive(bars);
            if (bPause != null) bPause.rt.gameObject.SetActive(bars);
            if (s == "pause") LayoutPause();
            touchRoot.SetActive(TouchOn(s));
            pauseRoot.SetActive(s == "pause");
            if (photoRoot != null) photoRoot.SetActive(s == "photo"); // Build 016
            resultRoot.SetActive(s == "results");
            breakRoot.SetActive(s == "break");
            foreach (var b in fightButtons) { b.held = b.wasHeld = false; b.pointer = int.MinValue; }
            stickPointer = int.MinValue;
            swipe.Cancel(); swipePointer = int.MinValue;
            Touch = new TouchState();
            ShowBroadcast(s);
            ShowTouchLayoutEditor(s);
        }

        /// <summary>Editor capture only: render the HUD through a camera so batch-mode screenshots include it.</summary>
        public void AttachToCamera(Camera c)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = c; canvas.planeDistance = .5f;
            Canvas.ForceUpdateCanvases(); // the canvas only now has the shape of this camera
            UpdateSafeArea(true);
        }

        public void ShowScreenIfChanged(string s) { if (screen != s) ShowScreen(s); }

        /// <summary>Tests: the part (0..1) of a screen of this shape (width by height) that a notch and a home bar leave free. Null asks the device.</summary>
        public static Func<float, Rect> DebugSafeArea;

        public void UpdateSafeArea(bool force = false)
        {
            var sa = UnityEngine.Screen.safeArea;
            var scr = new Vector2(UnityEngine.Screen.width, UnityEngine.Screen.height);
            if (DebugSafeArea != null)
            {
                var all = ((RectTransform)canvasGo.transform).rect; // a test draws into a texture of its own shape
                var free = DebugSafeArea(all.height > 1 ? all.width / all.height : 1);
                sa = new Rect(Vector2.Scale(free.position, scr), Vector2.Scale(free.size, scr));
            }
            if (!force && sa == lastSafe && scr == lastScreen) return;
            lastSafe = sa; lastScreen = scr;
            if (scr.x < 1 || scr.y < 1) return;
            safe.anchorMin = new Vector2(sa.xMin / scr.x, sa.yMin / scr.y);
            safe.anchorMax = new Vector2(sa.xMax / scr.x, sa.yMax / scr.y);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            promptKey = -1;
            FitBars();
        }

        /// <summary>What a notch takes from the sides of the screen, and the home bar from the bottom, in canvas units.</summary>
        float NotchWidth => Mathf.Max(safe.anchorMin.x, 1f - safe.anchorMax.x) * ((RectTransform)canvasGo.transform).rect.width;
        float HomeBar => safe.anchorMin.y * RefHeight;
        /// <summary>Where a line of text stands in the lower black bar, from the bottom of the free area: in its middle, or just above the home bar.</summary>
        float InLowerBar => HomeBar > 1f ? 48f - HomeBar : 37f;

        // ------------------------------------------------------------ pointers
        struct Pointer { public int id; public Vector2 pos; public bool began, ended, held; }
        readonly List<Pointer> pointers = new List<Pointer>(12);
        /// <summary>Tests: fingers on the glass (id, position in screen pixels, phase 0 down / 1 held / 2 lifted) instead of the device's.</summary>
        public List<(int id, Vector2 pos, int phase)> DebugFingers;

        void GatherPointers()
        {
            pointers.Clear();
            if (DebugFingers != null)
            {
                foreach (var f in DebugFingers) pointers.Add(new Pointer { id = f.id, pos = f.pos, began = f.phase == 0, ended = f.phase == 2, held = f.phase != 2 });
                return;
            }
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
            if (anyTouch && !ShowTouchControls) { ShowTouchControls = true; touchRoot.SetActive(TouchOn(screen)); }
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

        /// <summary>Build 007: a thumb that lands just beside a button, or in the gap between two, presses the closest one. Before, such a
        /// touch did nothing, which feels like a dropped punch.</summary>
        Btn NearButton(Vector2 screenPos)
        {
            if (SwipeScheme) return null; // there the space round the buttons is the gesture pad
            Btn best = null; float closest = 36f * CanvasScale; // about 3 mm on a phone: what a thumb misses by
            foreach (var b in fightButtons)
            {
                if (!b.round || !b.visible || b.pointer != int.MinValue || !b.rt.gameObject.activeInHierarchy) continue;
                b.rt.GetWorldCorners(nearCorners);
                Vector2 c = (nearCorners[0] + nearCorners[2]) * .5f;
                float gap = (screenPos - c).magnitude - (nearCorners[2].x - nearCorners[0].x) * .5f;
                if (gap < closest) { closest = gap; best = b; }
            }
            return best;
        }
        readonly Vector3[] nearCorners = new Vector3[4];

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
                        if (!used && TouchOn(screen))
                        {
                            if (InStickZone(p.pos)) { if (stickPointer == int.MinValue) { stickPointer = p.id; stickOrigin = p.pos; } }
                            else if (NearButton(p.pos) is Btn near) near.pointer = p.id;
                            else SwipeBegin(p);
                        }
                    }
                }
                foreach (var b in fightButtons)
                {
                    bool found = false;
                    foreach (var p in pointers) if (p.id == b.pointer && p.held) found = true;
                    if (!found) b.pointer = int.MinValue;
                    b.held = b.pointer != int.MinValue;
                    if (b.held && !b.wasHeld && b != bPause) Haptics.Play(HapticKind.Tick);
                    b.bg.color = b.held ? b.active : b.idle;
                    b.rt.localScale = Vector3.one * (b.held ? .9f : 1f);
                    if (b.ring != null) b.ring.color = b.held ? Color.white : b.ringColor;
                    if (b.glow != null) b.glow.color = b.held ? b.glowColor : Color.clear;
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
                var parentRt = touchRoot.transform as RectTransform;
                if (stickPointer != int.MinValue)
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, stickOrigin, null, out var local);
                    stickBase.anchoredPosition = local - new Vector2(LeftHanded ? parentRt.rect.xMax : parentRt.rect.xMin, parentRt.rect.yMin);
                }
                else stickBase.anchoredPosition = new Vector2(LeftHanded ? -150 : 150, 150);
                stickKnob.anchoredPosition = t.stick * 62f;

                t.block = bBlock.held; t.level = bLevel.held;
                LevelLatchAndStick(ref t); // Build 007: tap LEVEL to latch body shots; the stick fades when idle
                t.jab = bJab.Edge; t.cross = bCross.Edge; t.hook = bHook.Edge; t.uppercut = bUpper.Edge;
                t.jabHeld = bJab.held; t.crossHeld = bCross.held; t.hookHeld = bHook.held; t.uppercutHeld = bUpper.held;
                t.kick = bKick.Edge; t.lowKick = bLow.Edge; t.grapple = bGrab.Edge; t.slip = bSlip.Edge; t.pause = bPause.Edge;
                SlipFlick(ref t); // Build 007: a flick on SLIP steers the slip
                UpdateSwipe(ref t); // gestures add to the buttons (tap / swipe strikes, hold = block)
            }
            else if (screen == "layout") ProcessLayoutEditor();
            else
            {
                if (screen == "career") ListPointers(); // Build 007: a long list follows the thumb
                foreach (var p in pointers)
                {
                    if (p.began && !(listMoves && p.id == listPointer)) foreach (var b in menuButtons) if (Hit(b, p.pos)) { b.pointer = p.id; b.bg.color = b.active; }
                    if (p.ended)
                        foreach (var b in menuButtons)
                            if (b.pointer == p.id)
                            {
                                b.pointer = int.MinValue; b.bg.color = b.idle;
                                if (Hit(b, p.pos)) { Haptics.Play(HapticKind.Tick); b.click?.Invoke(); }
                            }
                }
                if (screen == "career") StagePointers(); // Build 007: turn the fighter on the create screen
                if (screen == "tale")
                {
                    foreach (var p in pointers) if (p.began && !Hit(skipBtn, p.pos)) t.tap = true;
                    t.skipAll = TakeSkip();
                }
                // Build 007: "TAP TO SKIP" over the replay did nothing on a phone: no one told the game about the tap
                if (screen == "replay") foreach (var p in pointers) if (p.began) t.tap = true;
            }
            Touch = t;
        }

        float CanvasScale => UnityEngine.Screen.height / RefHeight;

        bool InStickZone(Vector2 pos)
        {
            float x = pos.x / Mathf.Max(1f, UnityEngine.Screen.width);
            return (LeftHanded ? x > .58f : x < .42f) && pos.y < UnityEngine.Screen.height * .78f;
        }

        // ------------------------------------------------------------ fight hud
        public void SetContextLabels(FightSim sim)
        {
            var me = sim.f[0]; var g = sim.ground;
            bool clinch = me.mode == FighterMode.Clinch, ground = me.mode == FighterMode.Ground;
            bool dom = me.role == GrappleRole.Dominant, top = me.role == GrappleRole.Top;
            // Build 008: the KICK button is SUB wherever there is a hold to put on (it says which), and in a hold every button taps
            bool inHold = me.mode == FighterMode.Submission;
            var sub = inHold ? SubHold.None : sim.SubFor(me, LevelOn, true);
            // Build 010: the buttons say what they throw now: rushing in KICK is the flying knee and CROSS the superman punch, KICK meets a
            // shot (or the dip before it) with a knee, HOOK spins after a miss; in the clinch KICK with LEVEL is the knee to the head
            var op = sim.f[1];
            bool rushing = me.rush >= FightSim.RushMin && me.mode == FighterMode.Neutral && !LevelOn;
            bool shotComing = sim.Distance < 1.6f && (op.mode == FighterMode.Shoot && op.modeTime < .45f || op.mode == FighterMode.Neutral && op.crouch > .55f);
            bool spin = me.spinWindow > 0f && !LevelOn;
            // Build 012: on the back with the other one standing both kicks are the up-kick, GRAB and SLIP stand up; standing over him GRAB dives
            // in; from side control LOW KICK is the knee; walking up the fence the one on top can only drag him back down
            bool onBack = me.mode == FighterMode.OnBack, overBack = op.mode == FighterMode.OnBack && !onBack;
            var pos = g != null ? g.position : GroundPosition.Guard;
            bool wall = ground && pos == GroundPosition.WallWalk, side = ground && pos == GroundPosition.SideControl, half = ground && pos == GroundPosition.HalfGuard;
            bool dragNow = me.mode == FighterMode.GetUp && sim.CanDrag(me);
            bKick.label.text = onBack ? "UP\nKICK" : inHold ? (me.HoldAttacker ? "CRANK" : "FIGHT") : sub != SubHold.None ? FightSim.HoldButton(sub) : clinch ? (dom ? (LevelOn ? "HEAD\nKNEE" : "KNEE") : "—") : ground ? "—" : shotComing && !LevelOn || rushing ? "KNEE" : "KICK";
            var icon = inHold || sub != SubHold.None ? subIcon : kickIcon;
            if (bKick.icon != null && icon != null && bKick.icon.sprite != icon) bKick.icon.sprite = icon;
            bool pinnedCage = clinch && FightSim.Pinned(sim.clinch), shotIn = clinch && sim.clinch != null && sim.clinch.shotTime >= 0f; // Build 017
            bLow.label.text = onBack ? "UP\nKICK" : side && top ? "KNEE" : clinch && dom ? "THIGH\nKNEE" : clinch || ground ? "—" : LevelOn && FightSim.Knows(me, "calf_kick") ? "CALF\nKICK" : "LOW\nKICK"; // Build 016
            bool guardBottom = ground && !top && (g == null || g.position == GroundPosition.Guard || g.position == GroundPosition.HalfGuard);
            if (wall || onBack) top = guardBottom = false; // nobody strikes on the way up the fence or from the back with the feet up
            bool down = ground || onBack;
            bHook.label.text = clinch || top || guardBottom ? "ELBOW" : down ? "—" : spin ? "SPIN" : "HOOK";
            bUpper.label.text = clinch ? "UPPER" : top || guardBottom ? "ELBOW" : down ? "—" : "UPPER";
            bJab.label.text = down ? (top || guardBottom ? "PUNCH" : "—") : clinch ? "SHORT" : "JAB";
            bCross.label.text = down ? (top || guardBottom ? "PUNCH" : "—") : clinch ? "SHORT" : rushing ? "SUPER\nMAN" : "CROSS";
            bool mounted = ground && g != null && g.position == GroundPosition.Mount, back = ground && g != null && g.position == GroundPosition.Back;
            bool turned = mounted && top && g.turnAway >= 0f; // he turned away: the back is there
            bool topNow = me.role == GrappleRole.Top;
            bGrab.label.text = onBack ? "STAND\nUP" : dragNow ? "DRAG\nDOWN" : overBack ? "DIVE\nIN" : sim.config.standAndBang && !clinch && !ground ? "—" : clinch ? (dom ? (pinnedCage && LevelOn ? "DOUBLE\nLEG" : "TRIP") : "PUMMEL")
                : ground ? (wall ? (topNow ? (LevelOn && g != null && g.timer - g.posTime > FightSim.WallWalkSeconds * .4f ? "TAKE\nBACK" : "DRAG\nDOWN") : "—") : topNow ? (turned ? "TAKE\nBACK" : mounted || back ? "—" : "PASS") : mounted ? "ROLL" : back ? "TURN IN" : side ? "SHRIMP" : "SWEEP") : "GRAB";
            bSlip.label.text = onBack ? "STAND\nUP" : clinch ? (dom ? "LET GO" : "BREAK") : ground ? (wall ? "—" : topNow ? "STAND" : "ESCAPE") : FightSim.WallDistance(sim.f[0].pos) < FightSim.PivotFrom && sim.f[0].mode == FighterMode.Neutral ? "PIVOT" : "SLIP"; // Build 017: off the fence
            bBlock.label.text = shotIn && !dom ? "WHIZZER" : ground && !top ? "COVER" : "BLOCK";
        }

        // HUD strings are rebuilt only when what they show changes (per-frame string building made garbage and GC hitches on phones)
        readonly string[] styleText = new string[2];
        readonly StyleDef[] styleKey = new StyleDef[2];
        readonly Stance[] stanceKey = new Stance[2];
        int roundKey = -1, secsKey = -1, promptKey = -1;

        public void UpdateFight(FightSim sim, float dt, bool showTraining, string trainingText)
        {
            UpdateSwipeVisuals(dt);
            UpdateFightFeel(sim, dt);
            UpdateDangerEdge(dt); // Build 019
            UpdateCoachCard(dt); // Build 019: the corner coach
            for (int i = 0; i < 2; i++)
            {
                var s = sim.f[i];
                bool refit = nameT[i].text != s.def.name;
                var ps = Portrait(s.def);
                if (barPortrait[i].sprite != ps) { barPortrait[i].sprite = ps; barPortrait[i].enabled = ps != null; }
                if (styleKey[i] != s.style || stanceKey[i] != s.stance || styleText[i] == null)
                {
                    styleKey[i] = s.style; stanceKey[i] = s.stance;
                    styleText[i] = s.style.name.ToUpperInvariant() + " · " + (s.stance == Stance.Orthodox ? "ORTHODOX" : "SOUTHPAW");
                    styleT[i].text = styleText[i]; refit = true;
                }
                if (refit) FitName(nameT[i], s.def.name, 34, nameT[i].rectTransform.rect.width - styleT[i].preferredWidth - 14f); // the style stands on the same line
                float hp = Mathf.Clamp01(s.hp / 100f);
                // chip damage: the light trail holds for a moment, then drains (classic fighting-game read of a big shot)
                if (hp < lastHp[i] - .001f) ghostHold[i] = .45f;
                lastHp[i] = hp;
                ghostHold[i] -= dt;
                if (ghostHold[i] <= 0) ghost[i] = Mathf.MoveTowards(ghost[i], hp, dt * (ghost[i] > hp ? .35f : 5f));
                if (ghost[i] < hp) ghost[i] = hp;
                SetFill(hpFill[i], hp, HpW); SetFill(hpGhost[i], Mathf.Max(hp, ghost[i]), HpW);
                var hpImg = hpFill[i].GetComponent<Image>();
                hpImg.color = hp < .25f ? Color.Lerp(hpBase[i], Color.white, .35f + .35f * Mathf.Sin(Time.unscaledTime * 9f)) : hpBase[i];
                stFill[i].sizeDelta = new Vector2(StW * Mathf.Clamp01(s.stamina / 100f), 10);
                legFill[i].sizeDelta = new Vector2(LegW * Mathf.Clamp01(s.legDamage / 100f), 10);
                string status = "";
                if (s.stamina < 15) status = "GASSED";
                else if (s.legDamage > 55) status = "LEG COMPROMISED";
                else if (s.daze > 60) status = "HURT";
                else if (s.mode == FighterMode.Clinch) status = s.role == GrappleRole.Dominant ? (FightSim.Pinned(sim.clinch) ? "PINNED HIM · " : "CLINCH · ") + FightSim.TieName(sim.clinch)
                                                                                         : FightSim.Pinned(sim.clinch) ? "ON THE FENCE" : "IN THE CLINCH"; // Build 017
                else if (s.mode == FighterMode.Neutral && FightSim.WallDistance(s.pos) < .55f) status = "BACKED UP · SLIP TO PIVOT OUT"; // Build 017: the fence is behind him
                // Build 008: from the back it said TOP · GUARD and ON BACK of a man on his hands and knees with the other on his back
                // Build 012: half guard, side control and the wall-walk by name (FightSim.PositionName)
                else if (s.role == GrappleRole.Top) status = sim.ground == null ? "TOP · GUARD" : FightSim.PositionName(sim.ground.position, true);
                else if (s.role == GrappleRole.Bottom) status = sim.ground == null ? "ON BACK" : FightSim.PositionName(sim.ground.position, false);
                else if (s.mode == FighterMode.OnBack) status = "ON BACK · FEET UP";
                statusT[i].text = status;
            }
            int rk = sim.config.training ? 0 : sim.round * 100 + sim.config.rounds;
            if (rk != roundKey) { roundKey = rk; roundT.text = sim.config.training ? "TRAINING" : "ROUND " + sim.round + " / " + sim.config.rounds; }
            int secs = Mathf.CeilToInt(sim.clock);
            if (secs != secsKey) { secsKey = secs; clockT.text = (secs / 60) + ":" + (secs % 60).ToString("00"); }
            calloutAge += dt;
            FitBars();
            float pop = calloutAge < .12f ? Mathf.Lerp(1.45f, 1f, calloutAge / .12f) : 1f;
            calloutRt.localScale = Vector3.one * pop;
            var cc = calloutT.color; cc.a = Mathf.Clamp01(1.6f - calloutAge * 1.1f); calloutT.color = cc;
            float bw = string.IsNullOrEmpty(calloutT.text) ? 0 : Mathf.Min(bandBanner, calloutT.preferredWidth + 90f); // narrower beside the grip panel
            calloutBack.rectTransform.sizeDelta = new Vector2(bw * Mathf.Clamp01(calloutAge / .1f), CalloutH);
            calloutBack.rectTransform.localScale = Vector3.one * pop;
            var cbc = calloutBack.color; cbc.a = .72f * cc.a; calloutBack.color = cbc;
            UpdateBroadcast(sim, dt);
            // the announcer's line sits in the same place: it waits until the callout is gone (but not for ever: then it is old news)
            bool busy = calloutT.color.a > .01f && !string.IsNullOrEmpty(calloutT.text);
            if (busy && announceAge < .6f && announceWait < 2.5f) { announceWait += dt; announceAge = 0; } else announceAge += dt;
            var ac = announceT.color; ac.a = busy ? 0 : Mathf.Clamp01(announceAge / .25f) * Mathf.Clamp01(3.2f - announceAge); announceT.color = ac;
            // not in a hold: the grip battle is what counts then, and on a tablet its callouts stand there
            bool trainingPanel = showTraining && !string.IsNullOrEmpty(trainingText) && sim.hold == null;
            trainingT.gameObject.SetActive(trainingPanel); trainingBack.gameObject.SetActive(trainingPanel);
            // the training text stands where your hit counter goes: the counter moves beside it, or stays away where a tablet has no room for that
            comboT[0].rectTransform.anchoredPosition = new Vector2(showTraining ? 372 : 24, -150);
            comboT[0].enabled = !showTraining || safe.rect.width > 1250f;
            if (trainingPanel)
            {
                float top = string.IsNullOrEmpty(statusT[0].text) ? -122f : -146f; // under "TOP · GUARD"
                if (trainingT.text != trainingText)
                {
                    trainingT.text = trainingText;
                    trainingBack.rectTransform.sizeDelta = new Vector2(Mathf.Min(320f, trainingT.preferredWidth) + 26f, trainingT.preferredHeight + 18f);
                }
                trainingBack.rectTransform.anchoredPosition = new Vector2(18f, top);
                trainingT.rectTransform.anchoredPosition = new Vector2(30f + 160f, top - 8f - 150f);
            }
            SetContextLabels(sim);
            UpdateHold(sim, dt);
            UpdateMap(sim, dt); // Build 018
            ClearOfHold();
            var me = sim.f[0];
            int opState = sim.f[1].mode == FighterMode.Shoot ? 1 : sim.f[1].mode == FighterMode.Knockdown && sim.phase == FightPhase.Fighting ? 2
                        : sim.f[1].mode == FighterMode.OnBack ? 3 : 0; // Build 012: he is on his back (the line says DIVE IN until he is up)
            int pk = (int)me.mode * 1000 + (int)me.role * 100 + (int)Device * 10 + opState + (sim.ground != null ? 10000 * (1 + (int)sim.ground.position) : 0)
                     + (sim.SubFor(me, false, true) == SubHold.Guillotine && sim.ground == null && sim.clinch == null ? 100000 : 0) + (me.HoldAttacker ? 200000 : 0)
                     + (sim.ground != null && sim.ground.turnAway >= 0f ? 400000 : 0)
                     + (sim.phase != FightPhase.Fighting || sim.hold != null && sim.hold.tapAt >= 0f ? 800000 : 0)
                     + (SubHint(sim) ? 1600000 : 0) + (me.mode == FighterMode.GetUp && sim.CanDrag(me) ? 3200000 : 0) + (int)sim.Cue(LevelOn) * 10000000
                     + (sim.school != null ? 300000000 + sim.school.at * 1000 + sim.school.count * 100 + (sim.ground != null && sim.ground.turnAway >= 0f ? 50 : 0) + (sim.hold != null ? 1 + (int)sim.hold.gauge[0].style * 2 : 0) : 0);
            if (pk == promptKey) return;
            promptKey = pk;
            string prompt = HelpFor(sim);
            promptT.text = prompt;
            promptBack.gameObject.SetActive(prompt.Length > 0);
            if (prompt.Length == 0) return;
            // Build 009: as large as there is room for between the stick and the buttons (it was 1.3 mm high on the owner's phone); the lines for a keyboard are long
            bool classLine = sim.lesson != null && !sim.lesson.Done;
            for (int size = (Device != PromptDevice.Touch ? 21 : classLine ? 31 : 27) + (Comfort.LargeText ? 6 : 0); ; size -= 2) // Build 019: TEXT: LARGE
            {
                promptT.fontSize = size;
                promptBack.rectTransform.sizeDelta = new Vector2(Mathf.Min(1040f, promptT.preferredWidth + size * 2.1f), Mathf.Round(size * 1.8f));
                if (PlaceHelpLine() || size <= (Comfort.LargeText ? 25 : 21)) break;
            }
        }

        /// <summary>The line at the bottom of the picture: where the fight is and what to do there. The touch buttons change their names on the mat and in the
        /// clinch (PUNCH, ELBOW, PASS, COVER), so there it only adds what they can't say. Keyboards and gamepads get the names of their keys.</summary>
        string HelpFor(FightSim sim)
        {
            if (watching) return "";
            var me = sim.f[0];
            if (sim.lesson != null && !sim.lesson.Done && me.mode != FighterMode.Submission) return CueLine(sim, sim.Cue(LevelOn)); // Build 009: the submission class
            if (sim.school != null && sim.lesson == null && me.mode != FighterMode.Submission) { string l = SchoolLine(sim); if (l.Length > 0) return l; } // Build 018
            bool mount = sim.ground != null && sim.ground.position == GroundPosition.Mount, top = me.role == GrappleRole.Top, control = me.role == GrappleRole.Dominant;
            bool shot = sim.f[1].mode == FighterMode.Shoot, down = sim.f[1].mode == FighterMode.Knockdown && sim.phase == FightPhase.Fighting && !sim.config.standAndBang;
            // Build 008: holds
            bool back = sim.ground != null && sim.ground.position == GroundPosition.Back, turned = sim.ground != null && sim.ground.turnAway >= 0f;
            bool neck = sim.ground == null && sim.clinch == null && sim.SubFor(me, false, true) == SubHold.Guillotine;
            // Build 012: half guard, side control, up the fence, on the back with the feet up and standing over him
            var gp = sim.ground != null ? sim.ground.position : GroundPosition.Guard;
            bool half = sim.ground != null && gp == GroundPosition.HalfGuard, sideC = sim.ground != null && gp == GroundPosition.SideControl;
            bool wall = sim.ground != null && gp == GroundPosition.WallWalk, onBack = me.mode == FighterMode.OnBack, overBack = sim.f[1].mode == FighterMode.OnBack && !onBack;
            bool dragNow = me.mode == FighterMode.GetUp && sim.CanDrag(me);
            if (me.mode == FighterMode.Submission)
                // Build 008: after the tap and once the fight is over there is nothing more to do (the line stood under the result)
                return sim.phase != FightPhase.Fighting || sim.hold == null || sim.hold.tapAt >= 0f ? "" : GripLine(sim.hold.gauge[0].style, me.HoldAttacker);
            if (Device == PromptDevice.Touch)
            {
                // Build 009: the way to a submission step by step (the trip or the pass, then the hold): the owner could not find them
                if (neck) return "HIS NECK IS THERE — TAP GUILLOTINE!";
                if (me.mode == FighterMode.Ground && top && turned) return "HE TURNED AWAY — TAP TAKE BACK, THEN CHOKE!";
                if (me.mode == FighterMode.Ground && top && back) return "BACK — TAP CHOKE TO SUBMIT HIM, OR PUNCH";
                if (me.mode == FighterMode.Ground && back) return "BACK TAKEN — " + (SwipeScheme ? "HOLD THE PAD TO COVER" : "HOLD COVER") + ", TAP ESCAPE OR TURN IN";
                if (onBack) return "ON YOUR BACK — TAP UP KICK, OR STAND UP"; // Build 012
                if (overBack) return "HE IS ON HIS BACK — TAP DIVE IN, OR KEEP AWAY";
                if (dragNow) return "HE IS GETTING UP — TAP DRAG DOWN!";
                if (me.mode == FighterMode.Ground && wall) return top ? "AT THE FENCE — TAP DRAG DOWN BEFORE HE IS UP" : "UP THE FENCE — HE CAN STILL DRAG YOU DOWN";
                if (me.mode == FighterMode.Ground && top && sideC) return SwipeScheme ? "SIDE CONTROL — TAP AMERICANA OR PASS · PAD PUNCHES" : "SIDE CONTROL — TAP AMERICANA, OR PASS TO MOUNT";
                if (me.mode == FighterMode.Ground && top && half) return SwipeScheme ? "HALF GUARD — TAP ARM TRIANGLE OR PASS · PAD PUNCHES" : "HALF GUARD — TAP ARM TRIANGLE, OR PASS TO SIDE CONTROL";
                if (me.mode == FighterMode.Ground && sideC) return "UNDER SIDE CONTROL — TAP SHRIMP OR ESCAPE";
                if (me.mode == FighterMode.Ground && half) return "HALF GUARD — TAP KIMURA, SWEEP, OR ESCAPE TO GUARD";
                if (me.mode == FighterMode.Clinch && sim.clinch != null && sim.clinch.shotTime >= 0f && !control) return "DOUBLE LEG! — TAP WHIZZER NOW";
                if (me.mode == FighterMode.Clinch && FightSim.Pinned(sim.clinch))
                    return control ? "PINNED ON THE FENCE — KNEES, PUSH IN TO LEAN ON HIM, LEVEL + TRIP FOR THE DOUBLE LEG"
                                   : "BACK ON THE FENCE — BREAK WITH THE STICK SIDEWAYS TO CIRCLE OUT, OR PUMMEL";
                if (me.mode == FighterMode.Clinch)
                    return control ? "CLINCH CONTROL — KNEE, ELBOW, OR TRIP HIM TO THE MAT"
                         : sim.SubFor(me, false, true) == SubHold.Guillotine ? "CONTROLLED — TAP GUILLOTINE, BREAK OR PUMMEL" : "CONTROLLED — TAP BREAK OR PUMMEL";
                if (me.mode == FighterMode.Ground && top)
                    return mount ? (SwipeScheme ? "MOUNT — TAP ARMBAR TO SUBMIT HIM, OR THE PAD TO PUNCH" : "MOUNT — TAP ARMBAR TO SUBMIT HIM, OR PUNCH")
                                 : (SwipeScheme ? "TOP — TAP PASS TO MOUNT HIM, THEN ARMBAR · PAD PUNCHES" : "TOP — TAP PASS TO MOUNT HIM, THEN ARMBAR");
                if (me.mode == FighterMode.Ground)
                    return mount ? "MOUNTED — " + (SwipeScheme ? "HOLD THE PAD TO COVER" : "HOLD COVER") + ", TAP ESCAPE OR ROLL"
                                 : "GUARD — TAP TRIANGLE TO SUBMIT HIM, OR " + (SwipeScheme ? "HOLD THE PAD TO COVER" : "HOLD COVER");
                return shot ? "TAKEDOWN! — TAP GRAB TO SPRAWL" : down ? "HE'S DOWN! — TAP A PUNCH OR GRAB TO FINISH HIM"
                     : SubHint(sim) ? "TAP GRAB TO TAKE HIM DOWN — SUBMISSIONS START ON THE MAT" : "";
            }
            if (neck) return $"HIS NECK IS THERE — GUILLOTINE [{Key("kick")}]!";
            if (me.mode == FighterMode.Clinch && sim.clinch != null && sim.clinch.shotTime >= 0f && !control) return $"DOUBLE LEG! — WHIZZER [{Key("block")}] NOW";
            if (me.mode == FighterMode.Clinch && FightSim.Pinned(sim.clinch))
                return control ? $"PINNED — KNEE [{Key("kick")}] · THIGH [{Key("low")}] · LEAN (PUSH IN) · DOUBLE LEG [{Key("level")}]+[{Key("grab")}]"
                               : $"ON THE FENCE — CIRCLE OUT: BREAK [{Key("slip")}] + SIDEWAYS · PUMMEL [{Key("grab")}]";
            if (me.mode == FighterMode.Clinch)
                return control ? $"CLINCH CONTROL — KNEE [{Key("kick")}] · ELBOW [{Key("hook")}] · SHORT [{Key("punches")}] · TRIP [{Key("grab")}] · LET GO [{Key("slip")}]"
                               : $"CONTROLLED — BREAK [{Key("slip")}] · PUMMEL [{Key("grab")}] · SHORT [{Key("punches")}] · GUILLOTINE [{Key("kick")}]";
            if (me.mode == FighterMode.Ground && top && turned) return $"HE TURNED AWAY — TAKE THE BACK [{Key("grab")}]!";
            if (me.mode == FighterMode.Ground && top && back) return $"BACK — PUNCH [{Key("punches")}] · CHOKE [{Key("kick")}] · STAND UP [{Key("slip")}]";
            if (me.mode == FighterMode.Ground && back) return $"BACK TAKEN — COVER [{Key("block")}] · ESCAPE [{Key("slip")}] · TURN IN [{Key("grab")}]";
            if (onBack) return $"ON YOUR BACK — UP-KICK [{Key("kick")}] · STAND UP [{Key("slip")}]"; // Build 012
            if (overBack) return $"HE IS ON HIS BACK — DIVE IN [{Key("grab")}] OR KEEP AWAY";
            if (dragNow) return $"HE IS GETTING UP — DRAG HIM DOWN [{Key("grab")}]!";
            if (me.mode == FighterMode.Ground && wall) return top ? $"AT THE FENCE — DRAG HIM DOWN [{Key("grab")}]" : "UP THE FENCE — HE CAN STILL DRAG YOU DOWN";
            if (me.mode == FighterMode.Ground && top && sideC)
                return $"SIDE CONTROL — PUNCH [{Key("punches")}] · KNEE [{Key("low")}] · AMERICANA [{Key("kick")}] · ARM-TRIANGLE [{Key("level")}+{Key("kick")}] · PASS [{Key("grab")}]";
            if (me.mode == FighterMode.Ground && top && half)
                return $"HALF GUARD — PUNCH [{Key("punches")}] · ARM-TRIANGLE [{Key("kick")}] · PASS [{Key("grab")}] · STAND [{Key("slip")}]";
            if (me.mode == FighterMode.Ground && sideC) return $"UNDER SIDE CONTROL — COVER [{Key("block")}] · ESCAPE [{Key("slip")}] · SHRIMP [{Key("grab")}]";
            if (me.mode == FighterMode.Ground && half) return $"HALF GUARD — COVER [{Key("block")}] · ESCAPE [{Key("slip")}] · SWEEP [{Key("grab")}] · KIMURA [{Key("kick")}]";
            if (me.mode == FighterMode.Ground && top)
                return mount ? $"MOUNT — PUNCH [{Key("punches")}] · BODY [{Key("level")}+{Key("punches")}] · ELBOW [{Key("elbows")}] · ARMBAR [{Key("kick")}]"
                             : $"TOP — PUNCH [{Key("punches")}] · BODY [{Key("level")}+{Key("punches")}] · ELBOW [{Key("elbows")}] · PASS [{Key("grab")}] · STAND [{Key("slip")}]";
            if (me.mode == FighterMode.Ground)
                return mount ? $"MOUNTED — HOLD [{Key("block")}] TO COVER · TAP [{Key("slip")}] TO BRIDGE · ROLL [{Key("grab")}]"
                             : $"GUARD — COVER [{Key("block")}] · ESCAPE [{Key("slip")}] · SWEEP [{Key("grab")}] · TRIANGLE [{Key("kick")}] · KIMURA [{Key("level")}+{Key("kick")}]";
            return shot ? $"TAKEDOWN! — SPRAWL [{Key("grab")}] or LOW GUARD [{Key("level")}+{Key("block")}]" : down ? $"HE'S DOWN! — FINISH HIM: PUNCH [{Key("punches")}] OR GRAB [{Key("grab")}]"
                 : SubHint(sim) ? $"TAKE HIM DOWN [{Key("grab")}] — SUBMISSIONS START ON THE MAT" : "";
        }

        /// <summary>The help line sits in the middle, or as far beside it as the touch buttons and pads need, wherever the player has put them. False: there is no room for it.</summary>
        bool PlaceHelpLine()
        {
            const float gap = 10f;
            float tall = promptBack.rectTransform.sizeDelta.y, middle = 11f + tall * .5f, above = 11f + tall + gap;
            float w = safe.rect.width, half = promptBack.rectTransform.sizeDelta.x * .5f, lo = 8f, hi = w - 8f;
            void KeepClear(RectTransform rt, bool round)
            {
                if (rt == null || !rt.gameObject.activeSelf) return;
                float x = (rt.anchorMin.x > .5f ? w : 0) + rt.anchoredPosition.x, y = rt.anchoredPosition.y, r = rt.sizeDelta.x * .5f;
                float up = Mathf.Max(0, y - above); // how far its middle is above the line
                if (up >= rt.sizeDelta.y * .5f) return;
                if (round) r = Mathf.Sqrt(r * r - up * up); // a circle is only this wide down there
                if (x > w * .5f) hi = Mathf.Min(hi, x - r - gap); else lo = Mathf.Max(lo, x + r + gap);
            }
            if (ShowTouchControls)
            {
                foreach (var b in touchBtns) KeepClear(b.rt, true);
                KeepClear(wheelPad, true); KeepClear(swipePad, false);
            }
            float at = hi - lo < 2f * half ? (lo + hi) * .5f : Mathf.Clamp(w * .5f, lo + half, hi - half);
            promptBack.rectTransform.anchoredPosition = promptT.rectTransform.anchoredPosition = new Vector2(at - w * .5f, middle);
            return hi - lo >= 2f * half;
        }

        static void SetFill(RectTransform rt, float v, float width) { rt.sizeDelta = new Vector2(width * Mathf.Clamp01(v), rt.sizeDelta.y); }

        /// <summary>Where a callout stands: between the clock and the fighters' heads; "KNOCKOUT!" under the upper black bar, clear of the winner's head; and "END OF
        /// ROUND 1" at the bottom, where the touch buttons have just gone (at the top it covered the sign of the card girl).</summary>
        void HomeCallout()
        {
            if (screen == "finish") PlaceCallout(1, -116f);
            else if (resting) PlaceCallout(0, 92f);
            else PlaceCallout(1, CalloutY);
        }

        void PlaceCallout(float anchor, float y)
        {
            UnclearOfHold();
            if (calloutRt != null) Place(calloutRt, new Vector2(.5f, anchor), new Vector2(0, y), calloutRt.sizeDelta);
            if (calloutBack != null) Place(calloutBack.rectTransform, new Vector2(.5f, anchor), new Vector2(0, y), calloutBack.rectTransform.sizeDelta);
        }

        public void Callout(string text, Color color)
        {
            if (screen == "finish") { PlaceCallout(0, InLowerBar); announceT.text = ""; } // "AND NEW... CHAMPION!" comes with the winner's gloves in the air: it takes the announcer's place in the lower black bar
            calloutT.text = text; calloutT.color = color; calloutAge = 0;
        }

        public void Announce(string text) { announceT.text = text; announceAge = announceWait = 0; }
        /// <summary>The announcer's line fades now instead of standing for its three seconds.</summary>
        public void EndAnnounce() { announceAge = Mathf.Max(announceAge, 2.6f); }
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

        public void SetResults(string title, string detail, string cards, string stats)
        {
            resultTitle.text = title; resultDetail.text = detail; resultCards.text = cards; resultStats.text = stats;
        }

        public void SetBreak(string title, string body) { breakTitle.text = title; breakBody.text = body; }

        public void Dispose()
        {
            if (canvasGo != null) OctagonUtil.Kill(canvasGo);
            foreach (var m in madePortraits) if (m != null) { OctagonUtil.Kill(m.texture); OctagonUtil.Kill(m); }
            madePortraits.Clear();
            if (circle != null) { OctagonUtil.Kill(circle.texture); OctagonUtil.Kill(circle); }
            if (rounded != null) { OctagonUtil.Kill(rounded.texture); OctagonUtil.Kill(rounded); }
            DisposeBroadcast();
        }
    }
}
