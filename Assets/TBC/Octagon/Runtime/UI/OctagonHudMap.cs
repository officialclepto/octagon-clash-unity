using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 018: the position map. On the mat a small ladder under the red plate shows where the two are (GUARD, HALF GUARD, SIDE CONTROL,
    /// FULL MOUNT, BACK), lit in gold, and the next rung with the button that gets there. The owner: "so I know how to mount and move to
    /// different mounts like side mount".
    /// </summary>
    public sealed partial class OctagonHud
    {
        RectTransform mapRt; CanvasGroup mapGroup; float mapAlpha, mapY, mapHighest;
        readonly bool[] mapLit = new bool[5], mapNext = new bool[5];
        readonly Image[] mapChip = new Image[5]; readonly Text[] mapText = new Text[5]; Text mapHow, mapHead;
        // top to bottom: the way up the ladder
        static readonly GroundPosition[] MapOrder = { GroundPosition.Back, GroundPosition.Mount, GroundPosition.SideControl, GroundPosition.HalfGuard, GroundPosition.Guard };
        static readonly string[] MapNames = { "BACK", "MOUNT", "SIDE", "HALF GUARD", "GUARD" };
        const float MapW = 176f, ChipH = 20f;

        void BuildMap()
        {
            mapRt = Anchored(fightRoot.transform, "Position map", new Vector2(1, 1), new Vector2(-MapW * .5f - 24f, -250f), new Vector2(MapW, 8f + 5 * (ChipH + 3f) + 26f));
            mapGroup = mapRt.gameObject.AddComponent<CanvasGroup>(); mapGroup.blocksRaycasts = false; mapGroup.interactable = false; mapGroup.alpha = 0f;
            var plate = Img(mapRt, "Plate", new Color(.02f, .02f, .03f, .72f), rounded); Stretch(plate.rectTransform, 0, 0, 0, 0);
            mapHead = Label(mapRt, "", 1, TextAnchor.MiddleCenter, Color.clear, FontStyle.Bold); mapHead.gameObject.SetActive(false); // who is on top: the colour of the lit rung says it
            for (int k = 0; k < 5; k++)
            {
                mapChip[k] = Img(mapRt, "Chip " + k, new Color(.15f, .15f, .18f, .9f), rounded);
                Top(mapChip[k].rectTransform, 10, 6 + k * (ChipH + 3f), MapW - 20, ChipH);
                mapText[k] = Label(mapChip[k].rectTransform, MapNames[k], 13, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
                Stretch(mapText[k].rectTransform, 2, 0, 2, 0);
            }
            mapHow = Label(mapRt, "", 13, TextAnchor.MiddleCenter, GoldColor, FontStyle.Bold); Top(mapHow.rectTransform, 4, 6 + 5 * (ChipH + 3f), MapW - 8, 24);
            mapHow.resizeTextForBestFit = true; mapHow.resizeTextMinSize = 10; mapHow.resizeTextMaxSize = 13;
            mapRt.gameObject.SetActive(false);
        }

        /// <summary>Once a frame: the ladder while the player is on the mat (not in a hold, not watching).</summary>
        void UpdateMap(FightSim sim, float dt)
        {
            if (mapRt == null) return;
            var g = sim.ground; var me = sim.f[0];
            bool on = !watching && g != null && sim.hold == null && sim.phase == FightPhase.Fighting && me.mode == FighterMode.Ground && g.position != GroundPosition.WallWalk;
            if (!on) mapAlpha = 0f; // gone at once (a hold's panel and its words come in its place)
            mapAlpha = Mathf.MoveTowards(mapAlpha, on ? 1f : 0f, dt * 5f);
            if (mapAlpha <= 0f) { if (mapRt.gameObject.activeSelf) mapRt.gameObject.SetActive(false); return; }
            if (!mapRt.gameObject.activeSelf) mapRt.gameObject.SetActive(true);
            PlaceMap(); // the buttons change their names and places on the mat
            mapGroup.alpha = mapAlpha;
            if (g == null) return;
            bool top = g.top == 0;
            var next = top ? NextRung(g) : (GroundPosition?)null;
            mapHead.text = top ? "YOU ARE ON TOP" : "YOU ARE UNDERNEATH";
            for (int k = 0; k < 5; k++)
            {
                bool here = MapOrder[k] == g.position, toward = next.HasValue && MapOrder[k] == next.Value;
                mapChip[k].color = here ? (top ? new Color(.86f, .52f, .04f, .97f) : new Color(.78f, .2f, .18f, .97f)) : toward ? new Color(.3f, .26f, .1f, .95f) : new Color(.15f, .15f, .18f, .9f);
                mapText[k].color = here ? Color.white : toward ? GoldColor : new Color(.7f, .72f, .78f);
                mapLit[k] = here; mapNext[k] = toward;
                mapText[k].text = MapNames[k];
            }
            mapHow.text = top ? RungHow(g) : UnderHow(g);
        }

        /// <summary>The rung the one on top moves to next (none from the back; from the mount only when he turns away).</summary>
        static GroundPosition? NextRung(GroundState g) => g.position switch
        {
            GroundPosition.Guard => GroundPosition.HalfGuard, GroundPosition.HalfGuard => GroundPosition.SideControl, GroundPosition.SideControl => GroundPosition.Mount,
            GroundPosition.Mount => g.turnAway >= 0f ? GroundPosition.Back : (GroundPosition?)null, _ => null
        };

        string RungHow(GroundState g)
        {
            bool touch = Device == PromptDevice.Touch;
            string pass = touch ? "PASS" : Key("grab"), sub = touch ? "SUB" : Key("kick");
            switch (g.position)
            {
                case GroundPosition.Guard: case GroundPosition.HalfGuard: case GroundPosition.SideControl: return pass + " TO MOVE UP · " + sub + " HOLD";
                case GroundPosition.Mount: return g.turnAway >= 0f ? (touch ? "TAKE BACK" : Key("grab")) + " — HE TURNED!" : sub + ": ARMBAR";
                case GroundPosition.Back: return sub + ": CHOKE";
            }
            return "";
        }

        string UnderHow(GroundState g)
        {
            bool touch = Device == PromptDevice.Touch;
            string esc = touch ? "ESCAPE" : Key("slip"), sweep = touch ? "SWEEP" : Key("grab");
            return g.position == GroundPosition.Guard || g.position == GroundPosition.HalfGuard ? sweep + " OR " + (touch ? "SUB" : Key("kick")) : esc + " TO GET OUT";
        }

        /// <summary>Under the red plate, clear of the stick and the buttons (a lower spot on a short screen).</summary>
        void PlaceMap()
        {
            var parent = mapRt.parent as RectTransform; var pr = parent.rect;
            float h = mapRt.sizeDelta.y;
            // the right side under the blue plate and its status line (the lesson panel has the left); above the action buttons, moved up
            // as far as the plates allow on a short screen
            float highest = float.MinValue;
            if (ShowTouchControls && touchBtns != null)
                foreach (var t in touchBtns)
                {
                    if (t == null || t.rt == null || !t.rt.gameObject.activeInHierarchy) continue;
                    Vector2 q = parent.InverseTransformPoint(t.rt.TransformPoint(t.rt.rect.max));
                    if (q.x > pr.center.x) highest = Mathf.Max(highest, q.y);
                }
            float y = 154f; // from the top, under the status line of the blue plate
            if (highest > float.MinValue) y = Mathf.Min(y, Mathf.Max(150f, pr.yMax - highest - h - 8f));
            mapY = y; mapHighest = highest - pr.yMax;
            mapRt.anchorMin = mapRt.anchorMax = new Vector2(1, 1); mapRt.pivot = new Vector2(.5f, 1);
            mapRt.anchoredPosition = new Vector2(-MapW * .5f - 24f, -y);
        }

        /// <summary>CI: what is wrong with the map's place: over a touch button or off the screen ("" = fine, or hidden).</summary>
        public string DebugMapProblems()
        {
            if (mapRt == null || !mapRt.gameObject.activeSelf) return "";
            Canvas.ForceUpdateCanvases();
            var bad = new System.Text.StringBuilder();
            var parent = mapRt.parent as RectTransform; var pr = parent.rect;
            Vector2 a = parent.InverseTransformPoint(mapRt.TransformPoint(mapRt.rect.min)), b = parent.InverseTransformPoint(mapRt.TransformPoint(mapRt.rect.max));
            var r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            if (r.xMin < pr.xMin - 1f || r.xMax > pr.xMax + 1f || r.yMin < pr.yMin - 1f || r.yMax > pr.yMax + 1f) bad.Append("off the screen; ");
            if (ShowTouchControls && touchBtns != null)
                foreach (var t in touchBtns)
                {
                    if (t == null || t.rt == null || !t.rt.gameObject.activeInHierarchy) continue;
                    Vector2 p = parent.InverseTransformPoint(t.rt.TransformPoint(t.rt.rect.min)), q = parent.InverseTransformPoint(t.rt.TransformPoint(t.rt.rect.max));
                    if (Rect.MinMaxRect(Mathf.Min(p.x, q.x), Mathf.Min(p.y, q.y), Mathf.Max(p.x, q.x), Mathf.Max(p.y, q.y)).Overlaps(r))
                        bad.Append("over ").Append(t.label != null ? t.label.text.Replace('\n', ' ') : t.rt.name).Append("; ");
                }
            return bad.ToString();
        }

        /// <summary>CI: the map as it reads (hidden, or the lit rung, the next one and the line under it).</summary>
        public string DebugMap
        {
            get
            {
                if (mapRt == null || !mapRt.gameObject.activeSelf) return "hidden";
                string lit = "", next = "";
                for (int k = 0; k < 5; k++) { if (mapLit[k]) lit = MapNames[k]; else if (mapNext[k]) next = MapNames[k]; }
                return $"{mapHead.text} · {lit} → {next} · {mapHow.text} (y {mapY:0}, highest button {mapHighest:0}, height {mapRt.sizeDelta.y:0})";
            }
        }
        public RectTransform DebugMapRect => mapRt;
    }
}
