using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 007 touch feel: a charge ring that fills around a held punch button while a power shot loads, a counter glow on the
    /// punch buttons after a parry, slip or check (the window when a punch scores as a counter), and the SLIP button as a sway
    /// pad: a tap slips at once, and a flick left, right or down in the first instant steers that slip (pull back on down).
    /// </summary>
    public sealed partial class OctagonHud
    {
        Image chargeRing, chargeRingBack;
        Btn chargeOn;
        float counterGlow;
        int slipFlickPointer = int.MinValue;
        Vector2 slipFlickStart;
        float slipFlickAge;
        bool slipFlickDone;

        /// <summary>Tests: how full the charge ring is (0 when hidden) and how bright the counter glow is.</summary>
        public float ChargeRingFill => chargeRing != null && chargeRing.gameObject.activeSelf ? chargeRing.fillAmount : 0f;
        public float CounterGlow => counterGlow;

        void BuildChargeRing()
        {
            if (chargeRing != null || touchRoot == null) return;
            chargeRingBack = Img(touchRoot.transform, "Charge ring back", new Color(0, 0, 0, .45f), MakeFillRing());
            chargeRing = Img(touchRoot.transform, "Charge ring", new Color(1f, .62f, .18f, 1f), MakeFillRing());
            chargeRing.type = Image.Type.Filled; chargeRing.fillMethod = Image.FillMethod.Radial360;
            chargeRing.fillOrigin = (int)Image.Origin360.Top; chargeRing.fillClockwise = true; chargeRing.fillAmount = 0;
            chargeRing.raycastTarget = chargeRingBack.raycastTarget = false;
            chargeRing.gameObject.SetActive(false); chargeRingBack.gameObject.SetActive(false);
        }

        static Sprite fillRingSprite;

        static Sprite MakeFillRing()
        {
            if (fillRingSprite != null) return fillRingSprite;
            const int N = 192;
            float R = N * .5f;
            fillRingSprite = Draw("HUD charge ring", N, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                float a = Mathf.Clamp01(1 - Mathf.Abs(d - R * .90f) / (R * .075f)) * 1.6f;
                return new Color(1, 1, 1, Mathf.Clamp01(a));
            });
            return fillRingSprite;
        }

        Btn ButtonFor(ActionRequest r)
        {
            switch (r)
            {
                case ActionRequest.Jab: return bJab;
                case ActionRequest.Cross: return bCross;
                case ActionRequest.Hook: return bHook;
                case ActionRequest.Uppercut: return bUpper;
            }
            return null;
        }

        /// <summary>Per frame from UpdateFight: the charge ring and the counter glow for the player (fighter 0).</summary>
        void UpdateFightFeel(FightSim sim, float dt)
        {
            if (touchRoot == null || sim == null) return;
            BuildChargeRing();
            var me = sim.f[0];

            // charge ring: shows from the moment the punch is held past a tap, fills to a full power shot
            Btn on = null; float fill = 0;
            if (me.mode == FighterMode.Attack && me.chargeHold >= 0f && me.strikeHeldNow && me.moveTime < me.Startup)
            {
                on = ButtonFor(me.moveButton);
                fill = Mathf.Clamp01(me.chargeHold / FightSim.MaxCharge);
            }
            if (on != null && (!on.visible || !touchRoot.activeInHierarchy)) on = null;
            if (on != chargeOn)
            {
                chargeOn = on;
                if (on != null)
                {
                    float size = on.rt.sizeDelta.x * 1.32f;
                    foreach (var img in new[] { chargeRingBack, chargeRing })
                    {
                        var rt = img.rectTransform;
                        rt.SetParent(on.rt, false);
                        rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
                        rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(size, size);
                        rt.SetAsLastSibling();
                    }
                }
                chargeRing.gameObject.SetActive(on != null); chargeRingBack.gameObject.SetActive(on != null);
            }
            if (on != null)
            {
                bool loaded = me.chargeHold >= FightSim.PowerThreshold;
                chargeRing.fillAmount = fill;
                float pulse = loaded ? .5f + .5f * Mathf.Sin(Time.unscaledTime * 22f) : 0f;
                chargeRing.color = loaded ? Color.Lerp(new Color(1f, .55f, .12f), new Color(1f, .95f, .7f), pulse * fill) : new Color(1f, .8f, .5f, .7f);
                if (on.glow != null && loaded) on.glow.color = Color.Lerp(on.glowColor, new Color(1f, .6f, .15f, 1f), fill);
            }

            // counter glow: punch rims light gold while a punch now would score as a counter
            float target = me.counterWindow > 0f && me.mode != FighterMode.Ground && me.mode != FighterMode.Clinch ? 1f : 0f;
            counterGlow = Mathf.MoveTowards(counterGlow, target, dt / (target > counterGlow ? .05f : .18f));
            var gold = new Color(1f, .84f, .3f, 1f);
            if (wheelRim != null) wheelRim.color = Color.Lerp(WheelRed, gold, counterGlow);
            if (counterGlow > 0f || target > 0f)
            {
                foreach (var b in new[] { bJab, bCross, bHook, bUpper })
                {
                    if (b == null || b.held || b.ring == null) continue;
                    float flick = .75f + .25f * Mathf.Sin(Time.unscaledTime * 18f);
                    b.ring.color = Color.Lerp(b.ringColor, gold, counterGlow * flick);
                    if (b.glow != null) b.glow.color = Color.Lerp(Color.clear, new Color(gold.r, gold.g, gold.b, .55f), counterGlow * flick);
                }
            }

            Beats(sim, dt); // Build 009: the button for a hold, or for the way to one, beats in gold
        }

        bool levelLatched; float levelPressAt; string levelLabelKey;

        /// <summary>Tests: LEVEL latched on (body shots / body guard / head kick) by a tap.</summary>
        public bool LevelLatched => levelLatched;
        public void DebugLatchLevel() => levelLatched = true;
        /// <summary>A new fight starts with punches to the head.</summary>
        public void ReleaseLevel() => levelLatched = false;

        /// <summary>From ProcessPointers: a quick tap on LEVEL latches it (tap again to release); holding it works as before.
        /// The stick is see-through until a thumb is on it.</summary>
        void LevelLatchAndStick(ref TouchState t)
        {
            if (bLevel != null)
            {
                if (bLevel.Edge) levelPressAt = Time.unscaledTime;
                if (!bLevel.held && bLevel.wasHeld && Time.unscaledTime - levelPressAt < .22f) { levelLatched = !levelLatched; Haptics.Play(HapticKind.Light); }
                t.level |= levelLatched;
                if (levelLatched && !bLevel.held) { bLevel.bg.color = Color.Lerp(bLevel.idle, bLevel.active, .8f); if (bLevel.ring != null) bLevel.ring.color = Color.white; }
                string key = levelLatched ? "LEVEL\nBODY" : "LEVEL\nHEAD";
                if (key != levelLabelKey) { levelLabelKey = key; bLevel.label.text = key; }
            }
            bool on = stickPointer != int.MinValue;
            var bi = stickBase.GetComponent<Image>(); var ki = stickKnob.GetComponent<Image>();
            if (bi != null) { var c = bi.color; c.a = Mathf.MoveTowards(c.a, on ? .85f : .38f, Time.unscaledDeltaTime * 4f); bi.color = c; }
            if (ki != null) { var c = ki.color; c.a = Mathf.MoveTowards(c.a, on ? 1f : .55f, Time.unscaledDeltaTime * 4f); ki.color = c; }
        }

        /// <summary>From ProcessPointers: a flick on SLIP within .22 s of the press steers the slip that the press started.</summary>
        void SlipFlick(ref TouchState t)
        {
            if (bSlip == null) return;
            if (bSlip.Edge)
            {
                slipFlickPointer = bSlip.pointer; slipFlickAge = 0; slipFlickDone = false;
                foreach (var p in pointers) if (p.id == bSlip.pointer) slipFlickStart = p.pos;
            }
            if (!bSlip.held || bSlip.pointer != slipFlickPointer) { slipFlickPointer = int.MinValue; return; }
            slipFlickAge += Mathf.Min(Time.unscaledDeltaTime, .05f); // Build 012: a hitch of a frame does not eat the flick (nor the test's, in a slow Editor frame)
            if (slipFlickDone || slipFlickAge > .22f) return;
            foreach (var p in pointers)
            {
                if (p.id != slipFlickPointer) continue;
                Vector2 d = (p.pos - slipFlickStart) / Mathf.Max(.01f, CanvasScale);
                if (d.magnitude < 22f) return;
                int side;
                if (d.y < -Mathf.Abs(d.x) * .8f) side = 2;              // down: pull straight back
                else side = d.x > 0 ? 1 : -1;                          // left / right: lean off the line
                t.slipSteer = side; slipFlickDone = true;
                Haptics.Play(HapticKind.Tick);
                return;
            }
        }
    }
}
