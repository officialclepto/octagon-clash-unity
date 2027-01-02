using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>
    /// The pause screen: the menu on the left, and on the right how to fight with the device in use (the touch buttons by their
    /// names, or a gamepad's buttons, or the keyboard's keys). Build 007: it is laid out from the width of the screen (the
    /// buttons and the help ran off both sides of a 4:3 tablet), and the help covers power punches, parries and slips.
    /// </summary>
    public sealed partial class OctagonHud
    {
        readonly Btn[] pauseBtns = new Btn[3];
        Btn pQuality, pSound, pControls, pLayout, pPhoto; // Build 016: PHOTO MODE
        RectTransform pausePanel;
        Text pauseTitle, pauseHelpTitle, pauseHelp;
        Btn pPage; int pausePage; // Build 018: HOW TO FIGHT, then the MOVES pages

        void BuildPause()
        {
            var shade = Img(pauseRoot.transform, "Shade", new Color(0, 0, 0, .62f), null); Stretch(shade.rectTransform, -400, -400, -400, -400);
            pauseTitle = Big(pauseRoot.transform, "PAUSED", 50, TextAnchor.MiddleLeft, Color.white);
            Btn Row(string label, string action, int size)
            {
                var b = MakeButton(pauseRoot.transform, label, new Vector2(.5f, 1), Vector2.zero, new Vector2(400, 70), false, false, size, menuButtons);
                b.click = () => OnAction?.Invoke(action);
                return b;
            }
            pauseBtns[0] = Row("RESUME", "resume", 26);
            pauseBtns[0].idle = new Color(.62f, .08f, .12f, .95f); pauseBtns[0].bg.color = pauseBtns[0].idle;
            pauseBtns[1] = Row("RESTART FIGHT", "restart", 22);
            pauseBtns[2] = Row("FIGHTER SELECT", "select", 22);
            pQuality = Row("QUALITY", "quality", 20);
            pSound = Row("SOUND", "mute", 20);
            pControls = Row("CONTROLS", "controls", 20);
            pLayout = Row("EDIT TOUCH LAYOUT", "layout", 20);
            pPhoto = Row("PHOTO MODE", "photo", 20);

            pausePanel = Anchored(pauseRoot.transform, "How to fight", new Vector2(.5f, 1), Vector2.zero, new Vector2(820, 640));
            var glass = Img(pausePanel, "Glass", new Color(.012f, .016f, .03f, .86f), rounded); Stretch(glass.rectTransform, 0, 0, 0, 0);
            var line = Img(pausePanel, "Accent", new Color(.84f, .11f, .16f), null);
            line.rectTransform.anchorMin = new Vector2(0, 1); line.rectTransform.anchorMax = new Vector2(1, 1);
            line.rectTransform.offsetMin = new Vector2(10, -3); line.rectTransform.offsetMax = new Vector2(-10, 0);
            pauseHelpTitle = Big(pausePanel, "HOW TO FIGHT", 28, TextAnchor.UpperLeft, Color.white); Stretch(pauseHelpTitle.rectTransform, 24, 14, 24, 0);
            pauseHelp = Label(pausePanel, "", 21, TextAnchor.UpperLeft, new Color(.86f, .91f, 1f), FontStyle.Normal); Stretch(pauseHelp.rectTransform, 24, 62, 24, 16);
            pauseHelp.supportRichText = true; pauseHelp.lineSpacing = 1.06f;
            // as large as the panel allows: a narrow tablet gets smaller letters instead of losing the last lines
            pauseHelp.resizeTextForBestFit = true; pauseHelp.resizeTextMinSize = 13; pauseHelp.resizeTextMaxSize = 26;
            pauseHelp.verticalOverflow = VerticalWrapMode.Truncate;
            pPage = MakeButton(pausePanel, "MOVES »", new Vector2(1, 1), new Vector2(-124, -34), new Vector2(220, 48), false, false, 19, menuButtons);
            pPage.click = () => OnAction?.Invoke("pause-page");
            LayoutPause();
        }

        /// <summary>Menu and help side by side in the middle of the screen, as wide as the screen allows.</summary>
        void LayoutPause()
        {
            if (pausePanel == null) return;
            float w = Mathf.Min(1290f, Mathf.Max(760f, safe.rect.width) - 44f), h = Mathf.Max(600f, safe.rect.height);
            float col = Mathf.Clamp(w * .31f, 270f, 390f), gap = 26f, x = -w * .5f + col * .5f;
            Place(pauseTitle.rectTransform, new Vector2(.5f, 1), new Vector2(x, -54), new Vector2(col, 60));
            float y = 96f;
            foreach (var b in new[] { pauseBtns[0], pauseBtns[1], pauseBtns[2], pPhoto, pQuality, pSound, pControls, pLayout })
            {
                if (!b.rt.gameObject.activeSelf) continue; // a career fight has no RESTART
                bool main = b == pauseBtns[0] || b == pauseBtns[1] || b == pauseBtns[2];
                float tall = main ? 68f : 56f;
                Place(b.rt, new Vector2(.5f, 1), new Vector2(x, -y - tall * .5f), new Vector2(col, tall));
                y += tall + (b == pauseBtns[2] ? 18f : 8f);
            }
            float wide = w - col - gap, high = Mathf.Min(h - 56f, 660f);
            Place(pausePanel, new Vector2(.5f, 1), new Vector2(w * .5f - wide * .5f, -28f - high * .5f), new Vector2(wide, high));
        }

        /// <summary>Build 010: the player's own combo, for the move help.</summary>
        public string MyCombo { get; set; }

        public void SetPause(string quality, bool muted)
        {
            pQuality.label.text = quality; pSound.label.text = muted ? "SOUND: OFF" : "SOUND: ON";
            pControls.label.text = "CONTROLS: " + SchemeLabel;
            pausePage = Mathf.Clamp(pausePage, 0, MovesPages);
            if (pausePage == 0)
            {
                pauseHelpTitle.text = Device == PromptDevice.Touch ? "HOW TO FIGHT  ·  TOUCH" : Device == PromptDevice.Gamepad ? "HOW TO FIGHT  ·  GAMEPAD" : "HOW TO FIGHT  ·  KEYBOARD";
                pauseHelp.text = FightHelp(Device, SchemeId, MyCombo, PlayerSubStyle);
            }
            else
            {
                pauseHelpTitle.text = "MOVES  ·  " + MovesTitles[pausePage - 1];
                pauseHelp.text = MovesPage(pausePage - 1);
            }
            pPage.label.text = pausePage == 0 ? "MOVES »" : pausePage < MovesPages ? "NEXT »" : "HOW TO FIGHT »";
            LayoutPause();
        }

        /// <summary>How to fight, with the names of the controls on this device.</summary>
        public static string FightHelp(PromptDevice device, string scheme, string combo = null, SubStyle grip = SubStyle.Needle)
        {
            var s = new StringBuilder(1400);
            void P(string control, string what)
            {
                if (s.Length > 0) s.Append("\n<size=7>\n</size>");
                s.Append("<color=#ffd27a>").Append(control).Append("</color>   ").Append(what);
            }
            const string load = "Hold one to load a power punch, let go to throw it.";
            const string grab = "Clinch up close, shoot a takedown from mid range. It also sprawls, and pounces on a knockdown.";
            switch (device)
            {
                case PromptDevice.Touch:
                    if (scheme == "swipe") P("PAD", "Tap: jab. Swipe up: cross, sideways: hook, down: uppercut. Hold: block.");
                    else P("JAB · CROSS · HOOK · UPPER", "Tap to punch. Hold one to load a power punch, let go when the ring is full.");
                    P("KICK · LOW KICK", "A kick to the body, a kick to the leg.");
                    P("LEVEL", "Tap it and punches go to the body and KICK to the head. Tap again to switch back.");
                    if (scheme == "swipe") P("PARRY", "Start the block just before a punch lands to knock it away.");
                    else P("BLOCK", "Hold to guard. Press it just before a punch lands to parry. With LOW KICK it checks a low kick.");
                    P("SLIP", "Tap it, or flick it left, right or down to pick the way you go.");
                    P("GRAB", grab);
                    P("COUNTER", "After a parry, a slip or a check the punches glow gold. Hit back at once, it hurts more.");
                    break;
                case PromptDevice.Gamepad:
                    P("X · Y · B · RB", "Jab, cross, hook, uppercut. " + load);
                    P("A · RT", "Body kick, low kick.");
                    P("LB", "Hold it and punches go to the body, the kick to the head and the block covers the body.");
                    P("LT", "Hold to guard. Press it just before a punch lands to parry. With RT it checks a low kick. Tap it in your own windup to feint.");
                    P("RIGHT STICK", "Flick left or right to slip, down to pull back.");
                    P("D-PAD DOWN", grab);
                    P("D-PAD UP", "Switch stance.");
                    P("COUNTER", "After a parry, a slip or a check, hit back at once: it hurts more.");
                    break;
                default:
                    P("W A S D", "Move. W always goes toward your opponent.");
                    P("J · K · U · I", "Jab, cross, hook, uppercut. " + load);
                    P("O · L", "Body kick, low kick.");
                    P("SHIFT", "Hold it and punches go to the body, the kick to the head and the block covers the body.");
                    P("SPACE", "Hold to guard. Press it just before a punch lands to parry. With L it checks a low kick. Tap it in your own windup to feint.");
                    P("Q · E", "Slip left or right. With S held: pull back.");
                    P("G", grab);
                    P("X · R · M", "Switch stance, restart the fight, sound on or off.");
                    P("COUNTER", "After a parry, a slip or a check, hit back at once: it hurts more.");
                    break;
            }
            P("COMBOS", "Jab » cross, hook or a kick.  Cross » hook or a kick.  Hook » cross, uppercut or a kick. The third clean shot rocks hardest.");
            // Build 010: the moves that have no button of their own, in three lines (the panel has room for little more on a phone)
            // the sticks move you as the camera sees it, so "forward" is wherever he stands on the screen
            string rush = device == PromptDevice.Touch ? "the stick all the way at him" : device == PromptDevice.Gamepad ? "the left stick all the way at him" : "W tapped twice and held";
            string kickKey = device == PromptDevice.Touch ? "KICK" : device == PromptDevice.Gamepad ? "A" : "O";
            string crossKey = device == PromptDevice.Touch ? "CROSS" : device == PromptDevice.Gamepad ? "Y" : "K";
            string hookKey = device == PromptDevice.Touch ? "HOOK" : device == PromptDevice.Gamepad ? "B" : "U";
            string upperKey = device == PromptDevice.Touch ? "UPPER" : device == PromptDevice.Gamepad ? "RB" : "I";
            string levelKey = device == PromptDevice.Touch ? "LEVEL" : device == PromptDevice.Gamepad ? "LB" : "SHIFT";
            string backKey = device == PromptDevice.Touch ? "Stick back" : device == PromptDevice.Gamepad ? "Left stick back" : "S";
            P("BIG SHOTS", "Rush in (" + rush + "), then " + kickKey + ": FLYING KNEE, or " + crossKey + ": SUPERMAN PUNCH. " +
              kickKey + " as he shoots, or dips to: KNEE. " + hookKey + " right after a miss: SPINNING BACK FIST, " + kickKey + ": SPINNING BACK KICK. " +
              levelKey + " + LOW KICK: CALF KICK. " + backKey + " + " + kickKey + ": TEEP, a push kick that stops a rush, a leap or a shot. Feint, then " + kickKey + ": QUESTION MARK KICK (starts low, lands high)."); // Build 016; Build 019 the teep and the question mark kick
            P("CLINCH", kickKey + ": knee. With " + levelKey + ": knee to the head. " + upperKey + ": uppercut. " + hookKey + ": elbow. Jab, cross: short punches.");
            P("KNOCKOUTS", "A counter right as he starts, a loaded punch, a leap or spin that lands, or a knee into his shot can end it at once." +
              (string.IsNullOrEmpty(combo) ? "" : " Your combo: " + combo + "."));
            // Build 008: submissions
            string kick = device == PromptDevice.Touch ? "KICK" : device == PromptDevice.Gamepad ? "A" : "O", level = device == PromptDevice.Touch ? "LEVEL" : device == PromptDevice.Gamepad ? "LB" : "SHIFT";
            string grabKey = device == PromptDevice.Touch ? "GRAB" : device == PromptDevice.Gamepad ? "D-PAD DOWN" : "G";
            P("SUB  (" + kick + ")", "On the mat " + kick + " goes for a hold: armbar from the mount, choke from the back, americana from side control (with " + level + ": arm-triangle), triangle off your back (with " + level + ": kimura). Half guard on top: arm-triangle (with " + level + ": Brabo). When his neck is there after a sprawl or in the clinch: guillotine (after a sprawl with " + level + ": D'Arce). If he turns away under your mount, " + grabKey + " takes his back. The TRAINING CAMP has a class for all seven."); // Build 012
            P("GRIP BATTLE  ·  " + FightSim.SubStyleName(grip), GripHow(grip, device) + " Fill your bar first to make him tap, or to get out. A hold that fails costs you. Pick the battle in SETTINGS · SUBMIT."); // Build 018
            return s.ToString();
        }

        // ---- Build 018: the MOVES pages: every position, what it leads to and what to press, for the device and layout in use
        const int MovesPages = 4;
        static readonly string[] MovesTitles = { "ON TOP", "UNDERNEATH", "SUBMISSIONS", "GETTING THERE" };

        public void NextPausePage() { pausePage = (pausePage + 1) % (MovesPages + 1); }
        public void ResetPausePage() { pausePage = 0; }
        public int DebugPausePage => pausePage;

        static string GripHow(SubStyle grip, PromptDevice device)
        {
            bool touch = device == PromptDevice.Touch;
            switch (grip)
            {
                case SubStyle.Roll: return (touch ? "Roll the stick" : device == PromptDevice.Gamepad ? "Roll the left stick" : "Roll round with W A S D") + " to move the marker round the ring and keep it in the gold arc as it drifts: while it is in, your bar fills.";
                case SubStyle.Trace: return (touch ? "Swipe the arrows (the pad, or flick the stick)" : "Flick the stick or tap W A S D the way of each arrow") + ", in order. A clean, quick trace cranks hardest; a wrong one slips and starts the path again.";
                case SubStyle.Pressure: return "Hold " + (touch ? "BLOCK" : device == PromptDevice.Gamepad ? "LT" : "SPACE") + " to squeeze and keep the pressure in the green band: too hard gasses you. Hit the punch button that lights up gold for a big jump.";
                default: return "Tap any button as the needle crosses the gold: gold fills your bar, a miss slips.";
            }
        }

        string MovesPage(int page)
        {
            var s = new StringBuilder(1200);
            void P(string control, string what)
            {
                if (s.Length > 0) s.Append("\n<size=7>\n</size>");
                s.Append("<color=#ffd27a>").Append(control).Append("</color>   ").Append(what);
            }
            bool touch = Device == PromptDevice.Touch, swipeOn = touch && SwipeScheme;
            string grab = Key("grab"), kick = Key("kick"), level = Key("level"), slip = Key("slip"), block = Key("block"), low = Key("low");
            string punch = swipeOn ? "THE PAD" : Key("punches"), elbow = swipeOn ? "SWIPE SIDE / DOWN" : Key("elbows");
            switch (page)
            {
                case 0:
                    P("GUARD", "He has his legs round you. " + grab + ": pass to HALF GUARD. " + punch + ": punch, " + elbow + ": elbow. " + slip + ": stand up.");
                    P("HALF GUARD", grab + ": pass to SIDE CONTROL. " + kick + ": ARM-TRIANGLE (with " + level + ": BRABO). " + slip + ": stand up.");
                    P("SIDE CONTROL", grab + ": pass to the MOUNT. " + kick + ": AMERICANA (with " + level + ": ARM-TRIANGLE). " + low + ": knee to the body.");
                    P("FULL MOUNT", punch + " and " + elbow + " rain down. " + kick + ": ARMBAR. When he TURNS AWAY to escape, " + grab + " takes his BACK.");
                    P("BACK TAKEN", kick + ": REAR-NAKED CHOKE. " + punch + ": punches. " + slip + ": stand up.");
                    P("UP THE FENCE", "He walks up the cage. " + grab + ": drag him back down (from halfway up with " + level + ": take the back).");
                    P("FINISH HIM", "He is down from a punch: " + punch + " or " + grab + " jumps on him. Unanswered shots and the referee stops it.");
                    break;
                case 1:
                    P("COVER", "Hold " + (swipeOn ? "the pad" : block) + ": his shots hurt far less and the referee lets it go on.");
                    P("GUARD", kick + ": TRIANGLE (with " + level + ": KIMURA). " + grab + ": SWEEP when he is tired. " + punch + ": punches up. Stick back: scoot to the fence and walk up it.");
                    P("HALF GUARD", kick + ": KIMURA. " + grab + ": SWEEP. " + slip + ": work back to guard.");
                    P("SIDE CONTROL", grab + ": frame and SHRIMP out. " + slip + ": escape a little at a time.");
                    P("MOUNTED", slip + ": bridge and escape (halfway out you turn away: he can take your back). " + grab + ": BRIDGE AND ROLL.");
                    P("BACK TAKEN", grab + ": turn in hard. " + slip + ": escape. Cover the neck with " + (swipeOn ? "the pad" : block) + ".");
                    P("A HOLD ON YOU", "Fight it with your grip battle (" + FightSim.SubStyleName(PlayerSubStyle) + "): fill the ESCAPE bar before he fills his, or last the five seconds.");
                    break;
                case 2:
                    P("SUB  (" + kick + ")", "The hold comes from where you are. The " + kick + " button glows gold when one is there.");
                    P("FULL MOUNT", "ARMBAR.");
                    P("BACK TAKEN", "REAR-NAKED CHOKE.");
                    P("SIDE CONTROL", "AMERICANA; with " + level + ": ARM-TRIANGLE.");
                    P("HALF GUARD", "On top: ARM-TRIANGLE; with " + level + ": BRABO. Underneath: KIMURA.");
                    P("GUARD", "Underneath: TRIANGLE; with " + level + ": KIMURA.");
                    P("STANDING", "His neck is there (he shot, or ducked in the clinch): GUILLOTINE; after a sprawl with " + level + ": D'ARCE.");
                    P("GRIP BATTLE  ·  " + FightSim.SubStyleName(PlayerSubStyle), GripHow(PlayerSubStyle, Device));
                    break;
                default:
                    P("CLINCH", grab + " up close. In the clinch: " + grab + " trips him to the mat, " + kick + " knees, " + slip + " lets go.");
                    P("DOUBLE LEG", (touch ? "Tap LEVEL, then GRAB" : level + " + " + grab) + " from a step or two away: he goes down, you land in his guard.");
                    P("SPRAWL", grab + " as he shoots. His neck is there after it: GUILLOTINE.");
                    P("ON THE FENCE", "Pin him: knees, lean in, " + (touch ? "LEVEL + TRIP" : level + " + " + grab) + " for the double leg against the cage.");
                    P("GROUND SCHOOL", "The TRAINING CAMP has eight lessons that walk you through all of it, with a partner who goes along.");
                    break;
            }
            return s.ToString();
        }

        /// <summary>Training: one move at a time to try, in the words of the device in use.</summary>
        public string TrainingTip(float time)
        {
            bool touch = Device == PromptDevice.Touch, swipeOn = touch && SwipeScheme;
            switch ((int)(Mathf.Max(0f, time) / 7f) % 5)
            {
                case 0: return swipeOn ? "Swipe up, sideways or down on the pad for the power hands." : "Hold a punch to load it, then let go: POWER PUNCH.";
                case 1: return swipeOn ? "Start a block just before a punch lands: PARRY." : "Press " + Key("block") + " just before a punch lands: PARRY.";
                case 2: return touch ? "Flick SLIP left, right or down." : Device == PromptDevice.Gamepad ? "Flick the right stick to slip, down to pull back." : "Slip with Q and E. With S held you pull back.";
                case 3: return touch ? "Punches glowing gold? Counter now!" : "Hit back right after a parry or a slip: COUNTER.";
                default: return touch ? "Tap LEVEL to switch between head and body." : "Hold " + Key("level") + " to punch to the body.";
            }
        }

        // ------------------------------------------------------------ tests
        Rect InSafe(RectTransform rt)
        {
            var c = new Vector3[4]; rt.GetWorldCorners(c);
            Vector3 a = safe.InverseTransformPoint(c[0]), b = safe.InverseTransformPoint(c[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        /// <summary>The place the letters of a text take up, not the whole field it may use.</summary>
        Rect Words(Text t)
        {
            var field = InSafe(t.rectTransform); float s = field.width / Mathf.Max(1f, t.rectTransform.rect.width);
            float w = Mathf.Min(t.preferredWidth * s, field.width), h = t.fontSize * s * t.text.Split('\n').Length * 1.2f;
            string place = t.alignment.ToString();
            float x = place.EndsWith("Left") ? field.xMin : place.EndsWith("Right") ? field.xMax - w : field.center.x - w * .5f;
            float y = place.StartsWith("Upper") ? field.yMax - h : place.StartsWith("Lower") ? field.yMin : field.center.y - h * .5f;
            return new Rect(x, y, w, h);
        }

        /// <summary>CI: the parts of a screen that leave it or lie over each other: the fighters' bars and the clock in a fight, the panels, photos and
        /// buttons of fighter select, the buttons and the hint of the menu, and the two corners and the texts between them on the versus screen.</summary>
        public string DebugLayoutProblems()
        {
            Canvas.ForceUpdateCanvases();
            var bad = new StringBuilder();
            var parts = new System.Collections.Generic.List<(string name, Rect r)>();
            if (screen == "fight") { FitBars(); parts.Add(("red bars", InSafe(barGroup[0]))); parts.Add(("blue bars", InSafe(barGroup[1]))); parts.Add(("clock", InSafe(clockT.transform.parent as RectTransform))); }
            else if (screen == "select")
            {
                LayoutSelect();
                parts.Add(("red panel", InSafe(selPanel[0]))); parts.Add(("blue panel", InSafe(selPanel[1])));
                var at = InSafe(selTitle.rectTransform).center; var words = new Vector2(selTitle.preferredWidth, selTitle.fontSize); // capitals only
                parts.Add(("title", new Rect(at - words * .5f, words)));
                foreach (var (n, b) in new[] { ("BACK", backBtn), ("PICKING", sideBtn), ("RANDOM", randomBtn), ("ROUNDS", roundsBtn), ("CPU", cpuBtn), ("FIGHT", startBtn) })
                    if (b.rt.gameObject.activeSelf) parts.Add((n, InSafe(b.rt)));
                for (int i = 0; i < tiles.Count; i++) if (tiles[i].rt.gameObject.activeSelf) parts.Add(("photo " + (i + 1), InSafe(tiles[i].rt)));
                foreach (var (n, b) in new[] { ("YOUR FIGHTER", newTile), ("PAGE", moreTile) }) if (b != null && b.rt.gameObject.activeSelf) parts.Add((n, InSafe(b.rt)));
            }
            else if (screen == "main")
            {
                LayoutMain();
                for (int i = 0; i < mainItems.Length; i++) parts.Add((MainLabels[i], InSafe(mainItems[i].rt)));
                parts.Add(("hint", Words(mainHint)));
                if (feat.gameObject.activeSelf) parts.Add(("main event", InSafe(feat)));
                if (settingsPanel.activeSelf) parts.Add(("settings", InSafe((RectTransform)settingsPanel.transform)));
            }
            else if (screen == "vs")
            {
                LayoutVersus(1);
                parts.Add(("red corner", InSafe(vsLeft))); parts.Add(("blue corner", InSafe(vsRight)));
                parts.Add(("headline", Words(vsHeadline))); parts.Add(("VS", Words(vsWord))); parts.Add(("fight line", Words(vsEvent)));
                foreach (var p in vsPort) if (p.enabled && InSafe(p.rectTransform).yMax > safe.rect.yMax) bad.Append("a picture over the top edge; ");
            }
            Rect full = safe.rect;
            for (int i = 0; i < parts.Count; i++)
            {
                var r = parts[i].r;
                if (r.xMin < full.xMin - 1 || r.xMax > full.xMax + 1 || r.yMin < full.yMin - 1 || r.yMax > full.yMax + 1) bad.Append(parts[i].name).Append(" off screen; ");
                for (int k = i + 1; k < parts.Count; k++)
                {
                    var q = parts[k].r;
                    float ox = Mathf.Min(r.xMax, q.xMax) - Mathf.Max(r.xMin, q.xMin), oy = Mathf.Min(r.yMax, q.yMax) - Mathf.Max(r.yMin, q.yMin);
                    if (ox > 2f && oy > 2f) bad.Append(parts[i].name).Append(" over ").Append(parts[k].name).Append($" by {Mathf.Min(ox, oy):0}; ");
                }
            }
            return parts.Count == 0 ? "nothing to check on " + screen : bad.ToString();
        }

        /// <summary>The lines of a text, where its letters really are: after wrapping, in the units of the free part of the screen.</summary>
        void LettersOf(Text t, TextGenerator gen, System.Collections.Generic.List<Rect> lines)
        {
            lines.Clear();
            gen.PopulateWithErrors(t.text, t.GetGenerationSettings(t.rectTransform.rect.size), t.gameObject);
            float unit = 1f / t.pixelsPerUnit; var corners = gen.verts; var rows = gen.lines;
            for (int k = 0; k < rows.Count; k++)
            {
                int end = k + 1 < rows.Count ? rows[k + 1].startCharIdx : corners.Count / 4;
                Vector2 low = Vector2.one * 1e6f, high = Vector2.one * -1e6f;
                for (int c = rows[k].startCharIdx; c < end && c * 4 + 2 < corners.Count; c++)
                {
                    Vector2 a = corners[c * 4].position, b = corners[c * 4 + 2].position;
                    if (Mathf.Abs(a.x - b.x) < .01f) continue; // a space, or a part of a tag
                    low = Vector2.Min(low, Vector2.Min(a, b)); high = Vector2.Max(high, Vector2.Max(a, b));
                }
                if (high.x < low.x) continue;
                Vector3 p = safe.InverseTransformPoint(t.transform.TransformPoint(low * unit)), q = safe.InverseTransformPoint(t.transform.TransformPoint(high * unit));
                lines.Add(Rect.MinMaxRect(p.x, p.y, q.x, q.y));
            }
        }

        /// <summary>CI: words written over other words on the current screen, and words that stick out of their button.</summary>
        public string DebugTextProblems()
        {
            Canvas.ForceUpdateCanvases();
            var bad = new StringBuilder(); var gen = new TextGenerator(); var lines = new System.Collections.Generic.List<Rect>();
            var all = new System.Collections.Generic.List<(Text t, Rect r)>();
            string Says(Text t) { string s = t.text.Replace('\n', ' '); return "'" + (s.Length > 26 ? s.Substring(0, 26) + "..." : s) + "'"; }
            bool Seen(Text t) => t.isActiveAndEnabled && t.text.Length > 0 && t.color.a * t.canvasRenderer.GetInheritedAlpha() > .1f;
            foreach (var t in canvasGo.GetComponentsInChildren<Text>())
            {
                if (!Seen(t)) continue;
                LettersOf(t, gen, lines);
                foreach (var r in lines) all.Add((t, r));
            }
            bool OnPlate(Text t) => cToastRt != null && t.transform.IsChildOf(cToastRt); // a message of the career lies on a plate of its own, over whatever is there
            for (int i = 0; i < all.Count; i++)
                for (int k = i + 1; k < all.Count; k++)
                {
                    if (all[i].t == all[k].t || OnPlate(all[i].t) != OnPlate(all[k].t)) continue;
                    Rect r = all[i].r, q = all[k].r;
                    float ox = Mathf.Min(r.xMax, q.xMax) - Mathf.Max(r.xMin, q.xMin), oy = Mathf.Min(r.yMax, q.yMax) - Mathf.Max(r.yMin, q.yMin);
                    if (ox > 3f && oy > .25f * Mathf.Min(r.height, q.height)) bad.Append(Says(all[i].t)).Append(" over ").Append(Says(all[k].t)).Append($" by {ox:0} x {oy:0}; ");
                }
            foreach (var b in menuButtons)
            {
                if (b.label == null || !b.rt.gameObject.activeInHierarchy || !Seen(b.label)) continue;
                var place = InSafe(b.rt);
                LettersOf(b.label, gen, lines);
                foreach (var r in lines) if (r.xMin < place.xMin - 1f || r.xMax > place.xMax + 1f) { bad.Append(Says(b.label)).Append($" wider than its button by {r.width - place.width:0}; "); break; }
            }
            return bad.ToString();
        }

        /// <summary>CI: where the words of the callout (KNOCKDOWN!, END OF ROUND 1) stand in the picture, 0..1; empty while there is none to see.</summary>
        public Rect DebugCallout
        {
            get
            {
                if (!calloutT.isActiveAndEnabled || calloutT.text.Length == 0 || calloutT.color.a * calloutT.canvasRenderer.GetInheritedAlpha() < .05f) return default;
                Canvas.ForceUpdateCanvases();
                var lines = new System.Collections.Generic.List<Rect>(); LettersOf(calloutT, new TextGenerator(), lines);
                if (lines.Count == 0) return default;
                var all = (RectTransform)canvasGo.transform; Rect r = all.rect;
                Vector3 a = all.InverseTransformPoint(safe.TransformPoint(lines[0].min)), b = all.InverseTransformPoint(safe.TransformPoint(lines[0].max));
                return Rect.MinMaxRect((a.x - r.xMin) / r.width, (a.y - r.yMin) / r.height, (b.x - r.xMin) / r.width, (b.y - r.yMin) / r.height);
            }
        }

        /// <summary>CI: parts of the pause screen that leave the screen or touch each other, and help text that does not fit.</summary>
        public string DebugPauseProblems()
        {
            Canvas.ForceUpdateCanvases();
            LayoutPause();
            var bad = new StringBuilder();
            Rect full = safe.rect, panel = InSafe(pausePanel);
            void Inside(string name, Rect r) { if (r.xMin < full.xMin - 1 || r.xMax > full.xMax + 1 || r.yMin < full.yMin - 1 || r.yMax > full.yMax + 1) bad.Append(name).Append(" off screen; "); }
            Inside("help", panel);
            Rect last = default;
            foreach (var b in new[] { pauseBtns[0], pauseBtns[1], pauseBtns[2], pPhoto, pQuality, pSound, pControls, pLayout })
            {
                if (!b.rt.gameObject.activeSelf) continue;
                var r = InSafe(b.rt);
                Inside(b.label.text, r);
                if (r.Overlaps(panel)) bad.Append(b.label.text).Append(" under the help; ");
                if (last.width > 0 && r.Overlaps(last)) bad.Append(b.label.text).Append(" overlaps; ");
                last = r;
            }
            var gen = new TextGenerator();
            var set = pauseHelp.GetGenerationSettings(pauseHelp.rectTransform.rect.size);
            gen.Populate(pauseHelp.text, set);
            // characterCountVisible leaves out what did not fit; the generator counts tags as characters too
            if (gen.characterCountVisible < pauseHelp.text.Length - 2) bad.Append($"help cut off ({gen.characterCountVisible} of {pauseHelp.text.Length}); ");
            return bad.ToString();
        }
    }
}
