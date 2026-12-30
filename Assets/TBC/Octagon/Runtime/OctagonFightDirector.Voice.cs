using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 014: when the announcer and the referee speak on a fight night (the words are in Docs/Announcer-Script.md, the recordings
    /// in Resources/Octagon/Voice/). The bout and the red corner as they walk out, the blue corner as they do; the round, the referee's
    /// "fight", ten seconds left, the bell; a knockdown, a fighter badly hurt, a takedown, a hold and its escape, every finish; the doctor
    /// and the verdict (OctagonFightDirector.Officials and .Verdict). Nothing is said in training or behind the menu.
    /// </summary>
    public sealed partial class OctagonFightDirector
    {
        /// <summary>The walkout's billing ("LIGHTWEIGHT MAIN EVENT", a career fight's own).</summary>
        string voiceBout = "";
        float voiceClock = -1f;
        readonly bool[] voiceHurt = new bool[2];
        /// <summary>A fighter is badly hurt above this daze (the HUD says HURT) and can be again once it has fallen under the second.</summary>
        const float VoiceHurtOver = 60f, VoiceHurtReset = 30f;

        /// <summary>The walkout: the bout's line and the red corner (corner 0) as they come out, the blue corner as they do.</summary>
        void VoiceIntro(int corner)
        {
            if (voice == null || Sim == null || Sim.config.training) return;
            string name = Announcer.Name(Sim.f[corner].def);
            if (corner != 0) { voice.Say(Announcer.IntroBlue, name); return; }
            string open = titleFight ? Announcer.TitleFight : MainEventBilling(voiceBout) ? Announcer.MainEvent : null;
            if (open != null) voice.Say(open, Announcer.IntroRed, name);
            else voice.Say(Announcer.IntroRed, name);
        }

        void ResetVoice() { voiceClock = -1f; voiceHurt[0] = voiceHurt[1] = false; }

        static bool MainEventBilling(string bout) =>
            !string.IsNullOrEmpty(bout) && bout.IndexOf("MAIN EVENT", System.StringComparison.OrdinalIgnoreCase) >= 0
            && bout.IndexOf("CO-MAIN", System.StringComparison.OrdinalIgnoreCase) < 0;

        /// <summary>Every tick of a fight: ten seconds left in the round; a fighter badly hurt (once, until they recover).</summary>
        ClinchState pinnedCalled; // Build 017: the clinch the "pinned" call was made for

        void VoiceTick(bool attract)
        {
            if (voice == null || attract || Sim.config.training) { voiceClock = -1f; return; }
            bool fighting = Sim.phase == FightPhase.Fighting;
            if (fighting && voiceClock > 10f && Sim.clock <= 10f && Sim.clock > 0f) voice.Chime(Announcer.TenSeconds);
            // Build 017: two seconds pinned on the fence (once a clinch), and the crowd leans in while he is stuck there
            if (fighting && Sim.clinch != null && FightSim.Pinned(Sim.clinch))
            {
                crowd.Pressure(Time.deltaTime);
                if (Sim.clinch != pinnedCalled && Sim.clinch.timer > 2f) { pinnedCalled = Sim.clinch; voice.Chime(Announcer.CagePinned); }
            }
            voiceClock = fighting ? Sim.clock : -1f;
            for (int i = 0; i < 2; i++)
            {
                var s = Sim.f[i];
                if (!voiceHurt[i] && fighting && s.daze > VoiceHurtOver && s.mode != FighterMode.Knockdown && s.mode != FighterMode.KO)
                {
                    voiceHurt[i] = true;
                    voice.Chime(Announcer.Rocked);
                }
                else if (voiceHurt[i] && s.daze < VoiceHurtReset) voiceHurt[i] = false;
            }
        }

        /// <summary>The fight's events, as ProcessEvents shows them.</summary>
        void VoiceEvent(FightEvent e)
        {
            if (voice == null || Sim.config.training) return;
            var r = Sim.result;
            switch (e.type)
            {
                case FightEventType.RoundStart: voice.Say(Announcer.Round(Sim.round, Sim.config.rounds)); break;
                // the bell (and after a doctor's check): the referee waits for the round call or FIGHT ON to finish (1.4 s after "round two"
                // might cut "this is the final round" short)
                case FightEventType.Callout: if (e.text == "FIGHT!") voice.After(Announcer.RefFight); else if (e.text == "TAKES HIS BACK ON THE FENCE!") voice.Chime(Announcer.CageBack); break; // Build 017: the back on the fence
                case FightEventType.RoundEnd: voice.Say(Sim.round >= Sim.config.rounds ? Announcer.FinalBell : Announcer.EndOfRound); break;
                case FightEventType.FightEnd: if (e.attacker < 0) voice.After(Announcer.Draw); break; // (a winner is named by the verdict)
                case FightEventType.Knockdown: voice.Say(Announcer.Knockdown); break;
                case FightEventType.KO:
                    voice.Say(r != null && r.method == FightMethod.TKO ? Announcer.TKO : r != null && r.flash ? Announcer.FlashKO : Announcer.KO);
                    break;
                case FightEventType.TKO: voice.Say(Announcer.RefStop, Announcer.TKO); break; // the referee waves it off
                case FightEventType.TakedownLanded: voice.Chime(e.text != null && e.text.Contains("FENCE") ? Announcer.CageSlam : Announcer.Takedown); break; // Build 017
                case FightEventType.ClinchReversal: if (e.text != null && e.text.Contains("SWITCHES")) voice.Chime(Announcer.CageReversal); break;
                case FightEventType.SubAttempt: voice.Say(Announcer.SubAttempt); break;
                case FightEventType.SubEscape: voice.Say(Announcer.Escape); break;
                case FightEventType.SubTap: voice.Say(Announcer.Tap); break;
            }
        }

        // ------------------------------------------------------------ tests
        /// <summary>CI: an event of the fight as the announcer hears it.</summary>
        public void DebugVoiceEvent(FightEventType type, int attacker = 0, string text = null) =>
            VoiceEvent(new FightEvent { type = type, attacker = attacker, defender = attacker >= 0 ? 1 - attacker : -1, text = text });
    }
}
