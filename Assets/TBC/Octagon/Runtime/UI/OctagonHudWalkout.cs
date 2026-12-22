using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 007 walkout layer: the lower third for each fighter as they walk down their ramp, then a full tale of the tape
    /// (both fighters' pose photos, record, height, weight, stance, style, hometown and ratings), a SKIP button and a
    /// tap-to-continue hint. The in-cage walkout (no venue models) keeps the Build 004 timeline (UpdateTale).
    /// </summary>
    public sealed partial class OctagonHud
    {
        GameObject tapeRoot;
        readonly Image[] tapePose = new Image[2];
        readonly Text[] tapeName = new Text[2];
        readonly List<StatRow> tapeRows = new List<StatRow>();
        RectTransform tapePlate;
        Text tapeVs, skipHint;
        Btn skipBtn;
        bool skipRequested;
        static readonly string[] TapeLabels = { "RECORD", "HEIGHT", "WEIGHT", "STANCE", "STYLE", "HOMETOWN", "POWER", "SPEED", "CHIN", "CARDIO" };
        const int TapeTextRows = 6;

        public bool TapeVisible => tapeRoot != null && tapeRoot.activeInHierarchy;

        /// <summary>Full-body picture (Resources/Octagon/UI/Poses: the owner's photo, or the model in the fight stance until there is
        /// one), of the alt look when it is worn; else the portrait.</summary>
        public Sprite Pose(FighterDef f) => PoseArt(f) ?? Portrait(f);
        Sprite PoseArt(FighterDef f) => Spr("Poses/" + (string.IsNullOrEmpty(f.portrait) ? f.model : f.portrait));

        void BuildWalkoutUi(Transform tale)
        {
            tapeRoot = R(tale as RectTransform, "Tale of the tape (full)", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                var holder = Anchored(tapeRoot.transform, "Pose " + i, left ? Vector2.zero : new Vector2(1, 0), Vector2.zero, new Vector2(330, 586));
                holder.pivot = left ? Vector2.zero : new Vector2(1, 0);
                tapePose[i] = Img(holder, "Photo", Color.white, null); tapePose[i].preserveAspect = true;
                Stretch(tapePose[i].rectTransform, 0, 0, 0, 0);
            }
            tapePlate = Anchored(tapeRoot.transform, "Tape plate", new Vector2(.5f, .5f), new Vector2(0, -92), new Vector2(640, 452));
            var plate = Img(tapePlate, "Plate", new Color(.012f, .016f, .03f, .92f), rounded); Stretch(plate.rectTransform, 0, 0, 0, 0);
            var sheen = Img(tapePlate, "Sheen", new Color(1, 1, 1, .045f), gloss); Stretch(sheen.rectTransform, 0, 0, 0, 380);
            var header = Label(tapePlate, "TALE OF THE TAPE", 18, TextAnchor.UpperCenter, BroadcastGold, FontStyle.Normal);
            Stretch(header.rectTransform, 0, 10, 0, 0);
            for (int i = 0; i < 2; i++)
            {
                tapeName[i] = Big(tapePlate, "", 30, i == 0 ? TextAnchor.UpperLeft : TextAnchor.UpperRight, i == 0 ? CornerRed : CornerBlue);
                Stretch(tapeName[i].rectTransform, 26, 34, 26, 0);
                tapeName[i].horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            tapeVs = Big(tapePlate, "VS", 30, TextAnchor.UpperCenter, Color.white); Stretch(tapeVs.rectTransform, 0, 34, 0, 0);
            for (int k = 0; k < TapeLabels.Length; k++)
            {
                var r = Row(tapePlate, 96 + k * 35, 640);
                if (k < TapeTextRows)
                {
                    r.fa.parent.gameObject.SetActive(false); r.fb.parent.gameObject.SetActive(false); // bars are for the ratings
                    foreach (var t in new[] { r.a, r.b })
                    {
                        // text values (hometown, style) get a wider field that shrinks to fit
                        bool left = t == r.a;
                        t.rectTransform.sizeDelta = new Vector2(230, 32);
                        t.rectTransform.anchoredPosition = new Vector2(left ? -190 : 190, t.rectTransform.anchoredPosition.y);
                        t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = 24;
                    }
                }
                tapeRows.Add(r);
            }
            skipBtn = MakeButton(tale, "SKIP  »", new Vector2(1, 1), new Vector2(-92, -40), new Vector2(150, 50), false, false, 22, menuButtons);
            skipBtn.click = () => skipRequested = true;
            skipHint = Label(tale, "TAP TO CONTINUE", 16, TextAnchor.LowerCenter, new Color(1, 1, 1, .6f), FontStyle.Normal);
            Place(skipHint.rectTransform, new Vector2(.5f, 0), new Vector2(0, 16), new Vector2(600, 26));
            tapeRoot.SetActive(false);
        }

        static int Rating(float v) => Mathf.Clamp(Mathf.RoundToInt(60f + (v - .8f) * 97.5f), 40, 99);

        static string HeightText(FighterDef d)
        {
            if (!string.IsNullOrEmpty(d.heightText)) return d.heightText;
            int inches = Mathf.RoundToInt(d.height / .0254f);
            return inches / 12 + "'" + inches % 12 + "\"";
        }

        void FillTape(FighterDef a, FighterDef b)
        {
            FighterDef[] f = { a, b };
            for (int i = 0; i < 2; i++)
            {
                tapePose[i].sprite = Pose(f[i]);
                tapePose[i].enabled = tapePose[i].sprite != null;
                FitName(tapeName[i], (string.IsNullOrEmpty(f[i].fullName) ? f[i].name : f[i].fullName).ToUpperInvariant(), 30, 258f); // up to the VS between them
            }
            string[] Facts(FighterDef d) => new[]
            {
                !string.IsNullOrEmpty(d.record) ? d.record : d.champion ? "CHAMPION" : "PRO DEBUT",
                HeightText(d),
                !string.IsNullOrEmpty(d.weightText) ? d.weightText : string.IsNullOrEmpty(d.weightClass) ? "—" : d.weightClass,
                string.IsNullOrEmpty(d.stance) ? "ORTHODOX" : d.stance.ToUpperInvariant(),
                d.Style != null ? d.Style.name.ToUpperInvariant() : "—",
                string.IsNullOrEmpty(d.hometown) ? "—" : d.hometown.ToUpperInvariant(),
            };
            var ta = Facts(a); var tb = Facts(b);
            float[] ra = { a.power, a.speed, a.chin, a.cardio }, rb = { b.power, b.speed, b.chin, b.cardio };
            for (int k = 0; k < tapeRows.Count; k++)
            {
                if (k < TapeTextRows) SetRow(tapeRows[k], TapeLabels[k], ta[k], tb[k], 0, 0);
                else
                {
                    int x = Rating(ra[k - TapeTextRows]), y = Rating(rb[k - TapeTextRows]);
                    SetRow(tapeRows[k], TapeLabels[k], x.ToString(), y.ToString(), x - 40, y - 40);
                }
                if (k < TapeTextRows) { tapeRows[k].a.color = Color.white; tapeRows[k].b.color = Color.white; }
            }
        }

        Text faceOffLine;

        /// <summary>Build 014, the face-off: both lower thirds (the walkout's), VS between them, the billing over them and what the referee
        /// says to them, in the tale's screen (its letterbox, its tap to go on and its SKIP).</summary>
        /// <param name="beat">0 the two-shot (both lower thirds, VS), 1 the close-up on the red corner, 2 on the blue (only theirs).</param>
        public void UpdateFaceOff(float t, float len, string line, int beat = 0, float beatT = 0f)
        {
            if (faceOffLine == null)
            {
                faceOffLine = Label(taleBilling.transform.parent, "", 24, TextAnchor.UpperCenter, new Color(.96f, .94f, .89f), FontStyle.Italic);
                Place(faceOffLine.rectTransform, new Vector2(.5f, 1), new Vector2(0, -194), new Vector2(1500, 34));
                faceOffLine.horizontalOverflow = HorizontalWrapMode.Wrap;
                faceOffLine.resizeTextForBestFit = true; faceOffLine.resizeTextMinSize = 14; faceOffLine.resizeTextMaxSize = 24;
            }
            tapeRoot.SetActive(false);
            float gone = 1f - Ease(Mathf.Clamp01((t - (len - .4f)) / .4f));
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                float hide = (left ? -1 : 1) * (700 + NotchWidth), shown = left ? 26 : -26;
                bool want = beat == 0 || beat == i + 1, was = beat == 1 || beat == 2 && i == 0; // shown when this beat began
                float k = beat == 0 ? Ease(Mathf.Clamp01((t - .25f - .12f * i) / .45f))
                        : want == was ? (want ? 1f : 0f)
                        : want ? Ease(Mathf.Clamp01((beatT - .1f) / .4f)) : 1f - Ease(Mathf.Clamp01(beatT / .3f));
                taleCard[i].anchoredPosition = new Vector2(Mathf.Lerp(hide, shown, k * gone), 98);
            }
            float vs = Mathf.Clamp01((t - .55f) / .3f) * (beat == 0 ? 1f : 1f - Mathf.Clamp01(beatT / .25f));
            taleVs.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, Ease(vs));
            SetAlpha(taleVs, vs * gone);
            float head = Mathf.Clamp01(t / .4f) * gone;
            SetAlpha(taleBilling, head); SetAlpha(taleEvent, head);
            faceOffLine.text = line;
            SetAlpha(faceOffLine, Mathf.Clamp01((t - .7f) / .4f) * gone);
            skipHint.text = "TAP TO FIGHT";
            SetAlpha(skipHint, (.35f + .25f * Mathf.Sin(t * 3f)) * gone);
        }

        /// <summary>Build 014, the verdict: the winner's lower third, "AND THE WINNER" and how it was won over the top, TAP TO CONTINUE.
        /// (The event line and the billing are written again for the next fight's walkout.)</summary>
        public void UpdateVerdict(float t, float len, int winner, string line)
        {
            tapeRoot.SetActive(false);
            float gone = 1f - Ease(Mathf.Clamp01((t - (len - .35f)) / .35f));
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                float hide = (left ? -1 : 1) * (700 + NotchWidth), shown = left ? 26 : -26;
                float k = i == winner ? Ease(Mathf.Clamp01((t - .35f) / .45f)) * gone : 0f;
                taleCard[i].anchoredPosition = new Vector2(Mathf.Lerp(hide, shown, k), 98);
            }
            SetAlpha(taleVs, 0f);
            taleEvent.text = "AND THE WINNER";
            taleBilling.text = line;
            SetAlpha(taleEvent, Mathf.Clamp01((t - .1f) / .35f) * gone);
            SetAlpha(taleBilling, Mathf.Clamp01((t - .6f) / .35f) * gone);
            if (faceOffLine != null) SetAlpha(faceOffLine, 0);
            skipHint.text = "TAP TO CONTINUE";
            SetAlpha(skipHint, (.35f + .25f * Mathf.Sin(t * 3f)) * gone);
        }

        /// <summary>Ramp walkouts: part 0/1 = the red/blue corner walks (their lower third), 2 = the tale of the tape.</summary>
        public void UpdateWalkout(int part, float t, float partLen)
        {
            if (faceOffLine != null) SetAlpha(faceOffLine, 0);
            tapeRoot.SetActive(part >= 2);
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                float hide = (left ? -1 : 1) * (700 + NotchWidth), shown = left ? 26 : -26; // off the screen, not only off its free part
                float k = part == i ? Ease(Mathf.Clamp01((t - .45f) / .45f)) * (1f - Ease(Mathf.Clamp01((t - (partLen - .35f)) / .35f))) : 0f;
                taleCard[i].anchoredPosition = new Vector2(Mathf.Lerp(hide, shown, k), 98);
            }
            SetAlpha(taleVs, 0);
            // the event title belongs to the wide shot: in the closer one the fighters' heads would touch it
            float head = part >= 2 ? 1f : Mathf.Clamp01(t / .4f) * Mathf.Clamp01((OctagonFightDirector.WideShot - t) / .3f);
            SetAlpha(taleBilling, head); SetAlpha(taleEvent, head);
            if (part >= 2)
            {
                float k = Ease(Mathf.Clamp01(t / .45f));
                // a 4:3 tablet has no room for the full plate between the two pictures
                float fit = Mathf.Clamp(((tapeRoot.transform as RectTransform).rect.width - 470f) / 640f, .7f, 1f);
                tapePlate.localScale = Vector3.one * (fit * Mathf.Lerp(.92f, 1f, k));
                for (int i = 0; i < 2; i++)
                {
                    var rt = tapePose[i].transform.parent as RectTransform;
                    rt.anchoredPosition = new Vector2((i == 0 ? -1 : 1) * Mathf.Lerp(360 + NotchWidth, 0, Ease(Mathf.Clamp01((t - .1f * i) / .5f))), 0);
                }
            }
            skipHint.text = part >= 2 ? "TAP TO FIGHT" : "TAP TO CONTINUE";
            SetAlpha(skipHint, .35f + .25f * Mathf.Sin(t * 3f));
        }

        /// <summary>The SKIP button was pressed since the last pointer pass.</summary>
        bool TakeSkip() { bool s = skipRequested; skipRequested = false; return s; }
    }
}
