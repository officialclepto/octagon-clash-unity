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
    }

    /// <summary>Saved touch layout (PlayerPrefs "octagon.touch"). Positions are canvas units from the bottom-right corner of the
    /// safe area for a right-handed player; left-handed mirrors them to the bottom-left at runtime.</summary>
    [Serializable]
    public sealed class TouchLayoutData
    {
        public int version = OctagonHud.CurrentTouchLayoutVersion;
        public string scheme = "buttons";              // "buttons" or "swipe"
        public float scale = 1f, opacity = 1f;
        public bool lefty;
        public List<TouchButtonPos> buttons = new List<TouchButtonPos>();
        public List<TouchButtonPos> swipe = new List<TouchButtonPos>();
    }

    /// <summary>
    /// Touch controls: two schemes (BUTTONS: every strike on its own button; SWIPE: tap / swipe / hold gestures for punches and
    /// block, buttons for kicks, grappling, slips and the level modifier), plus a layout editor (drag to move, size, opacity,
    /// left-handed mirror, reset). Every press gives a haptic tick.
    /// </summary>
    public sealed partial class OctagonHud
    {
        public static readonly string[] TouchIds = { "block", "jab", "cross", "hook", "upper", "kick", "low", "grab", "slip", "level" };
        /// <summary>2 (Build 006): the button scheme moved to two arcs round BLOCK; older saves get the new button positions once.</summary>
        public const int CurrentTouchLayoutVersion = 2;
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
        Btn lScheme, lLefty;
        Text lInfo;
        Image editRing;
        int editIdx = -1, dragPointer = int.MinValue;
        Vector2 dragLast;

        public bool SwipeScheme => layout != null && layout.scheme == "swipe";
        public bool LeftHanded => layout != null && layout.lefty;
        public TouchLayoutData Layout => layout;
        public string SchemeLabel => SwipeScheme ? "SWIPE" : "BUTTONS";
        public int EditIndex => editIdx;

        void BuildTouchLayout()
        {
            touchBtns = new[] { bBlock, bJab, bCross, bHook, bUpper, bKick, bLow, bGrab, bSlip, bLevel };
            touchGroup = touchRoot.AddComponent<CanvasGroup>();
            touchGroup.blocksRaycasts = false; touchGroup.interactable = false;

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
            var panel = Anchored(layoutRoot.transform, "Panel", new Vector2(.5f, 1), new Vector2(-60, -98), new Vector2(760, 180));
            var pg = Img(panel, "Glass", new Color(.012f, .016f, .03f, .9f), rounded); Stretch(pg.rectTransform, 0, 0, 0, 0);
            var pt = Big(panel, "TOUCH LAYOUT", 30, TextAnchor.UpperLeft, Color.white); Stretch(pt.rectTransform, 18, 8, 18, 0);
            lInfo = Label(panel, "", 15, TextAnchor.UpperRight, new Color(.85f, .9f, 1f), FontStyle.Normal); Stretch(lInfo.rectTransform, 260, 12, 18, 0);
            Btn E(string label, float x, float y, float w, Action a)
            {
                var b = MakeButton(panel, label, new Vector2(.5f, 1), new Vector2(x, y), new Vector2(w, 44), false, false, 18, menuButtons);
                b.click = () => { a(); RefreshLayoutEditor(); };
                return b;
            }
            lScheme = E("SCHEME", -265, -76, 210, () => SetScheme(SwipeScheme ? "buttons" : "swipe"));
            lLefty = E("LEFT-HANDED", -40, -76, 220, () => { layout.lefty = !layout.lefty; ApplyTouchLayout(); });
            E("RESET", 145, -76, 130, ResetTouchLayout);
            var done = MakeButton(panel, "DONE", new Vector2(.5f, 1), new Vector2(295, -100), new Vector2(150, 92), false, false, 26, menuButtons);
            done.idle = new Color(.62f, .08f, .12f, .95f); done.bg.color = done.idle;
            done.click = () => { SaveTouchLayout(); OnAction?.Invoke("layout-done"); };
            E("SIZE -", -310, -128, 120, () => Resize(-.1f));
            E("SIZE +", -184, -128, 120, () => Resize(.1f));
            E("OPACITY -", -40, -128, 150, () => { layout.opacity = Mathf.Clamp(layout.opacity - .1f, .3f, 1f); ApplyTouchLayout(); });
            E("OPACITY +", 120, -128, 150, () => { layout.opacity = Mathf.Clamp(layout.opacity + .1f, .3f, 1f); ApplyTouchLayout(); });
            editRing = Img(touchRoot.transform, "Edit ring", BroadcastGold, MakeRingSprite());
            editRing.gameObject.SetActive(false);
            layoutRoot.SetActive(false);

            layout = LoadTouchLayout();
            ApplyTouchLayout();
        }

        Sprite MakeRingSprite() => ringSprite != null ? ringSprite : circle;

        static TouchLayoutData DefaultLayout()
        {
            var d = new TouchLayoutData();
            for (int i = 0; i < TouchIds.Length; i++)
            {
                d.buttons.Add(new TouchButtonPos { id = TouchIds[i], x = ButtonsDefault[i].x, y = ButtonsDefault[i].y, size = ButtonsDefault[i].z });
                d.swipe.Add(new TouchButtonPos { id = TouchIds[i], x = SwipeDefault[i].x, y = SwipeDefault[i].y, size = SwipeDefault[i].z });
            }
            return d;
        }

        static TouchLayoutData LoadTouchLayout()
        {
            var json = PlayerPrefs.GetString(TouchPrefsKey, "");
            TouchLayoutData d = null;
            if (!string.IsNullOrEmpty(json)) { try { d = JsonUtility.FromJson<TouchLayoutData>(json); } catch (Exception) { d = null; } }
            var def = DefaultLayout();
            if (d == null) return def;
            d.buttons ??= new List<TouchButtonPos>(); d.swipe ??= new List<TouchButtonPos>();
            if (d.version < CurrentTouchLayoutVersion) { d.buttons = def.buttons; d.version = CurrentTouchLayoutVersion; } // new arcs; scale, opacity, hand and scheme kept
            // fill in buttons missing from an older save
            foreach (var list in new[] { (d.buttons, def.buttons), (d.swipe, def.swipe) })
                foreach (var e in list.Item2) if (list.Item1.Find(x => x.id == e.id) == null) list.Item1.Add(e);
            if (d.scheme != "swipe") d.scheme = "buttons";
            d.scale = Mathf.Clamp(d.scale, .6f, 1.6f); d.opacity = Mathf.Clamp(d.opacity, .3f, 1f);
            return d;
        }

        public void SaveTouchLayout()
        {
            if (layout == null) return;
            PlayerPrefs.SetString(TouchPrefsKey, JsonUtility.ToJson(layout));
            PlayerPrefs.Save();
        }

        List<TouchButtonPos> SchemeList => SwipeScheme ? layout.swipe : layout.buttons;

        public void SetScheme(string scheme)
        {
            layout.scheme = scheme == "swipe" ? "swipe" : "buttons";
            editIdx = -1;
            ApplyTouchLayout();
            SaveTouchLayout();
        }

        public void ResetTouchLayout()
        {
            string scheme = layout != null ? layout.scheme : "buttons";
            layout = DefaultLayout();
            layout.scheme = scheme;
            editIdx = -1;
            ApplyTouchLayout();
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

        /// <summary>Positions, sizes, visibility and opacity of the touch buttons from the saved layout.</summary>
        public void ApplyTouchLayout()
        {
            if (touchBtns == null || layout == null) return;
            bool swipeOn = SwipeScheme, lefty = layout.lefty;
            var list = SchemeList;
            Vector2 anchor = lefty ? new Vector2(0, 0) : new Vector2(1, 0);
            for (int i = 0; i < touchBtns.Length; i++)
            {
                var b = touchBtns[i];
                var e = list.Find(x => x.id == TouchIds[i]);
                Vector3 def = swipeOn ? SwipeDefault[i] : ButtonsDefault[i];
                float x = e != null ? e.x : def.x, y = e != null ? e.y : def.y, size = (e != null ? e.size : def.z) * layout.scale;
                b.rt.anchorMin = b.rt.anchorMax = anchor;
                b.rt.anchoredPosition = new Vector2(lefty ? -x : x, y);
                b.rt.sizeDelta = new Vector2(size, size);
                bool vis = !swipeOn || SwipeVisible[i];
                b.visible = vis;
                b.rt.gameObject.SetActive(vis);
                b.held = b.wasHeld = false; b.pointer = int.MinValue;
            }
            swipePad.gameObject.SetActive(swipeOn);
            swipePad.anchorMin = swipePad.anchorMax = anchor;
            swipePad.anchoredPosition = new Vector2(lefty ? 225 : -225, 185);
            stickBase.anchorMin = stickBase.anchorMax = lefty ? new Vector2(1, 0) : new Vector2(0, 0);
            stickBase.anchoredPosition = new Vector2(lefty ? -150 : 150, 150);
            touchGroup.alpha = layout.opacity;
            swipe.Cancel(); swipePointer = int.MinValue;
            if (editRing != null) editRing.gameObject.SetActive(false);
        }

        void ShowTouchLayoutEditor(string s)
        {
            if (layoutRoot == null) return;
            bool on = s == "layout";
            layoutRoot.SetActive(on);
            editIdx = -1; dragPointer = int.MinValue;
            if (on) { touchGroup.alpha = Mathf.Max(layout.opacity, .5f); RefreshLayoutEditor(); swipePadT.color = new Color(1, 1, 1, .9f); }
            else { touchGroup.alpha = layout.opacity; editRing.gameObject.SetActive(false); }
            swipeHintAge = 0;
        }

        void RefreshLayoutEditor()
        {
            if (lInfo == null) return;
            lScheme.label.text = "SCHEME: " + SchemeLabel;
            lLefty.label.text = layout.lefty ? "LEFT-HANDED: ON" : "LEFT-HANDED: OFF";
            string sel = editIdx >= 0 ? TouchIds[editIdx].ToUpperInvariant() : "ALL";
            float size = editIdx >= 0 ? (SchemeList.Find(x => x.id == TouchIds[editIdx])?.size ?? 100) / Mathf.Max(1f, (SwipeScheme ? SwipeDefault : ButtonsDefault)[editIdx].z) : layout.scale;
            lInfo.text = "DRAG A BUTTON TO MOVE IT · TAP ONE TO SELECT\nSELECTED: " + sel + " · SIZE " + Mathf.RoundToInt(size * 100) + "% · OPACITY " + Mathf.RoundToInt(layout.opacity * 100) + "%";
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
            e.x = Mathf.Clamp(e.x + (layout.lefty ? -delta.x : delta.x), -w + half, -half);
            e.y = Mathf.Clamp(e.y + delta.y, half, h - half);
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
        public bool SwipePadVisible => swipePad != null && swipePad.gameObject.activeSelf;
        public bool LayoutEditorVisible => layoutRoot != null && layoutRoot.activeSelf;
        public TouchState DebugApplyGesture(Gesture g)
        {
            var t = new TouchState();
            ApplyGesture(g, ref t, new Vector2(UnityEngine.Screen.width * .7f, UnityEngine.Screen.height * .4f));
            return t;
        }
        public void DebugSetLefty(bool on) { layout.lefty = on; ApplyTouchLayout(); }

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
                            if (touchBtns[i].visible && Hit(touchBtns[i], p.pos)) { editIdx = i; dragPointer = p.id; dragLast = p.pos; Haptics.Play(HapticKind.Tick); RefreshLayoutEditor(); break; }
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
            if (swipePad.gameObject.activeSelf) swipePadT.color = new Color(1, 1, 1, .9f * Mathf.Clamp01(1f - (swipeHintAge - 8f) / 2f)); // how-to fades after 8 s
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
