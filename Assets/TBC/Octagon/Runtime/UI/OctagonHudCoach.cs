using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>Build 019: the corner coach's tip card, under the clock and the announcer's line, with the move and the controls of the
    /// player's own layout. It slides in, stays for CornerCoach.ShowFor seconds and fades.</summary>
    public sealed partial class OctagonHud
    {
        RectTransform coachCard;
        CanvasGroup coachGroup;
        Text coachTitle;
        float coachShow;
        string coachId;

        // under the player's own health bar, on the left: over the cage and the crowd, clear of the fighters in the middle
        const float CoachW = 600f, CoachX = 24f + CoachW * .5f, CoachY = -262f; // Build 019: below the combo counter (150-190 down; the robot found "2 HITS" over it)

        void BuildCoachCard()
        {
            coachCard = Anchored(fightRoot.transform, "Coach tip", new Vector2(0, 1), new Vector2(CoachX, CoachY), new Vector2(CoachW, 128));
            coachGroup = coachCard.gameObject.AddComponent<CanvasGroup>();
            coachGroup.blocksRaycasts = false; coachGroup.interactable = false; coachGroup.alpha = 0f;
            var bg = Img(coachCard, "Card", new Color(.03f, .03f, .04f, .78f), null);
            Stretch(bg.rectTransform, 0, 0, 0, 0);
            var bar = Img(coachCard, "Corner red", new Color(.86f, .09f, .07f, 1f), null);
            Place(bar.rectTransform, new Vector2(0, .5f), new Vector2(4, 0), new Vector2(8, 128));
            var who = Label(coachCard, "YOUR CORNER", 15, TextAnchor.UpperLeft, new Color(1f, .82f, .48f), FontStyle.Bold);
            Stretch(who.rectTransform, 24, 8, 20, 100);
            // (a small "TIPS: SETTINGS" line sat here: the robot found the combo callouts over it; the setting is in SOUND & COMFORT)
            coachTitle = Label(coachCard, "", 26, TextAnchor.UpperLeft, Color.white, FontStyle.Bold);
            Stretch(coachTitle.rectTransform, 24, 28, 20, 64);
            coachBody = Label(coachCard, "", 19, TextAnchor.UpperLeft, new Color(.92f, .92f, .92f), FontStyle.Normal);
            Stretch(coachBody.rectTransform, 24, 62, 20, 8);
            coachBody.horizontalOverflow = HorizontalWrapMode.Wrap; coachBody.verticalOverflow = VerticalWrapMode.Truncate;
            coachBody.resizeTextForBestFit = true; coachBody.resizeTextMinSize = 13; coachBody.resizeTextMaxSize = 19;
            coachCard.gameObject.SetActive(false);
            ApplyTextSize();
        }

        /// <summary>The tip's words, with the controls on this device and layout.</summary>
        public string[] CoachText(string id)
        {
            bool swipeOn = Device == PromptDevice.Touch && SwipeScheme;
            string block = swipeOn ? "the pad" : Key("block"), grab = Key("grab"), kick = Key("kick"), low = Key("low"), slip = Key("slip"), hook = Key("hook");
            switch (id)
            {
                case "block": return new[] { "KEEP YOUR HANDS UP", "Hold " + block + " to guard. Press it just as his punch comes to PARRY it, then hit back at once: a counter hurts more." };
                case "sprawl": return new[] { "STOP THE TAKEDOWN", "When he ducks in for your legs, press " + grab + " to SPRAWL. " + kick + " as he shoots throws a knee into him." };
                case "grip": return new[] { "WIN THE GRIP BATTLE", GripHow(PlayerSubStyle, Device) + " Change the battle in SETTINGS · SUBMIT." };
                case "bottom": return new[] { "GET OUT FROM UNDER", grab + " sweeps or frames out, " + slip + " escapes a step at a time, holding " + block + " covers up. PAUSE · MOVES shows every position." };
                case "check": return new[] { "CHECK THE LOW KICKS", "Hold " + block + " and press " + low + " as his kick comes: you lift the shin and his own kick hurts him." };
                case "clinch": return new[] { "TRY THE CLINCH", "Up close, " + grab + " ties him up: " + kick + " throws knees, " + hook + " elbows. A step further out, " + grab + " shoots a takedown." };
            }
            return new[] { "", "" };
        }

        public void CoachShow(string id)
        {
            if (coachCard == null) BuildCoachCard();
            var t = CoachText(id);
            coachTitle.text = t[0]; coachBody.text = t[1];
            coachId = id; coachShow = CornerCoach.ShowFor;
            coachCard.sizeDelta = new Vector2(CoachW, Comfort.LargeText ? 160 : 128); // Build 019: TEXT: LARGE gets a taller card
            ((RectTransform)coachCard.Find("Corner red")).sizeDelta = new Vector2(8, coachCard.sizeDelta.y);
            coachCard.gameObject.SetActive(true);
        }

        public void CoachHide() { coachShow = 0f; coachId = null; if (coachCard != null) { coachGroup.alpha = 0f; coachCard.gameObject.SetActive(false); } }

        /// <summary>Tests: the tip on screen and its words.</summary>
        public string DebugCoach => coachId == null ? "" : coachId + ": " + coachTitle.text + " — " + coachBody.text;

        void UpdateCoachCard(float dt)
        {
            if (coachCard == null || coachId == null) return;
            coachShow -= dt;
            float shown = CornerCoach.ShowFor - coachShow;
            float a = Mathf.Clamp01(shown / .25f) * Mathf.Clamp01(coachShow / .5f);
            coachGroup.alpha = a;
            coachCard.anchoredPosition = new Vector2(CoachX - 30f * (1f - Mathf.Clamp01(shown / .25f)), CoachY - coachCard.sizeDelta.y * .5f + 64f);
            if (coachShow <= 0f) CoachHide();
        }
    }
}
