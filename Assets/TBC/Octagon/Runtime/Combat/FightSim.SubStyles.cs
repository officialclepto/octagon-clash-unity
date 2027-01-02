using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>Build 018: how the player fights a grip battle. The owner asked for a different one for each control style: "one a rolling
    /// joystick ... stopping at the right spot, and make something else up". The fill bars, the five seconds and the stakes are the same for
    /// all four; only what the thumb does changes. The CPU always plays the needle (its own gauge).</summary>
    public enum SubStyle
    {
        /// <summary>Pro Arc, "Timing Needle": tap any button as the needle crosses the gold (the Build 008 battle).</summary>
        Needle,
        /// <summary>Strike Wheel, "Roll &amp; Lock": roll the stick round the ring and keep the marker in the gold arc as it drifts.</summary>
        Roll,
        /// <summary>Swipe Pad, "Trace the Grip": swipe the arrows shown, in order; each path traced cranks it.</summary>
        Trace,
        /// <summary>Diamond, "Grip Pressure": hold BLOCK to squeeze and keep the pressure in the green; hit the button that pops up.</summary>
        Pressure
    }

    public sealed partial class GripGauge
    {
        public SubStyle style;
        /// <summary>Trace: the arrows to swipe (1 up, 2 right, 3 down, 4 left), how many, and how far along.</summary>
        public int[] path = new int[6];
        public int pathLen, pathAt;
        /// <summary>Pressure: how hard he squeezes (0..1); the green band is <see cref="gold"/> ± <see cref="width"/>/2.</summary>
        public float pressure;
        /// <summary>Pressure: the button that popped up (0 jab, 1 cross, 2 hook, 3 uppercut; -1 none) and how long it stays.</summary>
        public int prompt = -1;
        public float promptLeft, promptWait = 1.2f;
        /// <summary>The stick's last length, for a flick of the stick counting as a swipe.</summary>
        public float stickPrev;
    }

    public sealed partial class FightSim
    {
        public static string SubStyleName(SubStyle s) => s switch
        {
            SubStyle.Roll => "ROLL & LOCK", SubStyle.Trace => "TRACE THE GRIP", SubStyle.Pressure => "GRIP PRESSURE", _ => "TIMING NEEDLE"
        };

        /// <summary>The battle each touch layout plays unless the player picks another in Settings.</summary>
        public static SubStyle DefaultSubStyle(string scheme) => scheme switch
        {
            "wheel" => SubStyle.Roll, "swipe" => SubStyle.Trace, "diamond" => SubStyle.Pressure, _ => SubStyle.Needle
        };

        /// <summary>The player's gauge takes the player's style; the CPU's stays the needle.</summary>
        void SetupStyle(SubmissionState hs)
        {
            var gg = hs.gauge[0];
            gg.style = config.subStyle;
            switch (gg.style)
            {
                case SubStyle.Roll:
                    gg.width = Mathf.Clamp(gg.width * 1.35f, .14f, .36f);
                    gg.gold = Rand; gg.needle = Mathf.Repeat(gg.gold + .5f, 1f); gg.speed = .09f + Rand * .04f; gg.dir = Rand < .5f ? -1f : 1f;
                    break;
                case SubStyle.Trace:
                    NewPath(gg, 3);
                    break;
                case SubStyle.Pressure:
                    gg.width = Mathf.Clamp(gg.width * 1.6f, .18f, .42f);
                    gg.gold = .55f; gg.pressure = 0f; gg.prompt = -1; gg.promptWait = .9f + Rand * .6f;
                    break;
            }
        }

        void NewPath(GripGauge gg, int len)
        {
            gg.pathLen = Mathf.Clamp(len, 2, gg.path.Length); gg.pathAt = 0;
            for (int k = 0; k < gg.pathLen; k++)
            {
                int d;
                do d = 1 + (int)(Rand * 4f) % 4; while (k > 0 && d == gg.path[k - 1]); // never the same arrow twice in a row
                gg.path[k] = d;
            }
        }

        /// <summary>One tick of the player's grip battle in a style that is not the needle. True if it was handled.</summary>
        bool StyleInput(FighterState s, in FighterCommand c, FighterState o, SubmissionState hs)
        {
            var gg = hs.gauge[s.index];
            if (gg.style == SubStyle.Needle || hs.tapAt >= 0f) return false;
            var og = hs.gauge[o.index];
            bool att = s.index == hs.attacker;
            float gain = att ? 1f : 1.1f; // fighting for your life counts a little more, as with the needle
            gg.lockout = Mathf.Max(0f, gg.lockout - Dt);
            switch (gg.style)
            {
                case SubStyle.Roll:
                {
                    // the gold arc drifts round the ring, faster as the bar fills, and now and then turns back
                    gg.gold = Mathf.Repeat(gg.gold + gg.dir * (gg.speed + gg.fill * .0012f) * Dt, 1f);
                    if (Rand < .35f * Dt) gg.dir = -gg.dir;
                    float m = c.move.magnitude;
                    if (m > .5f)
                    {
                        float target = Mathf.Repeat(Mathf.Atan2(c.move.x, c.move.y) / (2f * Mathf.PI), 1f);
                        float diff = Mathf.DeltaAngle(gg.needle * 360f, target * 360f) / 360f;
                        gg.needle = Mathf.Repeat(gg.needle + Mathf.Clamp(diff, -2.2f * Dt, 2.2f * Dt), 1f); // a thumb rolls round; it doesn't jump
                    }
                    bool inGold = m > .5f && Mathf.Abs(Mathf.DeltaAngle(gg.needle * 360f, gg.gold * 360f)) / 360f <= gg.width * .5f;
                    gg.last = inGold ? 1 : 0;
                    if (inGold)
                    {
                        gg.fill = Mathf.Min(100f, gg.fill + 29f * gain * Dt);
                        og.fill = Mathf.Max(0f, og.fill - 4f * Dt);
                        s.stamina = Mathf.Max(0f, s.stamina - 1.2f * Dt);
                        gg.since += Dt;
                        if (gg.since >= .35f) { gg.since = 0f; gg.taps++; gg.good++; Emit(att ? FightEventType.SubCrank : FightEventType.SubDefend, s.index, o.index, damage: gg.fill / 100f); }
                    }
                    else gg.fill = Mathf.Max(0f, gg.fill - 3f * Dt);
                    gg.width = Mathf.Max(.11f, gg.width - .004f * Dt * (inGold ? 1f : 0f)); // it closes in as he fights
                    return true;
                }
                case SubStyle.Trace:
                {
                    int flick = c.flick;
                    float m = c.move.magnitude;
                    if (flick == 0 && m > .8f && gg.stickPrev < .45f) // a flick of the stick counts as a swipe (keys, gamepads, the stick)
                        flick = Mathf.Abs(c.move.x) > Mathf.Abs(c.move.y) ? (c.move.x > 0 ? 2 : 4) : (c.move.y > 0 ? 1 : 3);
                    gg.stickPrev = m;
                    gg.since += Dt;
                    if (flick == 0 || gg.lockout > 0f) return true;
                    gg.taps++;
                    if (flick == gg.path[gg.pathAt])
                    {
                        gg.pathAt++; gg.last = 1;
                        if (gg.pathAt >= gg.pathLen)
                        {
                            float quick = Mathf.Clamp01(1.6f - gg.since * .5f); // a clean, quick trace gives the most
                            gg.fill = Mathf.Min(100f, gg.fill + (20f + 12f * quick) * gain);
                            og.fill = Mathf.Max(0f, og.fill - 7f);
                            gg.good++; s.stamina = Mathf.Max(0f, s.stamina - 2f);
                            Emit(att ? FightEventType.SubCrank : FightEventType.SubDefend, s.index, o.index, damage: gg.fill / 100f);
                            NewPath(gg, gg.pathLen + 1);
                            gg.since = 0f;
                        }
                    }
                    else
                    {
                        gg.fill = Mathf.Max(0f, gg.fill - 7f); gg.last = -1; gg.lockout = .35f; gg.pathAt = 0;
                        s.stamina = Mathf.Max(0f, s.stamina - 2.5f);
                        Emit(FightEventType.SubSlip, s.index, o.index);
                    }
                    return true;
                }
                case SubStyle.Pressure:
                {
                    // BLOCK held squeezes; let go and it eases. The green band wanders a little.
                    gg.pressure = Mathf.MoveTowards(gg.pressure, c.block ? 1f : 0f, (c.block ? .85f : 1.1f) * Dt);
                    gg.gold = Mathf.Clamp(gg.gold + Mathf.Sin(hs.timer * 1.7f + s.index) * .06f * Dt, gg.width * .5f + .05f, 1f - gg.width * .5f - .05f);
                    float off = gg.pressure - gg.gold;
                    bool green = Mathf.Abs(off) <= gg.width * .5f;
                    gg.last = green ? 1 : 0;
                    if (green)
                    {
                        gg.fill = Mathf.Min(100f, gg.fill + 19f * gain * Dt);
                        og.fill = Mathf.Max(0f, og.fill - 4f * Dt);
                        gg.since += Dt;
                        if (gg.since >= .5f) { gg.since = 0f; gg.taps++; gg.good++; Emit(att ? FightEventType.SubCrank : FightEventType.SubDefend, s.index, o.index, damage: gg.fill / 100f); }
                    }
                    if (off > gg.width * .5f) s.stamina = Mathf.Max(0f, s.stamina - 7f * Dt); // squeezing too hard gasses him
                    // the button that pops up: hit it for a jump in the bar, the wrong one slips
                    if (gg.prompt < 0) { gg.promptWait -= Dt; if (gg.promptWait <= 0f) { gg.prompt = (int)(Rand * 4f) % 4; gg.promptLeft = .95f; } }
                    else
                    {
                        gg.promptLeft -= Dt;
                        int hit = c.jab ? 0 : c.cross ? 1 : c.hook ? 2 : c.uppercut ? 3 : -1;
                        if (hit >= 0 && gg.lockout <= 0f)
                        {
                            gg.taps++;
                            if (hit == gg.prompt)
                            {
                                gg.fill = Mathf.Min(100f, gg.fill + 16f * gain); og.fill = Mathf.Max(0f, og.fill - 6f); gg.good++; gg.last = 1;
                                Emit(att ? FightEventType.SubCrank : FightEventType.SubDefend, s.index, o.index, damage: gg.fill / 100f);
                            }
                            else { gg.fill = Mathf.Max(0f, gg.fill - 6f); gg.lockout = .3f; gg.last = -1; Emit(FightEventType.SubSlip, s.index, o.index); }
                            gg.prompt = -1; gg.promptWait = .8f + Rand * .7f;
                        }
                        else if (gg.promptLeft <= 0f) { gg.prompt = -1; gg.promptWait = .7f + Rand * .6f; }
                    }
                    return true;
                }
            }
            return false;
        }
    }
}
