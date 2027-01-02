using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>
    /// Front end: title, main menu (over the live 3D arena), fighter select with the Babylon roster portraits and stats, and the
    /// VS card. All art is the owner's (Babylon build www/img, Motor City MMA logos); fonts are Anton and Barlow Condensed.
    /// </summary>
    public sealed partial class OctagonHud
    {
        GameObject titleRoot, mainRoot, selectRoot, vsRoot, bgTitle, bgSelect, bgShade;
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        float feTime, vsTime;

        // title
        Text tapT;
        RectTransform titleBadge, titleBgRt;

        // main
        public const int MainItemCount = 8; // Build 016: CHALLENGES and FIRST NIGHT
        readonly Btn[] mainItems = new Btn[MainItemCount];
        /// <summary>Main menu action ids in display order (keyboard / gamepad focus index → action).</summary>
        public static readonly string[] MainIds = { "career", "fightnight", "titlefight", "chase", "firstnight", "training", "watch", "settings" };
        static readonly string[] MainLabels = { "CAREER", "FIGHT NIGHT", "TITLE FIGHT", "CHALLENGES", "FIRST NIGHT", "TRAINING CAMP", "WATCH CPU vs CPU", "SETTINGS" };
        static readonly int FirstNightItem = System.Array.IndexOf(MainIds, "firstnight");
        static readonly string[] MainHints =
        {
            "Create a fighter · Fight House · rankings · become a superstar",
            "Quick fight · pick any two fighters · 3 rounds",
            "Five rounds for the belt",
            "Today's challenge, the eight-man Grand Prix and your trophy case",
            "New here? The coach walks you through every move, then one real round",
            "A submission class, sparring, defence drill, pads",
            "Two CPUs fight while you watch",
            "Difficulty, rounds, controls, haptics · volumes, screen shake, text size"
        };
        Text mainHint, featRed, featBlue, featInfo, buildLabel;
        Image featA, featB;
        GameObject settingsPanel;
        Btn sDiff, sRounds, sQuality, sSound, sBlood, sControls, sLayout, sHaptics, sFps, sRules, sSubs;
        Btn[] settingsRows, comfortRows;
        Btn sMore;
        int settingsFocus = -1;
        /// <summary>Settings rows in navigation order (keyboard / gamepad focus index → action id).</summary>
        public static readonly string[] SettingsIds = { "difficulty", "rounds", "quality", "mute", "blood", "controls", "layout", "haptics", "fps", "rules", "substyle", "settings-more" }; // Build 018: the grip battle; Build 019: the second page
        /// <summary>Build 019: the second page, SOUND &amp; COMFORT.</summary>
        public static readonly string[] ComfortIds = { "vol-music", "vol-hits", "vol-crowd", "vol-voice", "shake", "flashes", "textsize", "tips", "camera", "settings-more" };
        /// <summary>Build 019: 0 = the game settings, 1 = SOUND &amp; COMFORT.</summary>
        public int SettingsPage { get; set; }
        public string[] CurrentSettingsIds => SettingsPage == 0 ? SettingsIds : ComfortIds;

        // select
        readonly List<Btn> tiles = new List<Btn>();
        readonly List<Image> tileFrames = new List<Image>(), tilePics = new List<Image>();
        readonly List<Text> tileTags = new List<Text>();
        readonly List<int> tilePlaces = new List<int>();
        Btn newTile, moreTile; // Build 009: the empty place for a fighter of your own, and the one that turns the page
        int selPage, selPages = 1, selFocus = -1;
        readonly Image[] bigPortrait = new Image[2];
        readonly Text[] selName = new Text[2], selNick = new Text[2], selInfo = new Text[2], selStyle = new Text[2], selSideT = new Text[2];
        readonly RectTransform[,] statFill = new RectTransform[2, 4];
        readonly Image[] sidePlate = new Image[2];
        Text selTitle, selMode;
        Btn sideBtn, roundsBtn, cpuBtn, startBtn, backBtn, randomBtn;

        // vs
        RectTransform vsLeft, vsRight, vsMid, feat;
        readonly Image[] vsPort = new Image[2];
        readonly Text[] vsName = new Text[2], vsInfo = new Text[2];
        Text vsEvent, vsHeadline, vsWord;

        static readonly Color Red = new Color(.84f, .11f, .16f), Blue = new Color(.12f, .45f, .92f), Gold = new Color(1f, .78f, .25f);

        Sprite Spr(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (sprites.TryGetValue(path, out var s)) return s;
            int own = path.IndexOf("/" + CareerLegends.Prefix, System.StringComparison.Ordinal);
            if (own > 0) // Build 009: the fighter of a finished career: their own pictures, beside the save
            {
                SetPicture(path, CareerLegends.Picture(path.Substring(own + 1), path.StartsWith("Poses/")));
                if (sprites.TryGetValue(path, out s)) return s;
            }
            else s = Resources.Load<Sprite>("Octagon/UI/" + path);
            sprites[path] = s;
            return s;
        }

        public Sprite Portrait(FighterDef f) => Spr("Portraits/" + (string.IsNullOrEmpty(f.portrait) ? f.model : f.portrait));

        // Pictures ahead of time. The first look at one used to stop the game while it was read, a third of a second each from a hard drive: under LOOK, on the tale of
        // the tape, and in the middle of the first round break.
        readonly Queue<(string path, System.Type type)> toRead = new Queue<(string, System.Type)>();
        readonly List<Object> held = new List<Object>(); // what has been read stays, so that Resources.Load finds it
        ResourceRequest reading;

        /// <summary>The pictures of these fighters and the cards for the rounds will be needed: <see cref="ReadAhead"/> gets them while the game goes on.</summary>
        public void WillNeed(IEnumerable<FighterDef> fighters)
        {
            var seen = new HashSet<string>();
            void Add(string path, System.Type type) { if (seen.Add(path)) toRead.Enqueue((path, type)); }
            foreach (var f in fighters)
            {
                string key = string.IsNullOrEmpty(f.portrait) ? f.model : f.portrait;
                if (!string.IsNullOrEmpty(key) && !key.StartsWith(CareerLegends.Prefix)) { Add("Portraits/" + key, typeof(Sprite)); Add("Poses/" + key, typeof(Sprite)); }
            }
            for (int round = 2; round <= 5; round++) Add("Cards/card_" + round, typeof(Texture2D));
        }

        /// <summary>Every frame: one picture after another, read beside the game.</summary>
        /// <param name="now">Tests: all of them at once.</param>
        public void ReadAhead(bool now = false)
        {
            do
            {
                if (reading != null)
                {
                    if (!now && !reading.isDone) return;
                    if (reading.asset != null) held.Add(reading.asset);
                    reading = null;
                }
                if (toRead.Count == 0) return;
                var (path, type) = toRead.Dequeue();
                if (now) { var o = Resources.Load("Octagon/UI/" + path, type); if (o != null) held.Add(o); }
                else reading = Resources.LoadAsync("Octagon/UI/" + path, type);
            }
            while (now);
        }

        /// <summary>Tests: has this picture been read ahead?</summary>
        public bool DebugHeld(Object picture) => picture != null && held.Contains(picture);

        Image Picture(Transform parent, string name, Sprite s, Vector2 anchor, Vector2 pos, Vector2 size, bool keepAspect = true)
        {
            var img = Img(parent, name, Color.white, null);
            img.sprite = s; img.preserveAspect = keepAspect;
            img.enabled = s != null;
            Place(img.rectTransform, anchor, pos, size);
            return img;
        }

        /// <summary>Full-screen art that covers any aspect ratio (crops instead of letterboxing).</summary>
        GameObject Cover(RectTransform canvasRt, string name, Sprite s, float shade)
        {
            var holder = R(canvasRt, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            holder.SetAsFirstSibling();
            var img = Img(holder, "Art", s != null ? Color.white : new Color(.02f, .03f, .06f), null);
            img.sprite = s;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
            rt.sizeDelta = new Vector2(1600, 900);
            var fit = img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = s != null ? s.rect.width / s.rect.height : 16f / 9f;
            if (shade > 0) { var sh = Img(holder, "Shade", new Color(0, 0, 0, shade), null); Stretch(sh.rectTransform, 0, 0, 0, 0); }
            return holder.gameObject;
        }

        Text Big(Transform parent, string s, int size, TextAnchor a, Color c)
        {
            var t = Label(parent, s, size, a, c, FontStyle.Normal);
            t.font = display;
            var o = t.GetComponent<Outline>(); o.effectDistance = new Vector2(2.5f, -2.5f); o.effectColor = new Color(0, 0, 0, .85f);
            return t;
        }

        Btn MenuButton(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, string action)
        {
            var b = MakeButton(parent, text, anchor, pos, size, false, false, fontSize, menuButtons);
            b.label.font = display;
            b.click = () => OnAction?.Invoke(action);
            return b;
        }

        void BuildFrontEnd(RectTransform canvasRt)
        {
            bgShade = Cover(canvasRt, "Background shade (menus over 3D)", null, 0);
            bgShade.GetComponentInChildren<Image>().color = new Color(.0f, .0f, .02f, .0f);
            bgSelect = Cover(canvasRt, "Background: select", Spr("select_bg"), .35f);
            bgTitle = Cover(canvasRt, "Background: title", Spr("title_bg"), .05f);
            titleBgRt = bgTitle.transform.GetChild(0) as RectTransform;

            titleRoot = R(safe, "Title", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            mainRoot = R(safe, "Main menu", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            selectRoot = R(safe, "Fighter select", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            vsRoot = R(safe, "Versus", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;

            // ---------------------------------------------------------------- title
            var vign = Img(titleRoot.transform, "Lower shade", new Color(0, 0, 0, .55f), null);
            Place(vign.rectTransform, new Vector2(.5f, 0), new Vector2(0, 150), new Vector2(4000, 300));
            titleBadge = Picture(titleRoot.transform, "Motor City MMA badge", Spr("badge"), new Vector2(.5f, .5f), new Vector2(0, 150), new Vector2(300, 300)).rectTransform;
            var tt = Big(titleRoot.transform, "OCTAGON CLASH", 120, TextAnchor.MiddleCenter, Color.white);
            Place(tt.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -70), new Vector2(1400, 150));
            var ts = Label(titleRoot.transform, "MOTOR CITY MMA  ·  McMORRAN ARENA  ·  PORT HURON, MI", 26, TextAnchor.MiddleCenter, new Color(1f, .32f, .3f), FontStyle.Bold);
            Place(ts.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -150), new Vector2(1400, 40));
            tapT = Big(titleRoot.transform, "TAP TO START", 36, TextAnchor.MiddleCenter, Color.white);
            Place(tapT.rectTransform, new Vector2(.5f, 0), new Vector2(0, 86), new Vector2(800, 60));
            var tb = Label(titleRoot.transform, "BUILD " + OctagonFightDirector.BuildNumber + " · NATIVE UNITY", 14, TextAnchor.LowerRight, new Color(1, 1, 1, .5f), FontStyle.Normal);
            Place(tb.rectTransform, new Vector2(1, 0), new Vector2(-150, 20), new Vector2(280, 24));
            var any = MakeButton(titleRoot.transform, "", new Vector2(.5f, .5f), Vector2.zero, new Vector2(5000, 5000), false, false, 10, menuButtons);
            any.idle = any.active = new Color(0, 0, 0, 0); any.bg.color = any.idle;
            any.rt.SetAsFirstSibling();
            any.click = () => OnAction?.Invoke("title-start");

            // ---------------------------------------------------------------- main menu (live arena behind)
            var left = Anchored(mainRoot.transform, "Menu column", new Vector2(0, .5f), new Vector2(250, 0), new Vector2(460, 2000));
            var lp = Img(left, "Glass", new Color(.01f, .015f, .03f, .78f), null); Stretch(lp.rectTransform, -400, 0, 0, 0); // to the edge of the screen, behind a notch too
            var edge = Img(left, "Edge", Red, null); edge.rectTransform.anchorMin = new Vector2(1, 0); edge.rectTransform.anchorMax = new Vector2(1, 1);
            edge.rectTransform.offsetMin = new Vector2(-4, 0); edge.rectTransform.offsetMax = Vector2.zero;
            Picture(mainRoot.transform, "Badge", Spr("badge"), new Vector2(0, 1), new Vector2(250, -96), new Vector2(150, 150));
            var mt = Big(mainRoot.transform, "OCTAGON CLASH", 56, TextAnchor.MiddleCenter, Color.white);
            Place(mt.rectTransform, new Vector2(0, 1), new Vector2(250, -206), new Vector2(440, 70));
            var ms = Label(mainRoot.transform, "MOTOR CITY MMA · FIGHT NIGHT", 20, TextAnchor.MiddleCenter, new Color(1f, .35f, .32f), FontStyle.Bold);
            Place(ms.rectTransform, new Vector2(0, 1), new Vector2(250, -248), new Vector2(440, 30));
            for (int i = 0; i < MainItemCount; i++)
            {
                mainItems[i] = MenuButton(mainRoot.transform, MainLabels[i], new Vector2(0, 1), new Vector2(250, -294 - i * 52), new Vector2(380, 46), 25, MainIds[i]); // Build 016: eight lines in the room of six
                mainItems[i].idle = i == 0 ? new Color(.32f, .05f, .08f, .92f) : new Color(.08f, .10f, .15f, .9f);
                mainItems[i].bg.color = mainItems[i].idle;
                mainItems[i].active = Red;
            }
            mainHint = Label(mainRoot.transform, "", 18, TextAnchor.UpperCenter, new Color(.85f, .9f, 1f, .85f), FontStyle.Bold);
            Place(mainHint.rectTransform, new Vector2(0, 0), new Vector2(250, 56), new Vector2(420, 50));

            settingsPanel = Anchored(mainRoot.transform, "Settings", new Vector2(0, 1), new Vector2(720, -410), new Vector2(420, 590)).gameObject; // Build 019: twelve rows (at 610 high it went under the home bar on a notched iPhone)
            var sp = Img(settingsPanel.transform, "Glass", new Color(.01f, .015f, .03f, .86f), rounded); Stretch(sp.rectTransform, 0, 0, 0, 0);
            var st = Big(settingsPanel.transform, "SETTINGS", 34, TextAnchor.UpperCenter, Color.white); Stretch(st.rectTransform, 0, 12, 0, 0);
            Btn Row(string label, int i, string action) => MenuButton(settingsPanel.transform, label, new Vector2(.5f, 1), new Vector2(0, -84 - i * 41), new Vector2(360, 38), 20, action); // Build 019: twelve rows
            sDiff = Row("CPU", 0, "difficulty");
            sRounds = Row("ROUNDS", 1, "rounds");
            sQuality = Row("QUALITY", 2, "quality");
            sSound = Row("SOUND", 3, "mute");
            sBlood = Row("BLOOD", 4, "blood");
            sControls = Row("CONTROLS", 5, "controls");
            sLayout = Row("EDIT TOUCH LAYOUT", 6, "layout");
            sHaptics = Row("HAPTICS", 7, "haptics");
            sFps = Row("FRAME RATE", 8, "fps");
            sRules = Row("RULES", 9, "rules");
            sSubs = Row("SUBMISSIONS", 10, "substyle");
            sMore = Row("SOUND & COMFORT  >>", 11, "settings-more");
            sMore.idle = new Color(.32f, .05f, .08f, .92f); sMore.bg.color = sMore.idle;
            settingsRows = new[] { sDiff, sRounds, sQuality, sSound, sBlood, sControls, sLayout, sHaptics, sFps, sRules, sSubs, sMore };
            // Build 019: SOUND & COMFORT, the second page in the same panel
            comfortRows = new Btn[ComfortIds.Length];
            for (int i = 0; i < ComfortIds.Length; i++)
            {
                bool last = i == ComfortIds.Length - 1;
                comfortRows[i] = Row(last ? "<<  BACK TO SETTINGS" : "", last ? 11 : i, ComfortIds[i]);
                if (last) { comfortRows[i].idle = new Color(.32f, .05f, .08f, .92f); comfortRows[i].bg.color = comfortRows[i].idle; }
                comfortRows[i].rt.gameObject.SetActive(false);
            }

            // the next fight as a strip in the dark top corner: the two fighters in the cage stay in full view below it
            feat = Anchored(mainRoot.transform, "Featured fight", new Vector2(1, 1), new Vector2(-250, -99), new Vector2(440, 170));
            var fp = Img(feat, "Glass", new Color(.01f, .015f, .03f, .8f), rounded); Stretch(fp.rectTransform, 0, 0, 0, 0);
            featA = Picture(feat, "Red corner", null, new Vector2(0, .5f), new Vector2(70, 0), new Vector2(120, 150));
            featB = Picture(feat, "Blue corner", null, new Vector2(1, .5f), new Vector2(-70, 0), new Vector2(120, 150));
            var fh = Label(feat, "MAIN EVENT", 17, TextAnchor.MiddleCenter, Gold, FontStyle.Bold); Place(fh.rectTransform, new Vector2(.5f, 1), new Vector2(0, -24), new Vector2(FeatMiddle, 24));
            featRed = Big(feat, "", 28, TextAnchor.MiddleCenter, Color.white); Place(featRed.rectTransform, new Vector2(.5f, 1), new Vector2(0, -56), new Vector2(FeatMiddle, 36));
            var vs = Big(feat, "VS", 20, TextAnchor.MiddleCenter, Gold); Place(vs.rectTransform, new Vector2(.5f, 1), new Vector2(0, -85), new Vector2(60, 26));
            featBlue = Big(feat, "", 28, TextAnchor.MiddleCenter, Color.white); Place(featBlue.rectTransform, new Vector2(.5f, 1), new Vector2(0, -114), new Vector2(FeatMiddle, 36));
            featInfo = Label(feat, "", 14, TextAnchor.MiddleCenter, new Color(.8f, .86f, .95f), FontStyle.Bold); Place(featInfo.rectTransform, new Vector2(.5f, 1), new Vector2(0, -146), new Vector2(FeatMiddle, 22));
            buildLabel = Label(mainRoot.transform, "", 14, TextAnchor.LowerRight, new Color(1, 1, 1, .55f), FontStyle.Normal);
            Place(buildLabel.rectTransform, new Vector2(1, 0), new Vector2(-250, 27), new Vector2(440, 40)); // Build 008: two lines, the second credits the crowd recordings
            // Build 008: five taps on the build line turn the tester overlay on or off (an invisible button: not in the menu's order)
            var tester = MenuButton(mainRoot.transform, "", new Vector2(1, 0), new Vector2(-250, 27), new Vector2(440, 44), 10, "tester");
            tester.idle = tester.active = new Color(0, 0, 0, 0); tester.bg.color = tester.idle;

            // ---------------------------------------------------------------- fighter select
            selTitle = Big(selectRoot.transform, "SELECT YOUR FIGHTER", 50, TextAnchor.MiddleCenter, Color.white);
            Place(selTitle.rectTransform, new Vector2(.5f, 1), new Vector2(0, -42), new Vector2(900, 64));
            selMode = Label(selectRoot.transform, "", 19, TextAnchor.MiddleCenter, Gold, FontStyle.Bold);
            Place(selMode.rectTransform, new Vector2(.5f, 1), new Vector2(0, -86), new Vector2(900, 26));
            for (int i = 0; i < 2; i++)
            {
                bool l = i == 0;
                var panel = Anchored(selectRoot.transform, l ? "Red corner" : "Blue corner", new Vector2(l ? 0 : 1, .5f), new Vector2(l ? 200 : -200, 6), new Vector2(370, 600));
                selPanel[i] = panel;
                sidePlate[i] = Img(panel, "Plate", new Color(l ? .30f : .05f, .03f, l ? .05f : .25f, .72f), rounded); Stretch(sidePlate[i].rectTransform, 0, 0, 0, 0);
                selSideT[i] = Label(panel, l ? "YOU · RED CORNER" : "OPPONENT · BLUE CORNER", 16, TextAnchor.UpperCenter, l ? new Color(1f, .5f, .5f) : new Color(.55f, .75f, 1f), FontStyle.Bold);
                Stretch(selSideT[i].rectTransform, 0, 8, 0, 0);
                bigPortrait[i] = Picture(panel, "Portrait", null, new Vector2(.5f, 1), new Vector2(0, -170), new Vector2(232, 290));
                selName[i] = Big(panel, "", 36, TextAnchor.MiddleCenter, Color.white); Place(selName[i].rectTransform, new Vector2(.5f, 1), new Vector2(0, -340), new Vector2(360, 46));
                selNick[i] = Label(panel, "", 18, TextAnchor.MiddleCenter, Gold, FontStyle.Bold); Place(selNick[i].rectTransform, new Vector2(.5f, 1), new Vector2(0, -372), new Vector2(360, 24));
                selInfo[i] = Label(panel, "", 16, TextAnchor.UpperCenter, new Color(.86f, .9f, .97f), FontStyle.Bold); Place(selInfo[i].rectTransform, new Vector2(.5f, 1), new Vector2(0, -408), new Vector2(350, 44));
                selStyle[i] = Label(panel, "", 16, TextAnchor.MiddleCenter, new Color(1f, .7f, .45f), FontStyle.Bold); Place(selStyle[i].rectTransform, new Vector2(.5f, 1), new Vector2(0, -446), new Vector2(350, 22));
                string[] statNames = { "POWER", "SPEED", "CHIN", "CARDIO" };
                for (int k = 0; k < 4; k++)
                {
                    var lab = Label(panel, statNames[k], 15, TextAnchor.MiddleLeft, new Color(.8f, .85f, .92f), FontStyle.Bold);
                    Place(lab.rectTransform, new Vector2(.5f, 1), new Vector2(-110, -478 - k * 26), new Vector2(110, 22));
                    var bg = Img(panel, "Stat bg", new Color(0, 0, 0, .55f), null);
                    bg.rectTransform.anchorMin = bg.rectTransform.anchorMax = new Vector2(.5f, 1);
                    bg.rectTransform.pivot = new Vector2(0, .5f);
                    bg.rectTransform.anchoredPosition = new Vector2(-50, -478 - k * 26); bg.rectTransform.sizeDelta = new Vector2(200, 12);
                    var fill = Img(bg.transform, "Stat", l ? Red : Blue, null);
                    fill.rectTransform.anchorMin = new Vector2(0, 0); fill.rectTransform.anchorMax = new Vector2(0, 1); fill.rectTransform.pivot = new Vector2(0, .5f);
                    fill.rectTransform.anchoredPosition = Vector2.zero; fill.rectTransform.sizeDelta = new Vector2(100, 0);
                    statFill[i, k] = fill.rectTransform;
                }
            }
            sideBtn = MenuButton(selectRoot.transform, "PICKING: YOU", new Vector2(.5f, 0), new Vector2(-250, 40), new Vector2(240, 52), 22, "side");
            randomBtn = MenuButton(selectRoot.transform, "RANDOM", new Vector2(.5f, 0), new Vector2(-30, 40), new Vector2(140, 52), 22, "random");
            roundsBtn = MenuButton(selectRoot.transform, "3 ROUNDS", new Vector2(.5f, 0), new Vector2(-250, 102), new Vector2(240, 48), 20, "rounds");
            cpuBtn = MenuButton(selectRoot.transform, "CPU: NORMAL", new Vector2(.5f, 0), new Vector2(-30, 102), new Vector2(200, 48), 20, "difficulty");
            backBtn = MenuButton(selectRoot.transform, "BACK", new Vector2(0, 0), new Vector2(90, 40), new Vector2(140, 52), 22, "back");
            startBtn = MenuButton(selectRoot.transform, "FIGHT!", new Vector2(.5f, 0), new Vector2(310, 70), new Vector2(220, 92), 46, "start");
            startBtn.idle = Red; startBtn.active = Gold; startBtn.bg.color = Red;
            selGrid = Anchored(selectRoot.transform, "Photo grid", new Vector2(.5f, .5f), Vector2.zero, new Vector2(590, 450));

            // ---------------------------------------------------------------- versus
            var vsShade = Img(vsRoot.transform, "Shade", new Color(0, 0, 0, .35f), null); Stretch(vsShade.rectTransform, -400, -400, -400, -400);
            for (int i = 0; i < 2; i++)
            {
                bool l = i == 0;
                var side = Anchored(vsRoot.transform, l ? "Red" : "Blue", new Vector2(l ? 0 : 1, .5f), new Vector2(l ? 300 : -300, 10), new Vector2(560, 640));
                var plate = Img(side, "Corner colour", new Color(l ? .55f : .06f, .04f, l ? .06f : .45f, .55f), null);
                Stretch(plate.rectTransform, 0, 0, 0, 0);
                vsPort[i] = Picture(side, "Portrait", null, new Vector2(.5f, 1), new Vector2(0, -230), new Vector2(360, 450));
                var foot = Img(side, "Name shade", new Color(0, 0, 0, .62f), null); // keeps the name readable over a full-body photo
                foot.rectTransform.anchorMin = new Vector2(0, 0); foot.rectTransform.anchorMax = new Vector2(1, 0); foot.rectTransform.pivot = new Vector2(.5f, 0);
                foot.rectTransform.anchoredPosition = Vector2.zero; foot.rectTransform.sizeDelta = new Vector2(0, 200);
                vsName[i] = Big(side, "", 58, TextAnchor.MiddleCenter, Color.white); Place(vsName[i].rectTransform, new Vector2(.5f, 0), new Vector2(0, 150), new Vector2(560, 72));
                vsInfo[i] = Label(side, "", 20, TextAnchor.UpperCenter, new Color(.95f, .9f, .85f), FontStyle.Bold); Place(vsInfo[i].rectTransform, new Vector2(.5f, 0), new Vector2(0, 68), new Vector2(540, 90));
                if (l) vsLeft = side; else vsRight = side;
            }
            vsMid = Anchored(vsRoot.transform, "Centre", new Vector2(.5f, .5f), Vector2.zero, new Vector2(400, 700));
            Picture(vsMid, "Badge", Spr("badge"), new Vector2(.5f, 1), new Vector2(0, -90), new Vector2(150, 150));
            vsHeadline = Label(vsMid, "", 20, TextAnchor.MiddleCenter, Gold, FontStyle.Bold); Place(vsHeadline.rectTransform, new Vector2(.5f, 1), new Vector2(0, -182), new Vector2(400, 50));
            vsWord = Big(vsMid, "VS", 170, TextAnchor.MiddleCenter, Color.white); Place(vsWord.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -10), new Vector2(400, 200));
            vsEvent = Label(vsMid, "", 20, TextAnchor.MiddleCenter, new Color(1f, .9f, .85f), FontStyle.Bold); Place(vsEvent.rectTransform, new Vector2(.5f, 0), new Vector2(0, 90), new Vector2(400, 80));
            var skip = MakeButton(vsRoot.transform, "", new Vector2(.5f, .5f), Vector2.zero, new Vector2(5000, 5000), false, false, 10, menuButtons);
            skip.idle = skip.active = new Color(0, 0, 0, 0); skip.bg.color = skip.idle; skip.rt.SetAsFirstSibling();
            skip.click = () => OnAction?.Invoke("vs-skip");
        }

        void ShowFrontEnd(string s)
        {
            titleRoot.SetActive(s == "title");
            mainRoot.SetActive(s == "main");
            selectRoot.SetActive(s == "select");
            vsRoot.SetActive(s == "vs");
            bgTitle.SetActive(s == "title");
            bgSelect.SetActive(s == "select" || s == "vs" || s == "career");
            bgShade.SetActive(false);
            if (s == "vs") vsTime = 0;
            if (s == "title") feTime = 0;
        }

        /// <summary>True while a full-screen picture covers the 3D view (the camera can skip rendering).</summary>
        public bool CoversWorld => screen == "title" || screen == "select" || screen == "vs" || screen == "career" && !CareerStageOn;

        /// <summary>A picture made while the game runs (the created fighter as they look in the cage), used like any
        /// Portraits/&lt;key&gt; image from then on. Null forgets it.</summary>
        public void SetPortrait(string key, Texture2D picture) => SetPicture("Portraits/" + key, picture);
        /// <summary>The same for the full-body picture on the tale of the tape (Poses/&lt;key&gt;).</summary>
        public void SetPose(string key, Texture2D picture) => SetPicture("Poses/" + key, picture);
        void SetPicture(string path, Texture2D picture)
        {
            if (sprites.TryGetValue(path, out var old) && old != null && madePortraits.Remove(old)) { var t = old.texture; OctagonUtil.Kill(old); OctagonUtil.Kill(t); }
            sprites.Remove(path);
            if (picture == null) return;
            var s = Sprite.Create(picture, new Rect(0, 0, picture.width, picture.height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
            s.name = path;
            sprites[path] = s;
            madePortraits.Add(s);
        }
        readonly HashSet<Sprite> madePortraits = new HashSet<Sprite>();
        public bool HasPortrait(string key) => Made("Portraits/" + key);
        public bool HasPose(string key) => Made("Poses/" + key);
        bool Made(string path) => sprites.TryGetValue(path, out var s) && s != null && madePortraits.Contains(s);

        public void UpdateFrontEnd(float dt)
        {
            feTime += dt; vsTime += dt;
            KeepStageLayout();
            if (screen == "select") LayoutSelect();
            if (screen == "title")
            {
                var c = tapT.color; c.a = .55f + .45f * Mathf.Sin(feTime * 3.2f); tapT.color = c;
                titleBgRt.localScale = Vector3.one * (1.02f + .04f * Mathf.Sin(feTime * .12f));
                titleBadge.localScale = Vector3.one * (1f + .025f * Mathf.Sin(feTime * 1.4f));
            }
            if (screen == "vs")
            {
                LayoutVersus(Ease(Mathf.Clamp01(vsTime / .45f)));
                float w = Mathf.Clamp01((vsTime - .35f) / .25f);
                vsWord.rectTransform.localScale = Vector3.one * Mathf.Lerp(2.4f, 1f, Ease(w));
                var c = vsWord.color; c.a = w; vsWord.color = c;
            }
            if (screen == "main") LayoutMain();
            if (screen == "main" && mainFocus >= 0)
                for (int i = 0; i < MainItemCount; i++)
                    if (mainItems[i].pointer == int.MinValue) mainItems[i].bg.color = i == mainFocus ? new Color(.62f, .08f, .12f, .95f) : mainItems[i].idle;
            if (screen == "main" && settingsPanel.activeSelf)
            {
                var rows = SettingsPage == 0 ? settingsRows : comfortRows; // built once (no per-frame array)
                for (int i = 0; i < rows.Length; i++)
                    if (rows[i].pointer == int.MinValue) rows[i].bg.color = i == settingsFocus ? new Color(.62f, .08f, .12f, .95f) : rows[i].idle;
            }
            if (screen == "career") UpdateCareer(dt);
        }

        static float Ease(float x) => 1 - (1 - x) * (1 - x) * (1 - x);

        const float FeatMiddle = 172f; // between the two photos of the main event
        /// <summary>A long name gets smaller letters instead of a second line, or of running into what stands beside it. Without a room it may fill its field.</summary>
        static void FitName(Text t, string name, int size, float room = 0)
        {
            if (room <= 0) room = t.rectTransform.rect.width;
            t.text = name; t.fontSize = size;
            float w = t.preferredWidth;
            if (w > room) t.fontSize = Mathf.Max(12, Mathf.FloorToInt(size * room / w));
            while (t.fontSize > 12 && t.preferredWidth > room) t.fontSize--;
        }

        const float MenuColumn = 480f; // how far the menu reaches into the free part of the screen
        /// <summary>The part of the screen (viewport 0..1) the main menu leaves open for the two fighters behind it.</summary>
        public Rect MenuStageArea(float aspect) => Rect.MinMaxRect(safe.anchorMin.x + MenuColumn / (RefHeight * aspect), 0, safe.anchorMax.x, 1);

        /// <summary>The hint stays under the last button of the menu, also where a home bar makes the screen shorter.</summary>
        void LayoutMain() => mainHint.rectTransform.anchoredPosition = new Vector2(250, Mathf.Min(56f, safe.rect.height - 711f));

        /// <summary>Both corners slide in (k 0..1) and leave room for what stands between them: on a narrow screen it all gets smaller together. The
        /// full-body pictures end below the top edge.</summary>
        void LayoutVersus(float k)
        {
            float w = safe.rect.width, s = Mathf.Clamp((w - 40f) / 1420f, .6f, 1f), away = 300f * s + NotchWidth, at = 20f + 280f * s;
            vsLeft.localScale = vsRight.localScale = vsMid.localScale = Vector3.one * s;
            vsLeft.anchoredPosition = new Vector2(Mathf.Lerp(-away, at, k), 10);
            vsRight.anchoredPosition = new Vector2(Mathf.Lerp(away, -at, k), 10);
            float tall = Mathf.Min(700f, (safe.rect.height * .5f - 18f) / s + 320f);
            foreach (var p in vsPort) if (p.rectTransform.pivot.y == 0) p.rectTransform.sizeDelta = new Vector2(400, tall); // not the small portrait
        }

        int mainFocus;
        public void SetMain(FighterDef p, FighterDef c, int focus, bool settingsOpen, string diff, string rounds, string quality, bool muted, string build,
            bool blood = true, int settingsRow = -1, string controls = "CONTROLS: BUTTONS", string haptics = "HAPTICS: STRONG", string fps = "FRAME RATE: AUTO",
            string rules = "RULES: STANDARD", string subs = "SUBMISSIONS: AUTO")
        {
            sSubs.label.text = subs;
            // Build 019: one page of the panel at a time
            for (int i = 0; i < settingsRows.Length; i++) settingsRows[i].rt.gameObject.SetActive(SettingsPage == 0);
            for (int i = 0; i < comfortRows.Length; i++) comfortRows[i].rt.gameObject.SetActive(SettingsPage == 1);
            comfortRows[0].label.text = SoundMix.Label(SoundMix.Bus.Music);
            comfortRows[1].label.text = SoundMix.Label(SoundMix.Bus.Hits);
            comfortRows[2].label.text = SoundMix.Label(SoundMix.Bus.Crowd);
            comfortRows[3].label.text = SoundMix.Label(SoundMix.Bus.Voice);
            comfortRows[4].label.text = Comfort.ShakeLabel;
            comfortRows[5].label.text = Comfort.FlashLabel;
            comfortRows[6].label.text = Comfort.TextLabel;
            comfortRows[7].label.text = Comfort.TipsLabel;
            comfortRows[8].label.text = Comfort.CameraLabel; // Build 019
            sControls.label.text = controls; sHaptics.label.text = haptics; sFps.label.text = fps; sRules.label.text = rules;
            mainFocus = focus;
            settingsFocus = settingsOpen ? settingsRow : -1;
            // Build 016: FIRST NIGHT is lit in gold until it has been finished once
            var fn = mainItems[FirstNightItem]; fn.idle = OctagonFightDirector.FirstNightDone ? new Color(.08f, .10f, .15f, .9f) : new Color(.45f, .33f, .06f, .95f);
            if (fn.pointer == int.MinValue && focus != FirstNightItem) fn.bg.color = fn.idle;
            mainHint.text = settingsOpen ? Device == PromptDevice.Touch ? "Tap a line to change it · SETTINGS closes" : "UP / DOWN choose · CONFIRM change · BACK close" : focus >= 0 && focus < MainItemCount ? MainHints[focus] : "";
            settingsPanel.SetActive(settingsOpen);
            sDiff.label.text = diff; sRounds.label.text = rounds; sQuality.label.text = quality; sSound.label.text = muted ? "SOUND: OFF" : "SOUND: ON";
            sBlood.label.text = blood ? "BLOOD: ON" : "BLOOD: OFF";
            featA.sprite = Portrait(p); featA.enabled = featA.sprite != null;
            featB.sprite = Portrait(c); featB.enabled = featB.sprite != null;
            FitName(featRed, p.name, 28, FeatMiddle); FitName(featBlue, c.name, 28, FeatMiddle);
            featInfo.text = p.champion || c.champion ? "CHAMPION IN ACTION" : "McMORRAN ARENA";
            feat.gameObject.SetActive(!settingsOpen); // the settings need the room on a tablet
            buildLabel.text = build;
        }

        readonly RectTransform[] selPanel = new RectTransform[2];
        RectTransform selGrid;
        float selLaidWidth, selLaidHeight;
        /// <summary>Corner panel, photo grid, corner panel: side by side on every screen. On a 4:3 tablet there is not enough room for
        /// their full size (the grid covered both fighters), so they shrink and the bottom buttons move clear of BACK.</summary>
        void LayoutSelect()
        {
            float w = safe.rect.width, h = safe.rect.height;
            if (selGrid == null || w < 1f || Mathf.Abs(w - selLaidWidth) < 1f && Mathf.Abs(h - selLaidHeight) < 1f) return;
            selLaidWidth = w; selLaidHeight = h;
            float s = Mathf.Clamp((w - 10f) / 1344f, .6f, 1f), top = h * .5f + 306f;
            float shift = Mathf.Clamp((1120f - w) * .4f, 0f, 44f);
            // beside a notch the two rows of buttons don't fit between the panels, so the panels end above them
            const float aboveButtons = 134f, buttonsReach = 428f;
            if (buttonsReach + shift > w * .5f - 15f - 370f * s && top - 600f * s < aboveButtons)
            {
                top = Mathf.Min(h - 12f, aboveButtons + 600f * s);
                s = Mathf.Min(s, (top - aboveButtons) / 600f);
            }
            for (int i = 0; i < 2; i++)
            {
                selPanel[i].localScale = Vector3.one * s;
                selPanel[i].anchoredPosition = new Vector2((i == 0 ? 1f : -1f) * (15f + 185f * s), top - 300f * s - h * .5f);
            }
            selGrid.localScale = Vector3.one * s;
            selGrid.anchoredPosition = new Vector2(0, 160f * (1f - s));
            foreach (var (b, x) in new[] { (sideBtn, -250f), (randomBtn, -30f), (roundsBtn, -250f), (cpuBtn, -30f), (startBtn, 310f) })
                b.rt.anchoredPosition = new Vector2(x + shift, b.rt.anchoredPosition.y);
        }

        /// <summary>CI: the words under the places of the photo grid that are on screen.</summary>
        public List<string> DebugGrid
        {
            get
            {
                var all = new List<string>();
                foreach (var b in tiles) if (b.visible) all.Add(b.label.text);
                foreach (var b in new[] { newTile, moreTile }) if (b != null && b.visible) all.Add(b.label.text);
                return all;
            }
        }

        static float StatBar(float v) => Mathf.Clamp(.15f + (v - .88f) / .36f * .85f, .08f, 1f);

        const int GridColumns = 5, GridPlaces = 15;

        /// <summary>One place of the photo grid.</summary>
        Btn GridTile(string name, string words, string action)
        {
            var b = new Btn { round = false };
            b.rt = Anchored(selGrid, name, new Vector2(.5f, .5f), Vector2.zero, new Vector2(110, 140));
            b.bg = Img(b.rt, "Bg", new Color(.05f, .06f, .09f, .92f), rounded);
            b.idle = new Color(.05f, .06f, .09f, .92f); b.active = new Color(.2f, .22f, .3f, .95f);
            b.label = Label(b.rt, words, 14, TextAnchor.LowerCenter, Color.white, FontStyle.Bold);
            Stretch(b.label.rectTransform, 2, 0, 2, 4);
            if (action != null) b.click = () => OnAction?.Invoke(action);
            menuButtons.Add(b);
            return b;
        }

        Image TileFrame(Btn b, Color color)
        {
            var frame = Img(b.rt, "Cursor", color, rounded); Stretch(frame.rectTransform, -5, -5, -5, -5);
            frame.type = Image.Type.Sliced; frame.fillCenter = false; frame.pixelsPerUnitMultiplier = 3.5f; // thin outline that keeps the name readable
            return frame;
        }

        public void NextPage() { selPage = (selPage + 1) % selPages; }

        /// <summary>The photo grid and both corners. Build 009: the owner's fighters, then the fighters of finished careers, then one empty place that says
        /// how to get one. With more than fifteen of them the last place turns the page.</summary>
        /// <param name="places">What a tap on each of them sends ("pick-" and this number).</param>
        public void SetSelect(IReadOnlyList<FighterDef> roster, IReadOnlyList<int> places, FighterDef p, FighterDef c, bool pickingOpponent, string mode, string rounds, string diff)
        {
            while (tiles.Count < roster.Count)
            {
                int idx = tiles.Count;
                var b = GridTile("Photo " + (idx + 1), "", null);
                b.click = () => OnAction?.Invoke("pick-" + tilePlaces[idx]);
                var pic = Img(b.rt, "Portrait", Color.white, null); pic.preserveAspect = true;
                Stretch(pic.rectTransform, 4, 4, 4, 26);
                b.label.transform.SetAsLastSibling();
                var tag = Label(b.rt, "", 13, TextAnchor.UpperRight, Gold, FontStyle.Bold); Stretch(tag.rectTransform, 0, 4, 6, 0);
                tilePics.Add(pic); tileTags.Add(tag); tileFrames.Add(TileFrame(b, Color.clear)); tilePlaces.Add(-1);
                tiles.Add(b);
            }
            if (newTile == null)
            {
                newTile = GridTile("Your fighter", "YOUR FIGHTER", "career");
                newTile.idle = newTile.bg.color = new Color(.05f, .06f, .09f, .6f);
                var plus = Big(newTile.rt, "+", 56, TextAnchor.MiddleCenter, new Color(Gold.r, Gold.g, Gold.b, .85f)); Place(plus.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 30), new Vector2(100, 60));
                var how = Label(newTile.rt, "FINISH A CAREER\nTO GET YOURS IN", 12, TextAnchor.MiddleCenter, new Color(.72f, .78f, .88f), FontStyle.Bold); Place(how.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -22), new Vector2(106, 34));
                TileFrame(newTile, new Color(Gold.r, Gold.g, Gold.b, .28f));
                moreTile = GridTile("More", "", "page");
                var arrow = Big(moreTile.rt, "›", 72, TextAnchor.MiddleCenter, Color.white); Place(arrow.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 16), new Vector2(100, 80));
            }
            LayoutSelect();

            int cells = roster.Count + 1, per = cells <= GridPlaces ? GridPlaces : GridPlaces - 1, focus = -1;
            for (int i = 0; i < roster.Count; i++) if (roster[i] == (pickingOpponent ? c : p)) focus = i;
            selPages = (cells + per - 1) / per;
            if (focus >= 0 && focus != selFocus) selPage = focus / per; // the page with the pick, until the player turns it
            selFocus = focus; selPage = Mathf.Clamp(selPage, 0, selPages - 1);
            int rows = selPages > 1 ? 3 : (cells + GridColumns - 1) / GridColumns;
            float top = 196f - (3 - rows) * 74f; // two rows stand in the middle
            void Put(Btn b, int at, bool on)
            {
                b.visible = on; b.rt.gameObject.SetActive(on);
                if (on) b.rt.anchoredPosition = new Vector2(-232 + at % GridColumns * 116, top - at / GridColumns * 148);
            }
            for (int i = 0; i < tiles.Count; i++)
            {
                Put(tiles[i], i % per, i < roster.Count && i / per == selPage);
                if (!tiles[i].visible) continue;
                var d = roster[i];
                tilePlaces[i] = places[i];
                tilePics[i].sprite = Portrait(d); tilePics[i].enabled = tilePics[i].sprite != null;
                FitName(tiles[i].label, d.name, 14, 106);
                tileTags[i].text = d.champion ? "CHAMP" : d.fromCareer ? "CAREER" : "";
                bool isP = d == p, isC = d == c;
                tileFrames[i].color = isP && isC ? Gold : isP ? Red : isC ? Blue : Color.clear;
            }
            Put(newTile, roster.Count % per, roster.Count / per == selPage);
            Put(moreTile, GridPlaces - 1, selPages > 1);
            moreTile.label.text = "PAGE " + (selPage + 1) + " OF " + selPages;

            FighterDef[] f = { p, c };
            for (int i = 0; i < 2; i++)
            {
                var d = f[i];
                bigPortrait[i].sprite = Portrait(d);
                bigPortrait[i].enabled = bigPortrait[i].sprite != null;
                FitName(selName[i], d.name, 36);
                selNick[i].text = d.champion ? d.weightClass.ToUpperInvariant() + " CHAMPION" : d.fromCareer ? d.honors : d.nickname;
                string rec = string.IsNullOrEmpty(d.record) ? "" : "  ·  " + d.record;
                selInfo[i].text = (d.fullName != d.name && !string.IsNullOrEmpty(d.fullName) ? d.fullName + "\n" : "") +
                                  $"{d.heightText} · {d.weightText} · {d.weightClass}{rec}";
                selStyle[i].text = (d.Style != null ? d.Style.name.ToUpperInvariant() : d.style.ToUpperInvariant()) + " · " + d.stance.ToUpperInvariant() + " · " + d.hometown.ToUpperInvariant();
                var y = d.fromCareer ? d.Style : null; // what they trained in their career is in their fight style
                float[] v = { y != null ? (y.punchPower + y.kickPower) * .5f : d.power, y != null ? (y.punchSpeed + y.kickSpeed + y.footSpeed) / 3f : d.speed, d.chin, d.cardio };
                for (int k = 0; k < 4; k++) statFill[i, k].sizeDelta = new Vector2(200 * StatBar(v[k]), 0);
                sidePlate[i].color = (i == 1) == pickingOpponent
                    ? new Color(i == 0 ? .45f : .06f, .04f, i == 0 ? .07f : .38f, .82f)
                    : new Color(i == 0 ? .22f : .03f, .02f, i == 0 ? .04f : .16f, .62f);
            }
            sideBtn.label.text = pickingOpponent ? "PICKING: OPPONENT" : "PICKING: YOU";
            sideBtn.bg.color = sideBtn.idle = pickingOpponent ? new Color(.08f, .2f, .5f, .95f) : new Color(.5f, .07f, .1f, .95f);
            roundsBtn.label.text = rounds; cpuBtn.label.text = diff;
            selMode.text = mode;
        }

        public void SetVersus(FighterDef a, FighterDef b, string headline, string eventLine)
        {
            FighterDef[] f = { a, b };
            for (int i = 0; i < 2; i++)
            {
                var d = f[i];
                // Build 007: the full-body picture stands tall behind the name; the portrait is the fallback
                var pose = PoseArt(d);
                var prt = vsPort[i].rectTransform;
                if (pose != null)
                {
                    vsPort[i].sprite = pose;
                    prt.anchorMin = prt.anchorMax = new Vector2(.5f, 0); prt.pivot = new Vector2(.5f, 0);
                    prt.anchoredPosition = new Vector2(0, 0); prt.sizeDelta = new Vector2(400, 700);
                }
                else
                {
                    vsPort[i].sprite = Portrait(d);
                    prt.anchorMin = prt.anchorMax = new Vector2(.5f, 1); prt.pivot = new Vector2(.5f, .5f);
                    prt.anchoredPosition = new Vector2(0, -230); prt.sizeDelta = new Vector2(360, 450);
                }
                vsPort[i].enabled = vsPort[i].sprite != null;
                FitName(vsName[i], d.name, 58, 530f);
                string rec = string.IsNullOrEmpty(d.record) ? "" : "  ·  " + d.record;
                vsInfo[i].text = (string.IsNullOrEmpty(d.nickname) ? "" : d.nickname + "\n") + $"{d.heightText} · {d.weightText}{rec}\n{d.hometown.ToUpperInvariant()}";
            }
            vsHeadline.text = headline;
            vsEvent.text = eventLine.Replace(" · THE BELT", "\nTHE BELT"); // both lines fit between the corners
            vsTime = 0;
        }

        public float VersusTime => vsTime;
    }
}
