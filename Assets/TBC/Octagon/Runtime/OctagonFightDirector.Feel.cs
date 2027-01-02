using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 019: the danger warning. When the player is close to being finished (low health, or dazed past the point where a clean shot
    /// drops him), a heartbeat sounds, the edge of the screen glows red with it and the phone beats once per beat. It quickens as the
    /// danger grows. It turns on below one line and only off again above a higher one, so it never flickers while health hovers
    /// near the line. Only for a human in the red corner, in a real fight (not training, not the CPU-vs-CPU watch).
    /// </summary>
    public sealed partial class OctagonFightDirector
    {
        /// <summary>On at or below <see cref="DangerHpOn"/> health or at or above <see cref="DangerDazeOn"/> daze; off again only above both exit lines.
        /// A knockout needs health under 22 with full daze, and a hard hit takes 8 to 16: the warning comes one or two hits before it.</summary>
        public const float DangerHpOn = 30f, DangerHpOff = 36f, DangerDazeOn = 70f, DangerDazeOff = 55f;
        bool danger;
        float beatIn;
        public bool DebugDanger => danger;
        public int DebugBeats { get; private set; }

        // ------------------------------------------------------------ the warm-up
        /// <summary>Frames of the title screen spent drawing each fight effect once behind the opaque title picture: blood, sweat, the canvas puff,
        /// a stain, the impact star, the crowd's camera flashes, the exposure flash and the rocked grade. A phone prepares a shader the first time
        /// it draws it, and that used to be the first hard hit, the first blood or the first knockdown of the first fight.</summary>
        public const int WarmFrames = 4;
        int warmed;
        public int DebugWarmed => warmed;
        /// <summary>CI: the title screen's warm-up frames, one after another, and the look's rocked grade after them.</summary>
        public float DebugWarmUp() { warmed = 0; for (int k = 0; k <= WarmFrames + 1; k++) WarmUpEffects(); return look.RockedTarget; }

        void WarmUpEffects()
        {
            if (warmed > WarmFrames || state != AppState.Menu || fe != "title") return;
            warmed++;
            var t = cam.transform;
            Vector3 p = t.position + t.forward * 2.6f, dir = -t.forward + t.right * .3f;
            if (warmed <= WarmFrames - 1)
            {
                bool blood = fightFx.Blood;
                fightFx.Blood = true; // the blood shaders too, whatever the setting
                fightFx.Sweat(p, dir, 1f);
                fightFx.BloodBurst(p, dir, 1f);
                fightFx.CanvasPuff(new Vector3(p.x, 0f, p.z), 1f);
                fightFx.Blood = blood;
                fightFx.Excite(.4f);
                fx.Spawn(p, 1f, Color.white);
                look.Flash(1f); look.Rocked(1f); look.Hit(1f);
            }
            else
            {
                look.Rocked(0f);
                fightFx.ClearCanvas(); // the stain goes: it was never seen
            }
        }

        /// <summary>The hysteresis alone (tests feed it a health trace).</summary>
        public static bool DangerNext(bool was, float hp, float daze) =>
            was ? !(hp >= DangerHpOff && daze <= DangerDazeOff) : hp <= DangerHpOn || daze >= DangerDazeOn;

        void UpdateDanger(float dt)
        {
            var f = Sim.f[0];
            bool live = brainA == null && state == AppState.Fight && Sim.phase == FightPhase.Fighting && f.Alive && !Sim.config.training;
            danger = live && DangerNext(danger, f.hp, f.daze);
            float k = danger ? Mathf.Clamp01(Mathf.Max(Mathf.InverseLerp(DangerHpOn, 8f, f.hp), Mathf.InverseLerp(DangerDazeOn, 100f, f.daze))) : 0f;
            hud.Danger(danger ? .35f + .65f * k : 0f);
            if (!danger) { beatIn = 0f; return; }
            beatIn -= dt;
            if (beatIn > 0f) return;
            beatIn += Mathf.Lerp(1.2f, .75f, k); // about 50 to 80 a minute
            if (beatIn < 0f) beatIn = 0f;
            sfx.Heartbeat(.35f + .4f * k);
            Haptics.Play(HapticKind.Light);
            hud.DangerBeat();
            DebugBeats++;
        }

        // ------------------------------------------------------------ Build 019: the corner coach
        readonly CornerCoach coach = new CornerCoach();
        /// <summary>The coach watches the player's own fights: not CPU vs CPU, the tutorial, training or a camp drill, and not with COACH TIPS off.</summary>
        bool CoachOn => Comfort.Tips && brainA == null && !Sim.config.training && !careerDrill && !firstNight && state == AppState.Fight;
        public CornerCoach DebugCoach => coach;

        void UpdateCoach(float dt)
        {
            if (!CoachOn || Sim.phase == FightPhase.Over) { if (coach.Showing != null) { coach.Hide(); hud.CoachHide(); } return; }
            if (coach.Tick(Sim, dt)) hud.CoachShow(coach.Showing);
        }
    }
}
