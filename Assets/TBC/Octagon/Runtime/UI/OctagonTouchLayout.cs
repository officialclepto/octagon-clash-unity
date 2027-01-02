using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    [Serializable]
    public sealed class TouchButtonPos
    {
        public string id = "";
        public float x, y, size;
        public bool left; // Build 007: anchored on the stick's side (x from the left edge) instead of the strike side
    }

    /// <summary>Saved touch layout (PlayerPrefs "octagon.touch"). Positions are canvas units from the bottom-right corner of the
    /// safe area for a right-handed player; left-handed mirrors them to the bottom-left at runtime.</summary>
    [Serializable]
    public sealed class TouchLayoutData
    {
        public int version = OctagonHud.CurrentTouchLayoutVersion;
        public string scheme = "wheel";                // "wheel" (Build 007 default), "buttons" (pro arc), "swipe", "diamond"
        public float scale = 1f, opacity = 1f;
        public bool lefty, grid;
        public List<TouchButtonPos> buttons = new List<TouchButtonPos>();
        public List<TouchButtonPos> swipe = new List<TouchButtonPos>();
        public List<TouchButtonPos> wheel = new List<TouchButtonPos>();
        public List<TouchButtonPos> diamond = new List<TouchButtonPos>();
    }

    /// <summary>
    /// Touch controls: two schemes (BUTTONS: every strike on its own button; SWIPE: tap / swipe / hold gestures for punches and
    /// block, buttons for kicks, grappling, slips and the level modifier), plus a layout editor (drag to move, size, opacity,
    /// left-handed mirror, reset). Every press gives a haptic tick.
    /// </summary>
    public sealed partial class OctagonHud
    {
        public static readonly string[] TouchIds = { "block", "jab", "cross", "hook", "upper", "kick", "low", "grab", "slip", "level" };
        /// <summary>2 (Build 006): the button scheme moved to two arcs round BLOCK. 3 (Build 007): the Strike Wheel is the default;
        /// older saves switch to it once (size, opacity and hand kept, their own edits stay in the other presets).</summary>
        public const int CurrentTouchLayoutVersion = 3;
        public static readonly string[] Schemes = { "wheel", "buttons", "swipe", "diamond" };
        public static string SchemeName(string id) => id == "wheel" ? "STRIKE WHEEL" : id == "swipe" ? "SWIPE PAD" : id == "diamond" ? "DIAMOND" : "PRO ARC";
        // Build 007 Strike Wheel: JAB in the middle of a radial pad under the resting thumb, CROSS above, HOOK toward the screen
        // centre, UPPER below; BLOCK is the big button in the corner with SLIP right above it, so both defences sit under the
        // thumb's pivot. Kicks and the grab ring the outside. LEVEL moves to the stick side (left thumb), as a tap toggle.
        static readonly Vector3[] WheelDefault =
        {
            new Vector3(-105, 110, 144), new Vector3(-245, 205, 124), new Vector3(-245, 330, 104), new Vector3(-372, 205, 104), new Vector3(-245, 80, 100),
            new Vector3(-420, 340, 100), new Vector3(-495, 215, 96), new Vector3(-140, 405, 96), new Vector3(-100, 262, 92), new Vector3(125, 330, 96),
        };
        // Diamond: the four punches as a console face-button diamond (jab west, cross north, uppercut east, hook south)
        static readonly Vector3[] DiamondDefault =
        {
            new Vector3(-95, 85, 120), new Vector3(-362, 220, 106), new Vector3(-250, 332, 106), new Vector3(-250, 108, 100), new Vector3(-138, 220, 100),
            new Vector3(-480, 300, 96), new Vector3(-470, 160, 92), new Vector3(-180, 450, 94), new Vector3(-90, 330, 90), new Vector3(125, 330, 96),
        };
        static readonly bool[] LevelOnStickSide = { false, false, false, false, false, false, false, false, false, true };
        // x, y (canvas units from the bottom-right of the safe area), size. Build 006: punches on an inner arc 185 units round
        // BLOCK (jab nearest the thumb's rest), kicks, slip and grab on an outer arc at 320, the level modifier beyond the slip.
        static readonly Vector3[] ButtonsDefault =
        {
            new Vector3(-125, 125, 150), new Vector3(-307, 93, 112), new Vector3(-288, 212, 112), new Vector3(-200, 294, 104), new Vector3(-80, 305, 104),
            new Vector3(-434, 208, 104), new Vector3(-370, 331, 104), new Vector3(-255, 417, 100), new Vector3(-440, 69, 92), new Vector3(-573, 86, 98),
        };
        // swipe scheme: punches and block are gestures, the other buttons arc around the gesture pad
        static readonly Vector3[] SwipeDefault =
        {
            new Vector3(-125, 125, 150), new Vector3(-305, 110, 112), new Vector3(-285, 240, 112), new Vector3(-195, 340, 104), new Vector3(-70, 300, 104),
            new Vector3(-500, 330, 94), new Vector3(-390, 440, 86), new Vector3(-235, 470, 90), new Vector3(-560, 80, 86), new Vector3(-560, 200, 94),
        };
        static readonly bool[] SwipeVisible = { false, false, false, false, false, true, true, true, true, true };
        const string TouchPrefsKey = "octagon.touch";

        Btn[] touchBtns;
        TouchLayoutData layout;
        CanvasGroup touchGroup;
        readonly SwipeRecognizer swipe = new SwipeRecognizer();
        int swipePointer = int.MinValue;
        RectTransform swipePad, swipeFx;
        Text swipePadT, swipeFxT;
        Image swipeFxRing;
        float swipeFxAge = 9, swipeHintAge;
        // layout editor
        GameObject layoutRoot;
        Btn lLefty;
        Text lInfo;
        Image editRing;
        int editIdx = -1, dragPointer = int.MinValue;
        Vector2 dragLast;

        public bool SwipeScheme => layout != null && layout.scheme == "swipe";
        public bool LeftHanded => layout != null && layout.lefty;
        public TouchLayoutData Layout => layout;
        public string SchemeLabel => layout == null ? "STRIKE WHEEL" : SchemeName(layout.scheme);
        public string SchemeId => layout != null ? layout.scheme : "wheel";
        // Build 018: the grip battle: -1 = AUTO (the one that goes with the layout), else a SubStyle
        const string SubStyleKey = "octagon.substyle";
        // (the tests in batch mode play the needle, as they always have, unless one of them picks a battle)
        public int SubStylePick => Mathf.Clamp(PlayerPrefs.GetInt(SubStyleKey, Application.isBatchMode ? 0 : -1), -1, 3);
        public SubStyle PlayerSubStyle => SubStylePick >= 0 ? (SubStyle)SubStylePick : FightSim.DefaultSubStyle(SchemeId);
        public string SubStyleLabel => "SUBMIT: " + (SubStylePick < 0 ? "AUTO · " : "") + FightSim.SubStyleName(PlayerSubStyle);
        public void NextSubStyle() { PlayerPrefs.SetInt(SubStyleKey, SubStylePick >= 3 ? -1 : SubStylePick + 1); PlayerPrefs.Save(); }
        RectTransform wheelPad;
        readonly Btn[] lPreset = new Btn[4];
        Btn lGrid, lHaptics;
        string editSnapshot;
        Vector2 dragRaw;
        int pinchA = int.MinValue, pinchB = int.MinValue;
        float pinchDist0, pinchSize0;
        public int EditIndex => editIdx;

        void BuildTouchLayout()
        {
            touchBtns = new[] { bBlock, bJab, bCross, bHook, bUpper, bKick, bLow, bGrab, bSlip, bLevel };
            touchGroup = touchRoot.AddComponent<CanvasGroup>();
            touchGroup.blocksRaycasts = false; touchGroup.interactable = false;

            // Strike Wheel backdrop: smoked glass with a thin rim that ties the four punches into one pad
            MakeWheelArt();
            wheelPad = Anchored(touchRoot.transform, "Strike wheel", new Vector2(1, 0), new Vector2(-245, 205), new Vector2(400, 400));
            var wheelDisc = Img(wheelPad, "Glass", new Color(.02f, .03f, .05f, 1f), wheelGlass); Stretch(wheelDisc.rectTransform, 0, 0, 0, 0);
            wheelRim = Img(wheelPad, "Rim", WheelRed, wheelArcs); Stretch(wheelRim.rectTransform, 0, 0, 0, 0);
            wheelDisc.raycastTarget = wheelRim.raycastTarget = false;
            wheelPad.SetAsFirstSibling();

            // gesture pad (swipe scheme): a faint target with a short how-to that fades after the first seconds
            swipePad = Anchored(touchRoot.transform, "Swipe pad", new Vector2(1, 0), new Vector2(-225, 185), new Vector2(400, 330));
            var padImg = Img(swipePad, "Pad", new Color(0, 0, 0, .24f), rounded); Stretch(padImg.rectTransform, 0, 0, 0, 0);
            var padRim = Img(swipePad, "Rim", new Color(1f, .58f, .18f, .25f), rounded); Stretch(padRim.rectTransform, -2, -2, -2, -2);
            padRim.type = Image.Type.Sliced; padRim.fillCenter = false;
            swipePadT = Label(swipePad, "TAP  JAB\nSWIPE UP  CROSS\nSWIPE SIDE  HOOK\nSWIPE DOWN  UPPERCUT\nHOLD  BLOCK", 19, TextAnchor.MiddleCenter, new Color(1, 1, 1, .9f), FontStyle.Normal);
            swipePadT.font = display; swipePadT.lineSpacing = 1.15f;
            var padShadow = swipePadT.gameObject.AddComponent<Shadow>(); padShadow.effectColor = new Color(0, 0, 0, .85f); padShadow.effectDistance = new Vector2(1.5f, -1.5f);
            Stretch(swipePadT.rectTransform, 8, 8, 8, 8);
            swipeFx = Anchored(touchRoot.transform, "Swipe fx", new Vector2(0, 0), Vector2.zero, new Vector2(150, 150));
            swipeFxRing = Img(swipeFx, "Ring", new Color(1f, .7f, .3f, 0), circle); Stretch(swipeFxRing.rectTransform, 0, 0, 0, 0);
            swipeFxT = Label(swipeFx, "", 30, TextAnchor.MiddleCenter, Color.white, FontStyle.Normal); swipeFxT.font = display;
            Stretch(swipeFxT.rectTransform, -100, 0, -100, 0);
            swipeFx.gameObject.SetActive(false);

            // layout editor overlay
            layoutRoot = R(safe, "Touch layout editor", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            // Build 007 customizer: presets, size and opacity, left-handed, grid snap, haptics; reset, cancel, save
            var panel = Anchored(layoutRoot.transform, "Panel", new Vector2(.5f, 1), new Vector2(-40, -112), new Vector2(940, 214));
            var pg = Img(panel, "Glass", new Color(.012f, .016f, .03f, .9f), rounded); Stretch(pg.rectTransform, 0, 0, 0, 0);
            var pt = Big(panel, "TOUCH LAYOUT", 28, TextAnchor.UpperLeft, Color.white); Stretch(pt.rectTransform, 18, 6, 18, 0);
            lInfo = Label(panel, "", 14, TextAnchor.UpperRight, new Color(.85f, .9f, 1f), FontStyle.Normal); Stretch(lInfo.rectTransform, 250, 8, 18, 0);
            Btn E(string label, float x, float y, float w, Action a)
            {
                var b = MakeButton(panel, label, new Vector2(.5f, 1), new Vector2(x, y), new Vector2(w, 42), false, false, 17, menuButtons);
                b.click = () => { a(); RefreshLayoutEditor(); };
                return b;
            }
            for (int k = 0; k < Schemes.Length; k++)
            {
                string id = Schemes[k];
                lPreset[k] = E(SchemeName(id), -345 + k * 196, -66, 186, () => SetScheme(id));
            }
            E("SIZE -", -385, -116, 104, () => Resize(-.1f));
            E("SIZE +", -275, -116, 104, () => Resize(.1f));
            E("OPACITY -", -152, -116, 130, () => { layout.opacity = Mathf.Clamp(layout.opacity - .1f, .3f, 1f); ApplyTouchLayout(); });
            E("OPACITY +", -14, -116, 130, () => { layout.opacity = Mathf.Clamp(layout.opacity + .1f, .3f, 1f); ApplyTouchLayout(); });
            lGrid = E("GRID SNAP", 132, -116, 150, () => { layout.grid = !layout.grid; });
            lHaptics = E("HAPTICS", 298, -116, 170, () => { Haptics.Level = Haptics.Level > 0 ? 0 : 2; PlayerPrefs.SetInt("octagon.haptics", Haptics.Level); Haptics.Play(HapticKind.Medium); });
            lLefty = E("LEFT-HANDED", -340, -166, 200, () => { layout.lefty = !layout.lefty; ApplyTouchLayout(); });
            E("RESET TO DEFAULT", -120, -166, 228, ResetTouchLayout);
            E("CANCEL", 70, -166, 140, CancelTouchLayout);
            var done = MakeButton(panel, "SAVE & DONE", new Vector2(.5f, 1), new Vector2(285, -166), new Vector2(250, 42), false, false, 19, menuButtons);
            done.idle = new Color(.62f, .08f, .12f, .95f); done.bg.color = done.idle;
            done.click = () => { SaveTouchLayout(); OnAction?.Invoke("layout-done"); };
            editRing = Img(touchRoot.transform, "Edit ring", BroadcastGold, MakeRingSprite());
            editRing.gameObject.SetActive(false);
            layoutRoot.SetActive(false);

            layout = LoadTouchLayout();
            ApplyTouchLayout();
        }

        Sprite MakeRingSprite() => ringSprite != null ? ringSprite : circle;

        static readonly Color WheelRed = new Color(1f, .34f, .27f, 1f);
        Image wheelRim;
        Sprite wheelGlass, wheelArcs;

        /// <summary>The wheel's glass, clearest in the middle, and its rim: a thin line in four arcs, one for each punch direction,
        /// with a soft glow on its inside.</summary>
        void MakeWheelArt()
        {
            if (wheelGlass != null && wheelArcs != null) return;
            const int G = 256, A = 512;
            const float Edge = .955f;
            wheelGlass = Draw("HUD wheel glass", G, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y) / (G * .5f);
                return new Color(1, 1, 1, (.12f + .26f * CombatGeometry.Smooth((d - .30f) / .62f)) * Mathf.Clamp01((Edge - d) / .012f + .5f));
            });
            wheelArcs = Draw("HUD wheel rim", A, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y) / (A * .5f);
                if (d < Edge - .13f || d > Edge + .035f) return new Color(1, 1, 1, 0);
                float turn = Mathf.Repeat(Mathf.Atan2(y, x) * Mathf.Rad2Deg - 45f, 90f), gap = Mathf.Min(turn, 90f - turn); // degrees to the nearest diagonal
                float line = Mathf.Clamp01((.0062f - Mathf.Abs(d - Edge)) / .004f + .5f) * CombatGeometry.Smooth((gap - 4.5f) / 1.6f);
                float glow = d < Edge ? 1f - (Edge - d) / .13f : 1f - (d - Edge) / .035f;
                return new Color(1, 1, 1, Mathf.Clamp01(line * .85f + glow * glow * (d < Edge ? .24f : .16f)));
            });
        }

        static Vector3[] DefaultsFor(string scheme) => scheme == "wheel" ? WheelDefault : scheme == "swipe" ? SwipeDefault : scheme == "diamond" ? DiamondDefault : ButtonsDefault;
        static bool LeftFor(string scheme, int i) => (scheme == "wheel" || scheme == "diamond") && LevelOnStickSide[i];

        static List<TouchButtonPos> DefaultList(string scheme)
        {
            var def = DefaultsFor(scheme);
            var list = new List<TouchButtonPos>();
            for (int i = 0; i < TouchIds.Length; i++)
                list.Add(new TouchButtonPos { id = TouchIds[i], x = def[i].x, y = def[i].y, size = def[i].z, left = LeftFor(scheme, i) });
            return list;
        }

        static TouchLayoutData DefaultLayout()
        {
            return new TouchLayoutData
            {
                buttons = DefaultList("buttons"), swipe = DefaultList("swipe"), wheel = DefaultList("wheel"), diamond = DefaultList("diamond"),
            };
        }

        List<TouchButtonPos> ListFor(string scheme) => scheme == "wheel" ? layout.wheel : scheme == "swipe" ? layout.swipe : scheme == "diamond" ? layout.diamond : layout.buttons;

        static TouchLayoutData LoadTouchLayout()
        {
            var json = PlayerPrefs.GetString(TouchPrefsKey, "");
            TouchLayoutData d = null;
            if (!string.IsNullOrEmpty(json)) { try { d = JsonUtility.FromJson<TouchLayoutData>(json); } catch (Exception) { d = null; } }
            var def = DefaultLayout();
            if (d == null) return def;
            d.buttons ??= new List<TouchButtonPos>(); d.swipe ??= new List<TouchButtonPos>();
            d.wheel ??= new List<TouchButtonPos>(); d.diamond ??= new List<TouchButtonPos>();
            if (d.version < 2) d.buttons = def.buttons;                                     // Build 006 arcs
            if (d.version < 3) { d.scheme = "wheel"; d.wheel = def.wheel; d.diamond = def.diamond; } // Build 007: start on the Strike Wheel once
            d.version = CurrentTouchLayoutVersion;
            // fill in buttons missing from an older save
            foreach (var list in new[] { (d.buttons, def.buttons), (d.swipe, def.swipe), (d.wheel, def.wheel), (d.diamond, def.diamond) })
                foreach (var e in list.Item2) if (list.Item1.Find(x => x.id == e.id) == null) list.Item1.Add(e);
            if (System.Array.IndexOf(Schemes, d.scheme) < 0) d.scheme = "wheel";
            d.scale = Mathf.Clamp(d.scale, .6f, 1.6f); d.opacity = Mathf.Clamp(d.opacity, .3f, 1f);
            return d;
        }

        public void SaveTouchLayout()
        {
            if (layout == null) return;
            PlayerPrefs.SetString(TouchPrefsKey, JsonUtility.ToJson(layout));
            PlayerPrefs.Save();
        }

        List<TouchButtonPos> SchemeList => ListFor(layout.scheme);

        public void SetScheme(string scheme)
        {
            layout.scheme = System.Array.IndexOf(Schemes, scheme) >= 0 ? scheme : "wheel";
            editIdx = -1;
            ApplyTouchLayout();
            SaveTouchLayout();
        }

        /// <summary>The CONTROLS button in the settings and the pause menu: the next of the four layouts.</summary>
        public void NextScheme() => SetScheme(Schemes[(System.Array.IndexOf(Schemes, SchemeId) + 1) % Schemes.Length]);

        /// <summary>RESET TO DEFAULT: the current preset back to its factory positions, size and opacity (other presets keep their edits).</summary>
        public void ResetTouchLayout()
        {
            if (layout == null) { layout = DefaultLayout(); ApplyTouchLayout(); return; }
            var fresh = DefaultList(layout.scheme);
            switch (layout.scheme)
            {
                case "wheel": layout.wheel = fresh; break;
                case "swipe": layout.swipe = fresh; break;
                case "diamond": layout.diamond = fresh; break;
                default: layout.buttons = fresh; break;
            }
            layout.scale = 1f; layout.opacity = 1f;
            editIdx = -1;
            ApplyTouchLayout();
        }

        /// <summary>CANCEL: back to the layout as it was when the editor opened.</summary>
        public void CancelTouchLayout()
        {
            if (!string.IsNullOrEmpty(editSnapshot))
            {
                try { var d = JsonUtility.FromJson<TouchLayoutData>(editSnapshot); if (d != null) layout = d; } catch (Exception) { }
            }
            editIdx = -1;
            ApplyTouchLayout();
            SaveTouchLayout();
            OnAction?.Invoke("layout-done");
        }

        void Resize(float d)
        {
            if (editIdx >= 0)
            {
                var e = SchemeList.Find(x => x.id == TouchIds[editIdx]);
                if (e != null) e.size = Mathf.Clamp(e.size * (1f + d), 60f, 220f);
            }
            else layout.scale = Mathf.Clamp(layout.scale + d, .6f, 1.6f);
            ApplyTouchLayout();
        }

        void SetSize(float size)
        {
            if (editIdx >= 0)
            {
                var e = SchemeList.Find(x => x.id == TouchIds[editIdx]);
                if (e != null) e.size = Mathf.Clamp(size, 60f, 220f);
            }
            else layout.scale = Mathf.Clamp(size, .6f, 1.6f);
            ApplyTouchLayout();
        }

        /// <summary>Positions, sizes, visibility and opacity of the touch buttons from the saved layout.</summary>
        public void ApplyTouchLayout()
        {
            if (touchBtns == null || layout == null) return;
            bool swipeOn = SwipeScheme, lefty = layout.lefty;
            var list = SchemeList;
            Vector2 anchor = lefty ? new Vector2(0, 0) : new Vector2(1, 0);
            var defs = DefaultsFor(layout.scheme);
            for (int i = 0; i < touchBtns.Length; i++)
            {
                var b = touchBtns[i];
                var e = list.Find(x => x.id == TouchIds[i]);
                Vector3 def = defs[i];
                bool onLeft = e != null ? e.left : LeftFor(layout.scheme, i);
                float x = e != null ? e.x : def.x, y = e != null ? e.y : def.y, size = (e != null ? e.size : def.z) * layout.scale;
                b.rt.anchorMin = b.rt.anchorMax = onLeft == lefty ? new Vector2(1, 0) : new Vector2(0, 0);
                b.rt.anchoredPosition = new Vector2(lefty ? -x : x, y);
                b.rt.sizeDelta = new Vector2(size, size);
                bool vis = !swipeOn || SwipeVisible[i];
                b.visible = vis;
                b.rt.gameObject.SetActive(vis);
                b.held = b.wasHeld = false; b.pointer = int.MinValue;
            }
            // the wheel backdrop sits under JAB and reaches past the other three punches
            bool wheelOn = layout.scheme == "wheel";
            wheelPad.gameObject.SetActive(wheelOn);
            if (wheelOn)
            {
                var jab = touchBtns[1].rt;
                float r = 0;
                for (int k = 2; k <= 4; k++) r = Mathf.Max(r, Vector2.Distance(touchBtns[k].rt.anchoredPosition, jab.anchoredPosition) + touchBtns[k].rt.sizeDelta.x * .5f);
                wheelPad.anchorMin = wheelPad.anchorMax = jab.anchorMin;
                wheelPad.anchoredPosition = jab.anchoredPosition;
                wheelPad.sizeDelta = Vector2.one * (2f * r + 34f); // the rim runs just outside the punches
            }
            swipePad.gameObject.SetActive(swipeOn);
            swipePad.anchorMin = swipePad.anchorMax = anchor;
            swipePad.anchoredPosition = new Vector2(lefty ? 225 : -225, 185);
            stickBase.anchorMin = stickBase.anchorMax = lefty ? new Vector2(1, 0) : new Vector2(0, 0);
            stickBase.anchoredPosition = new Vector2(lefty ? -150 : 150, 150);
            touchGroup.alpha = layout.opacity;
            swipe.Cancel(); swipePointer = int.MinValue;
            if (editRing != null) editRing.gameObject.SetActive(false);
            promptKey = -1; // the help line finds its place beside the new layout
        }

        void ShowTouchLayoutEditor(string s)
        {
            if (layoutRoot == null) return;
            bool on = s == "layout";
            layoutRoot.SetActive(on);
            editIdx = -1; dragPointer = int.MinValue;
            if (on) { editSnapshot = JsonUtility.ToJson(layout); touchGroup.alpha = Mathf.Max(layout.opacity, .5f); RefreshLayoutEditor(); swipePadT.color = new Color(1, 1, 1, .9f); }
            else { touchGroup.alpha = layout.opacity; editRing.gameObject.SetActive(false); }
            swipeHintAge = 0;
        }

        void RefreshLayoutEditor()
        {
            if (lInfo == null) return;
            for (int k = 0; k < lPreset.Length; k++)
            {
                if (lPreset[k] == null) continue;
                bool cur = Schemes[k] == layout.scheme;
                lPreset[k].idle = cur ? new Color(.85f, .55f, .12f, .95f) : new Color(.10f, .12f, .16f, .85f);
                lPreset[k].bg.color = lPreset[k].idle;
            }
            lLefty.label.text = layout.lefty ? "LEFT-HANDED: ON" : "LEFT-HANDED: OFF";
            if (lGrid != null) lGrid.label.text = layout.grid ? "GRID SNAP: ON" : "GRID SNAP: OFF";
            if (lHaptics != null) lHaptics.label.text = Haptics.Level > 0 ? "HAPTICS: ON" : "HAPTICS: OFF";
            string sel = editIdx >= 0 ? TouchIds[editIdx].ToUpperInvariant() : "ALL";
            float size = editIdx >= 0 ? (SchemeList.Find(x => x.id == TouchIds[editIdx])?.size ?? 100) / Mathf.Max(1f, DefaultsFor(layout.scheme)[editIdx].z) : layout.scale;
            string state = dragPointer != int.MinValue ? " · DRAGGING" : pinchA != int.MinValue ? " · PINCHING" : "";
            lInfo.text = "DRAG TO MOVE · PINCH TO RESIZE · TAP TO SELECT\n" + sel + " · SIZE " + Mathf.RoundToInt(size * 100) + "% · OPACITY " + Mathf.RoundToInt(layout.opacity * 100) + "%" + state + " · STICK: FLOATING";
            if (editIdx >= 0 && touchBtns[editIdx].visible)
            {
                editRing.gameObject.SetActive(true);
                var rt = editRing.rectTransform; var b = touchBtns[editIdx].rt;
                rt.anchorMin = rt.anchorMax = b.anchorMin; rt.pivot = new Vector2(.5f, .5f);
                rt.anchoredPosition = b.anchoredPosition; rt.sizeDelta = b.sizeDelta + new Vector2(18, 18);
            }
            else editRing.gameObject.SetActive(false);
        }

        /// <summary>Moves a button by a canvas-unit delta in screen direction (mirrored storage for left-handed).</summary>
        public void MoveTouchButton(int idx, Vector2 delta)
        {
            if (idx < 0 || idx >= touchBtns.Length) return;
            var e = SchemeList.Find(x => x.id == TouchIds[idx]);
            if (e == null) return;
            float w = Mathf.Max(300f, safe.rect.width), h = Mathf.Max(300f, safe.rect.height), half = e.size * layout.scale * .5f;
            if (dragPointer == int.MinValue) dragRaw = new Vector2(e.x, e.y); // a direct call (tests) moves from where it is
            dragRaw += new Vector2(layout.lefty ? -delta.x : delta.x, delta.y);
            float gx = layout.grid ? Mathf.Round(dragRaw.x / 20f) * 20f : dragRaw.x, gy = layout.grid ? Mathf.Round(dragRaw.y / 20f) * 20f : dragRaw.y;
            e.x = e.left ? Mathf.Clamp(gx, half, w - half) : Mathf.Clamp(gx, -w + half, -half);
            e.y = Mathf.Clamp(gy, half, h - half);
            var b = touchBtns[idx];
            b.rt.anchoredPosition = new Vector2(layout.lefty ? -e.x : e.x, e.y);
            RefreshLayoutEditor();
        }

        // CI hooks
        int TouchIndex(string id) => Array.IndexOf(TouchIds, id);
        public bool TouchVisible(string id) { int i = TouchIndex(id); return i >= 0 && touchBtns[i].visible && touchBtns[i].rt.gameObject.activeSelf; }
        public Vector2 TouchPosition(string id) { int i = TouchIndex(id); return i >= 0 ? touchBtns[i].rt.anchoredPosition : Vector2.zero; }
        public Vector2 TouchAnchor(string id) { int i = TouchIndex(id); return i >= 0 ? touchBtns[i].rt.anchorMin : Vector2.zero; }
        public float TouchSize(string id) { int i = TouchIndex(id); return i >= 0 ? touchBtns[i].rt.sizeDelta.x : 0f; }
        public Vector2 StickHome => stickBase.anchoredPosition;
        /// <summary>CI: a touch button's (or the walkout's SKIP button's) centre and radius in screen pixels; false when it isn't on screen.</summary>
        public bool DebugButton(string id, out Vector2 centre, out float radius)
        {
            centre = Vector2.zero; radius = 0;
            int i = TouchIndex(id);
            var b = id == "skip" ? skipBtn : i >= 0 ? touchBtns[i] : null;
            if (b == null || !b.visible || !b.rt.gameObject.activeInHierarchy) return false;
            var c = new Vector3[4]; b.rt.GetWorldCorners(c);
            centre = (c[0] + c[2]) * .5f; radius = (c[2].x - c[0].x) * .5f;
            return true;
        }
        public float DebugCanvasScale => CanvasScale;
        public bool SwipePadVisible => swipePad != null && swipePad.gameObject.activeSelf;
        /// <summary>CI: the swipe pad a moment later: its middle on the screen, and how well its how-to and the name of the last punch can be seen.</summary>
        public (Vector2 at, float howTo, float punch) DebugSwipePad(float dt = 0)
        {
            UpdateSwipeVisuals(dt);
            return (RectTransformUtility.WorldToScreenPoint(null, swipePad.TransformPoint(swipePad.rect.center)), swipePadT.color.a, swipeFx.gameObject.activeSelf ? swipeFxT.color.a : 0f);
        }
        public bool LayoutEditorVisible => layoutRoot != null && layoutRoot.activeSelf;
        public TouchState DebugApplyGesture(Gesture g)
        {
            var t = new TouchState();
            ApplyGesture(g, ref t, new Vector2(UnityEngine.Screen.width * .7f, UnityEngine.Screen.height * .4f));
            return t;
        }
        public void DebugSetLefty(bool on) { layout.lefty = on; ApplyTouchLayout(); }
        public void DebugSetButtonScale(float scale) { layout.scale = Mathf.Clamp(scale, .6f, 1.6f); ApplyTouchLayout(); } // Build 012
        public bool WheelPadVisible => wheelPad != null && wheelPad.gameObject.activeSelf;
        public void DebugReloadTouchLayout() { layout = LoadTouchLayout(); ApplyTouchLayout(); }

        /// <summary>CI: the touch buttons and pads that the help line runs into, from where they really are on the screen.</summary>
        public string DebugHelpProblems()
        {
            Canvas.ForceUpdateCanvases();
            Rect line = InSafe(promptBack.rectTransform), full = safe.rect;
            string bad = promptBack.gameObject.activeInHierarchy ? "" : "no line; ";
            if (line.xMin < full.xMin || line.xMax > full.xMax) bad += "off screen; ";
            void Hits(string name, RectTransform rt, bool round)
            {
                if (rt == null || !rt.gameObject.activeInHierarchy) return;
                var r = InSafe(rt);
                var near = new Vector2(Mathf.Clamp(r.center.x, line.xMin, line.xMax), Mathf.Clamp(r.center.y, line.yMin, line.yMax));
                if (round ? Vector2.Distance(near, r.center) < r.width * .5f : r.Overlaps(line)) bad += name + "; ";
            }
            for (int i = 0; i < touchBtns.Length; i++) Hits(TouchIds[i], touchBtns[i].rt, true);
            Hits("punch pad", wheelPad, true); Hits("swipe pad", swipePad, false);
            return bad;
        }

        /// <summary>CI: buttons of the current preset that overlap each other or the stick's home, or leave the safe area, on phones with a
        /// notch (safe area 1462 x 719 canvas units) or a Dynamic Island (1419 x 719), on a 16:9 phone (1351 x 760) and on a 4:3 tablet (1013 x 760).</summary>
        public List<string> DebugTouchOverlaps()
        {
            var issues = new List<string>();
            foreach (var (dev, w, h) in new[] { ("phone", 1462f, 719f), ("island phone", 1419f, 719f), ("16:9 phone", 1351f, 760f), ("tablet", 1013f, 760f) })
            {
                var circles = new List<(string id, Vector2 c, float r)>();
                for (int i = 0; i < touchBtns.Length; i++)
                {
                    var b = touchBtns[i];
                    if (!b.visible) continue;
                    var ap = b.rt.anchoredPosition;
                    float x = b.rt.anchorMin.x > .5f ? w + ap.x : ap.x;
                    circles.Add((TouchIds[i], new Vector2(x, ap.y), b.rt.sizeDelta.x * .5f));
                }
                float sx = stickBase.anchorMin.x > .5f ? w - 150f : 150f;
                circles.Add(("stick", new Vector2(sx, 150f), 95f));
                foreach (var c in circles)
                    if (c.id != "stick" && (c.c.x - c.r < -1f || c.c.x + c.r > w + 1f || c.c.y - c.r < -1f || c.c.y + c.r > h * .86f))
                        issues.Add($"{dev}: {c.id} off screen at {c.c}");
                for (int i = 0; i < circles.Count; i++)
                    for (int j = i + 1; j < circles.Count; j++)
                    {
                        float gap = Vector2.Distance(circles[i].c, circles[j].c) - circles[i].r - circles[j].r;
                        if (gap < 2f) issues.Add($"{dev}: {circles[i].id} overlaps {circles[j].id} ({gap:0} units)");
                    }
            }
            return issues;
        }

        /// <summary>CI / editor: select a button for SIZE changes.</summary>
        public void SelectTouchButton(int idx) { editIdx = idx; RefreshLayoutEditor(); }
        public void ResizeTouch(float d) { Resize(d); RefreshLayoutEditor(); }

        void ProcessLayoutEditor()
        {
            foreach (var p in pointers)
            {
                if (p.began)
                {
                    bool onMenu = false;
                    foreach (var b in menuButtons) if (Hit(b, p.pos)) { b.pointer = p.id; b.bg.color = b.active; onMenu = true; }
                    if (!onMenu && dragPointer == int.MinValue)
                        for (int i = 0; i < touchBtns.Length; i++)
                            if (touchBtns[i].visible && Hit(touchBtns[i], p.pos))
                            {
                                editIdx = i; dragPointer = p.id; dragLast = p.pos; Haptics.Play(HapticKind.Tick);
                                var e0 = SchemeList.Find(x => x.id == TouchIds[i]); if (e0 != null) dragRaw = new Vector2(e0.x, e0.y);
                                RefreshLayoutEditor(); break;
                            }
                }
                if (p.id == dragPointer && p.held)
                {
                    var d = (p.pos - dragLast) / CanvasScale;
                    dragLast = p.pos;
                    if (d.sqrMagnitude > 0) MoveTouchButton(editIdx, d);
                }
                if (p.ended)
                {
                    foreach (var b in menuButtons)
                        if (b.pointer == p.id)
                        {
                            b.pointer = int.MinValue; b.bg.color = b.idle;
                            if (Hit(b, p.pos)) { Haptics.Play(HapticKind.Tick); b.click?.Invoke(); }
                        }
                    if (p.id == dragPointer) { dragPointer = int.MinValue; SaveTouchLayout(); }
                }
            }
            bool stillDragging = false;
            foreach (var p in pointers) if (p.id == dragPointer && p.held) stillDragging = true;
            if (!stillDragging) dragPointer = int.MinValue;

            // pinch: two fingers off the menu resize the selected button (or the whole layout when none is selected)
            Pointer pa = default, pb = default; int held = 0;
            foreach (var p in pointers)
            {
                if (!p.held) continue;
                bool onMenu = false;
                foreach (var b in menuButtons) if (b.pointer == p.id) onMenu = true;
                if (onMenu) continue;
                if (held == 0) pa = p; else if (held == 1) pb = p;
                held++;
            }
            if (held >= 2)
            {
                float dist = Vector2.Distance(pa.pos, pb.pos);
                if (pinchA != pa.id || pinchB != pb.id)
                {
                    pinchA = pa.id; pinchB = pb.id; pinchDist0 = Mathf.Max(20f, dist);
                    var e = editIdx >= 0 ? SchemeList.Find(x => x.id == TouchIds[editIdx]) : null;
                    pinchSize0 = e != null ? e.size : layout.scale;
                    dragPointer = int.MinValue;
                }
                SetSize(pinchSize0 * dist / pinchDist0);
                RefreshLayoutEditor();
            }
            else if (pinchA != int.MinValue) { pinchA = pinchB = int.MinValue; SaveTouchLayout(); RefreshLayoutEditor(); }
        }

        /// <summary>Swipe-scheme gestures for one pointer. Returns true when the pointer belongs to the gesture pad.</summary>
        bool SwipeBegin(Pointer p)
        {
            if (!SwipeScheme || swipePointer != int.MinValue) return false;
            float x = p.pos.x / Mathf.Max(1f, UnityEngine.Screen.width);
            bool side = layout.lefty ? x < .58f : x > .42f;
            if (!side || p.pos.y > UnityEngine.Screen.height * .82f) return false;
            swipePointer = p.id;
            swipe.Begin(p.pos / CanvasScale, Time.unscaledTime);
            return true;
        }

        void SwipeFeedback(string text, Vector2 screenPos)
        {
            swipeFxT.text = text; swipeFxAge = 0;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(touchRoot.transform as RectTransform, screenPos, canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var local);
            var prt = touchRoot.transform as RectTransform;
            swipeFx.anchoredPosition = local - new Vector2(prt.rect.xMin, prt.rect.yMin);
            swipeFx.gameObject.SetActive(true);
            Haptics.Play(HapticKind.Tick);
        }

        void ApplyGesture(Gesture g, ref TouchState t, Vector2 screenPos)
        {
            switch (g)
            {
                case Gesture.Tap: t.jab = true; SwipeFeedback("JAB", screenPos); break;
                case Gesture.Up: t.cross = true; SwipeFeedback("CROSS", screenPos); break;
                case Gesture.Left: case Gesture.Right: t.hook = true; SwipeFeedback("HOOK", screenPos); break;
                case Gesture.Down: t.uppercut = true; SwipeFeedback("UPPER", screenPos); break;
            }
            // Build 018: the direction too, for the TRACE grip battle
            if (g == Gesture.Up) t.flick = 1; else if (g == Gesture.Right) t.flick = 2; else if (g == Gesture.Down) t.flick = 3; else if (g == Gesture.Left) t.flick = 4;
        }

        void UpdateSwipe(ref TouchState t)
        {
            if (!SwipeScheme) return;
            if (swipePointer != int.MinValue)
            {
                bool found = false;
                foreach (var p in pointers)
                {
                    if (p.id != swipePointer) continue;
                    found = true;
                    if (p.ended || !p.held) { ApplyGesture(swipe.End(p.pos / CanvasScale, Time.unscaledTime), ref t, p.pos); swipePointer = int.MinValue; }
                    else ApplyGesture(swipe.Move(p.pos / CanvasScale, Time.unscaledTime), ref t, p.pos);
                }
                if (!found) { swipe.Cancel(); swipePointer = int.MinValue; }
            }
            if (swipe.Holding) t.block = true;
        }

        void UpdateSwipeVisuals(float dt)
        {
            if (swipePad == null) return;
            swipeHintAge += dt;
            // the how-to fades after 8 s, and it makes way while the name of a punch pops up under the finger
            if (swipePad.gameObject.activeSelf) swipePadT.color = new Color(1, 1, 1, .9f * Mathf.Clamp01(1f - (swipeHintAge - 8f) / 2f) * Mathf.Clamp01((swipeFxAge - .45f) / .3f));
            if (swipeFxAge < 1f)
            {
                swipeFxAge += dt;
                float a = Mathf.Clamp01(1f - swipeFxAge / .45f);
                swipeFxRing.color = new Color(1f, .7f, .3f, .6f * a);
                swipeFx.localScale = Vector3.one * (.6f + swipeFxAge * 1.6f);
                swipeFxT.color = new Color(1, 1, 1, a);
                if (a <= 0) swipeFx.gameObject.SetActive(false);
            }
        }
    }
}
