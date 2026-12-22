using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 007 walkouts. With the owner's arena in the build each fighter walks down their ramp from the screen stage
    /// under a follow spot, with their lower third (record, division, hometown); then the full tale of the tape over the
    /// crane shot in the cage. A tap goes to the next part; SKIP (or pause / Esc / Start / Backspace) starts the fight.
    /// Without the venue models (or the walking clip) the Build 004 in-cage walkout plays instead.
    /// The walk clip strides on the spot, so each fighter is moved at the speed his own planted foot slides back.
    /// </summary>
    public sealed partial class OctagonFightDirector
    {
        const float WalkPart = 5.6f, TapePart = 4.8f, WalkStartAlong = .65f;
        /// <summary>Seconds of the wide shot (with the event title) before the cut to the leading camera.</summary>
        public const float WideShot = 2.1f;
        const float WalkRate = .8f; // the owner's walk is brisk (about 1.7 m/s): slowed to a walkout stride
        bool rampWalk;
        int walkPart;
        float partT;
        readonly float[] walkPace = { 1.3f, 1.3f };
        readonly bool[] walking = new bool[2];
        readonly Vector3[] walkPos = new Vector3[2];
        readonly float[] walkYaw = new float[2];

        /// <summary>CI: each corner's walking speed (m/s), from the walk clip and the size of the body.</summary>
        public float DebugWalkPace(int corner) => walkPace[corner];
        public int DebugWalkPart => rampWalk ? walkPart : -1;

        bool BeginRampWalkout()
        {
            var lib = OctagonAnimLibrary.Load();
            var walk = lib != null ? lib.Clip(AnimatedFighterRig.WalkClip) : null;
            rampWalk = arena != null && arena.venue != null && walk != null && views[0] != null && views[1] != null;
            if (!rampWalk) return false;
            for (int i = 0; i < 2; i++)
            {
                float pace = views[i].WalkPace(walk) * WalkRate;
                float room = (Venue.Length(Venue.Walk[i]) - WalkStartAlong - .05f) / WalkPart; // a long-legged walker still has ramp left at the end
                walkPace[i] = Mathf.Min(pace > .5f ? pace : 1.3f * Sim.f[i].Scale, room);
            }
            walkPart = -1;
            NextWalkPart();
            return true;
        }

        void NextWalkPart()
        {
            DropBelt();
            walkPart++;
            partT = 0;
            for (int i = 0; i < 2; i++) walking[i] = walkPart == i;
            if (walkPart < 2) VoiceIntro(walkPart); // Build 014: the announcer calls each corner out
            // the blue corner waits backstage while the red corner walks; the cage is empty behind the tale of the tape, which has
            // its own pictures of both
            views[1].SetHidden(walkPart != 1);
            views[0].SetHidden(walkPart == 2);
            arena.crowd?.Excite(walkPart < 2 ? 1.2f : .6f);
            fightFx.Excite(walkPart < 2 ? .5f : .7f);
            if (walkPart == 2) { sfx.Boom(.7f); fightFx.CutShow(); }
            else fightFx.Stage(walkPart == 0 ? FightFx.RedLight : FightFx.BlueLight, Venue.Walk[walkPart][0], CombatGeometry.Flat(Venue.Walk[walkPart][1] - Venue.Walk[walkPart][0]).normalized);
        }

        void UpdateRampWalkout(float dt)
        {
            walkT += dt; partT += dt;
            var touch = hud.Touch;
            bool skipAll = partT > .25f && (input.PausePressed || input.BackPressed || touch.skipAll);
            bool next = !skipAll && partT > .45f && (input.ConfirmPressed || input.Any || touch.tap);
            if (skipAll) { EndRampWalkout(true); return; } // Build 014: SKIP goes past the face-off too
            float partLen = walkPart < 2 ? WalkPart : TapePart;
            if (next || partT >= partLen)
            {
                if (walkPart >= 2) { EndRampWalkout(); return; }
                NextWalkPart();
            }

            int w = walkPart < 2 ? walkPart : -1;
            for (int i = 0; i < 2; i++)
                if (i == w) views[i].Walk(partT * WalkRate, WalkActAt(i, partT), partT <= dt + 1e-4f);
                else views[i].Override(null, partT);
            if (w >= 0)
            {
                var path = Venue.Walk[w];
                float along = WalkStartAlong + walkPace[w] * partT;
                walkPos[w] = Venue.Along(path, along, out var dir);
                walkYaw[w] = Mathf.Atan2(dir.x, dir.z);
                fcam.walker = w;
                fcam.walkEnd = path[path.Length - 1];
                // the leading camera: 2.7 m ahead, never more than 0.4 m past the foot of the ramp (the cage stage is there)
                float lead = Mathf.Clamp(Venue.Length(path) + .4f - along, 1.6f, 2.7f);
                fcam.walkLead = Venue.AlongPast(path, along + lead);
                var spot = arena.followSpot;
                if (spot != null)
                {
                    // from the rig high over the cage, down the ramp onto the fighter
                    Vector3 on = walkPos[w] + Vector3.up * 1.1f;
                    spot.enabled = true; spot.intensity = Arena.FollowSpotPower;
                    spot.transform.position = new Vector3(on.x * .3f, 8.8f, on.z * .3f);
                    spot.transform.LookAt(on);
                }
            }
            else if (arena.followSpot != null) arena.followSpot.enabled = false;

            hud.UpdateWalkout(walkPart, partT, partLen);
            hud.UpdateBroadcastOnly(dt);
            var shot = w >= 0 ? (partT < WideShot ? FightCamera.Shot.WalkWide : FightCamera.Shot.WalkTrack) : FightCamera.Shot.Intro;
            float shotTime = w >= 0 && partT >= WideShot ? partT - WideShot : partT;
            RenderWorld(dt, shot, shotTime);
            if (w >= 0 && belt == null && Sim.f[w].def.champion) WearBelt(w); // the champion walks out with the belt on
        }

        /// <summary>What each corner does on the way to the cage: the wide shot has room for raised arms, the closer tracking
        /// shot for the gloves knocked together and a look at the stands.</summary>
        static AnimatedFighterRig.WalkAct WalkActAt(int corner, float t)
        {
            float Beat(float from, float to, float ease) => CombatGeometry.Smooth((t - from) / ease) * CombatGeometry.Smooth((to - t) / ease);
            var act = new AnimatedFighterRig.WalkAct();
            // red raises one fist, blue both arms; two small pumps while they are up
            float up = Beat(.45f, 2.0f, .45f) * (1f - .09f * (1f - Mathf.Cos((t - .9f) * Mathf.PI * 2f / .36f)) * .5f);
            act.fistR = up;
            if (corner == 1) act.fistL = up;
            float tap = corner == 0 ? 2.75f : 3.7f, look = corner == 0 ? 4.35f : 2.45f;
            act.tap = Beat(tap, tap + 1.35f, .34f);
            act.tapGap = .085f + .085f * Mathf.Abs(Mathf.Cos((t - tap - .34f) * Mathf.PI / .24f)); // three knocks
            act.glance = (corner == 0 ? 24f : -24f) * Beat(look, look + 1.1f, .35f);
            return act;
        }

        /// <param name="all">SKIP: straight into the fight, without the face-off.</param>
        void EndRampWalkout(bool all = false)
        {
            rampWalk = false;
            walking[0] = walking[1] = false;
            DropBelt();
            for (int i = 0; i < 2; i++) { views[i].Override(null, 0); views[i].SetHidden(false); }
            if (arena?.followSpot != null) arena.followSpot.enabled = false;
            fightFx.CutShow();
            if (all) BeginFight(); else BeginFaceOff(); // Build 014
        }

        /// <summary>RenderWorld hook: a walking fighter is drawn on their ramp, not at the corner.</summary>
        void ApplyWalkers()
        {
            for (int i = 0; i < 2; i++)
                if (walking[i]) { view[i].pos = walkPos[i]; view[i].yaw = walkYaw[i]; }
        }

        /// <summary>Lab: jump the ramp walkout to a part and time (renders one frame).</summary>
        public void DebugRampWalkout(int part, float t, float dt)
        {
            if (!rampWalk) return;
            while (walkPart < part) NextWalkPart();
            partT = Mathf.Max(0, t - dt);
            UpdateRampWalkout(dt);
            fightFx.Update(dt, cam);
        }
    }
}
