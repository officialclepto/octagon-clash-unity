using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 017: the fence in the fight. A back pinned on it (in the clinch, walking up it, a head against it on the mat) pushes the
    /// chain-link out; a body driven into it, a takedown or a knockdown by it slams it, and it rattles with a little shake of the camera.
    /// </summary>
    public sealed partial class OctagonFightDirector
    {
        FenceFlex fence;
        readonly List<FenceFlex.Contact> fenceContacts = new List<FenceFlex.Contact>();
        readonly Vector3[] fencePrev = new Vector3[2];
        readonly float[] fenceQuiet = new float[2];
        bool fencePrevOk;

        /// <summary>Labs.</summary>
        public FenceFlex DebugFence => fence;
        public int FenceSlams { get; private set; }

        static Vector3 OnFence(Vector3 at, float height)
        {
            int side = 0; float most = float.MinValue;
            for (int i = 0; i < 8; i++) { float d = Vector3.Dot(CombatGeometry.Flat(at), FightSim.WallNormal(i)); if (d > most) { most = d; side = i; } }
            Vector3 n = FightSim.WallNormal(side);
            Vector3 p = CombatGeometry.Flat(at) + n * (Arena.FenceApothem - Vector3.Dot(CombatGeometry.Flat(at), n));
            return p + Vector3.up * height;
        }

        void UpdateFence(float dt)
        {
            if (arena == null || Sim == null) return;
            if (fence == null) fence = new FenceFlex(arena);
            fenceContacts.Clear();
            var cl = Sim.clinch; var g = Sim.ground;
            for (int i = 0; i < 2; i++)
            {
                var s = view[i];
                float wd = FightSim.WallDistance(s.pos), press = 0f, height = 1.05f * s.Scale;
                if (cl != null && s.role == GrappleRole.Controlled) press = Mathf.InverseLerp(.35f, 1f, cl.pressCage) * (cl.leaning ? 1.25f : .85f);
                else if (g != null && g.position == GroundPosition.WallWalk && s.role == GrappleRole.Bottom) { press = .75f; height = Mathf.Lerp(.45f, 1.0f, s.upright) * s.Scale; }
                else if (g != null && s.role == GrappleRole.Bottom)
                {
                    Vector3 head = s.pos + g.axis * (.58f * s.Scale);
                    if (FightSim.WallDistance(head) < .45f) { fenceContacts.Add(new FenceFlex.Contact { point = OnFence(head, .25f), press = .35f }); continue; }
                }
                else if (!s.IsDown && wd < .12f) press = .3f; // backed all the way onto it
                if (press > 0f) fenceContacts.Add(new FenceFlex.Contact { point = OnFence(s.pos, height), press = press });

                // a body driven into it
                fenceQuiet[i] = Mathf.Max(0f, fenceQuiet[i] - dt);
                if (fencePrevOk && dt > 1e-4f && state != AppState.Replay)
                {
                    Vector3 v = CombatGeometry.Flat(s.pos - fencePrev[i]) / dt;
                    int side = 0; float most = float.MinValue;
                    for (int k = 0; k < 8; k++) { float d = Vector3.Dot(CombatGeometry.Flat(s.pos), FightSim.WallNormal(k)); if (d > most) { most = d; side = k; } }
                    float toward = Vector3.Dot(v, FightSim.WallNormal(side));
                    if (wd < .3f && toward > 1.1f && toward < 12f && fenceQuiet[i] <= 0f) FenceSlam(OnFence(s.pos, height), toward);
                }
                fencePrev[i] = s.pos;
            }
            fencePrevOk = true;
            fence.Update(dt, fenceContacts);
        }

        void FenceSlam(Vector3 at, float speed)
        {
            fence?.Slam(at, speed);
            FenceSlams++;
            for (int i = 0; i < 2; i++) if ((CombatGeometry.Flat(view[i].pos) - CombatGeometry.Flat(at)).magnitude < 1.2f) fenceQuiet[i] = .5f;
            float k = Mathf.Clamp01(speed / 5f);
            sfx?.Fence(.3f + .6f * k, FightAudio.Pan(cam, at));
            if (state == AppState.Fight) fcam.Shake(.012f + .03f * k);
            arena.crowd.Excite(.15f + .35f * k);
            if (state == AppState.Fight) crowd?.FenceSlam(k);
        }

        /// <summary>The fight's own moments by the fence: a clinch tied up on it, a takedown against it, a man dropped by it.</summary>
        void FenceEvent(FightEvent e)
        {
            if (e.defender < 0 || e.defender > 1 || Sim == null) return;
            var s = Sim.f[e.defender];
            if (FightSim.WallDistance(s.pos) > .55f) return;
            switch (e.type)
            {
                case FightEventType.TakedownLanded: FenceSlam(OnFence(s.pos, .55f), 4.5f); break;
                case FightEventType.Knockdown: FenceSlam(OnFence(s.pos, .8f), 5f); break;
                case FightEventType.ClinchStart: FenceSlam(OnFence(s.pos, 1.05f), 2.6f); break;
                case FightEventType.ClinchReversal: if (e.text != null && e.text.Contains("SWITCHES")) FenceSlam(OnFence(Sim.f[e.defender].pos, 1.05f), 3.2f); break;
            }
        }
    }
}
