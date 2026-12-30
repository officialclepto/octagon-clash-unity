using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 016: the things to chase on the main menu (CHALLENGES: the daily challenge, the Grand Prix, the trophy case) and the photo
    /// mode's own screen (only the picture, a SNAP and a DONE).
    /// </summary>
    public sealed partial class OctagonHud
    {
        GameObject chasePanel, photoRoot;
        Btn cDaily, cGp, cTrophies, cClose;
        Btn[] chaseRows;
        Text chaseBody, photoHint;
        int chaseFocus = -1;

        void BuildChase()
        {
            chasePanel = Anchored(mainRoot.transform, "Challenges", new Vector2(0, 1), new Vector2(720, -400), new Vector2(480, 600)).gameObject;
            var glass = Img(chasePanel.transform, "Glass", new Color(.01f, .015f, .03f, .88f), rounded); Stretch(glass.rectTransform, 0, 0, 0, 0);
            var t = Big(chasePanel.transform, "CHALLENGES", 34, TextAnchor.UpperCenter, Gold); Stretch(t.rectTransform, 0, 12, 0, 0);
            Btn Row(string label, int i, string action) => MenuButton(chasePanel.transform, label, new Vector2(.5f, 1), new Vector2(0, -84 - i * 52), new Vector2(420, 46), 20, action);
            cDaily = Row("DAILY CHALLENGE", 0, "daily");
            cGp = Row("GRAND PRIX", 1, "gp");
            cTrophies = Row("TROPHIES", 2, "trophies");
            cClose = Row("CLOSE", 3, "chase");
            chaseRows = new[] { cDaily, cGp, cTrophies, cClose };
            chaseBody = Label(chasePanel.transform, "", 17, TextAnchor.UpperLeft, new Color(.86f, .91f, 1f), FontStyle.Normal);
            Stretch(chaseBody.rectTransform, 26, 300, 26, 16);
            chaseBody.supportRichText = true; chaseBody.resizeTextForBestFit = true; chaseBody.resizeTextMinSize = 11; chaseBody.resizeTextMaxSize = 17;
            chaseBody.verticalOverflow = VerticalWrapMode.Truncate;
            chasePanel.SetActive(false);

            photoRoot = R(safe, "Photo mode", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            var snap = MenuButton(photoRoot.transform, "SNAP", new Vector2(1, 0), new Vector2(-150, 70), new Vector2(220, 72), 28, "photo-snap");
            snap.idle = new Color(.62f, .08f, .12f, .95f); snap.bg.color = snap.idle;
            MenuButton(photoRoot.transform, "DONE", new Vector2(0, 0), new Vector2(150, 70), new Vector2(220, 72), 26, "photo-done");
            photoHint = Label(photoRoot.transform, "", 18, TextAnchor.MiddleCenter, new Color(1, 1, 1, .85f), FontStyle.Bold);
            Place(photoHint.rectTransform, new Vector2(.5f, 1), new Vector2(0, -40), new Vector2(1100, 40));
            photoRoot.SetActive(false);
        }

        /// <summary>The CHALLENGES panel: open or shut, the words of its rows, and what is under them (the trophy case, the bracket).</summary>
        public void SetChase(bool open, string daily, string gp, string trophies, string body, int focus = -1)
        {
            if (chasePanel == null) return;
            chasePanel.SetActive(open);
            if (open && settingsPanel != null) settingsPanel.SetActive(false);
            cDaily.label.text = daily; cGp.label.text = gp; cTrophies.label.text = trophies;
            chaseBody.text = body ?? "";
            chaseFocus = open ? focus : -1;
            for (int i = 0; i < chaseRows.Length; i++)
                if (chaseRows[i].pointer == int.MinValue) chaseRows[i].bg.color = i == chaseFocus ? new Color(.62f, .08f, .12f, .95f) : chaseRows[i].idle;
        }
        public bool ChaseOpen => chasePanel != null && chasePanel.activeSelf;
        public string ChaseBody => chaseBody != null ? chaseBody.text : "";

        /// <summary>Photo mode: nothing on the screen but the picture and two buttons.</summary>
        public void ShowPhoto(bool on, string hint)
        {
            if (photoRoot == null) return;
            if (on)
            {
                ShowScreen("photo");
                photoRoot.SetActive(true);
                photoHint.text = hint;
            }
            else photoRoot.SetActive(false);
        }
        /// <summary>For the picture itself: the two buttons and the line hidden for one frame.</summary>
        public void PhotoChrome(bool show) { if (photoRoot != null && screen == "photo") photoRoot.SetActive(show); }
        public void PhotoHint(string hint) { if (photoHint != null) photoHint.text = hint; }
    }
}
