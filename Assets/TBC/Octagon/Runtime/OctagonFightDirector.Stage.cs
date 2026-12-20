using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 007: the create-a-fighter stage. The fighter being made stands in the cage next to the menu, wearing every choice
    /// as it is made: full body by default, close on the head for the hair rows, at the waist for the shorts rows, in the fight
    /// stance for STANCE and STYLE. They turn slowly by themselves; a drag or the right stick turns them by hand. The finished
    /// fighter is photographed for the career screens.
    /// </summary>
    public sealed partial class OctagonFightDirector
    {
        const string PreviewId = "career_preview";
        float stageT, stageYaw;
        bool stageFresh, stageHands;
        string stageView = "";

        bool PreviewUp => Sim != null && views[0] != null && views[1] != null && Sim.f[0].def != null && Sim.f[0].def.id == PreviewId;
        bool StageOn => state == AppState.Menu && fe == "career" && (cs == CScreen.Create || cs == CScreen.Attributes || cs == CScreen.Look) && spec != null && PreviewUp;
        float StageFace => Mathf.Atan2(fcam.stageSide.x, fcam.stageSide.z) * Mathf.Rad2Deg;

        /// <summary>Builds the fighter being created. The first call sets up the stage; after that only the fighter is swapped, so
        /// the camera and the turn carry on.</summary>
        void PreviewCreated()
        {
            if (spec == null) return;
            var def = new FighterDef
            {
                id = PreviewId, name = (string.IsNullOrEmpty(spec.last) ? spec.first : spec.last).ToUpperInvariant(), nickname = spec.nickname,
                model = spec.model, portrait = spec.model, altModel = "", height = CareerData.BodyHeight(spec.model), stance = spec.stance,
                fullName = (spec.first + " " + spec.last).Trim().ToUpperInvariant(), hometown = spec.hometown, placeholderIdentity = true,
            };
            CareerEngine.ApplyLook(def, spec.hair, spec.hairColor, spec.shorts, spec.trim, spec.shortsStyle);
            Data.SetRuntimeFighter(def, Data.Style(spec.style));
            var c = MakeConfig(true);
            c.fighterA = def.id;
            if (c.fighterB == def.id || string.IsNullOrEmpty(c.fighterB)) c.fighterB = Data.fighters[0].id;
            if (PreviewUp)
            {
                Sim = new FightSim(Data, c);
                views[0].Destroy();
                views[0] = new FighterView(transform, Sim.f[0].def, mats, true);
                for (int i = 0; i < 2; i++) { prev[i].CopyFrom(Sim.f[i]); view[i].CopyFrom(Sim.f[i]); }
                if (views[0].rig != null && views[1].rig != null) { views[0].rig.Opponent = views[1].rig; views[1].rig.Opponent = views[0].rig; }
                views[0].poser.Snap();
            }
            else
            {
                BuildFight(c, true);
                stageT = 0; stageYaw = StageFace + 14f; stageHands = false; stageView = "";
            }
            stageFresh = true;
            attractP = -1; // the main menu rebuilds its own pair on the way back
        }

        void RenderStage(float dt)
        {
            stageT += dt;
            int k = cFocus[(int)cs];
            string row = (cs == CScreen.Create || cs == CScreen.Look) && k >= 0 && k < cIds.Count ? cIds[k] : "";
            string shown = row == "hair" || row == "haircolor" ? "hair" : row == "shorts" || row == "shortsstyle" || row == "trim" ? "shorts"
                : row == "stance" || row == "style" ? "guard" : "";
            if (shown != stageView) { stageView = shown; stageHands = false; }

            float turn = hud.TakeStageTurn();
            var pad = Gamepad.current;
            if (pad != null) { float rx = pad.rightStick.ReadValue().x; if (Mathf.Abs(rx) > .2f) turn -= rx * 170f * dt; }
            if (Mathf.Abs(turn) > 1e-3f) { stageHands = true; stageYaw += turn; } // stays where the player leaves it until they look at something else
            else if (!stageHands)
            {
                float swing = shown == "hair" ? 78f : shown == "shorts" ? 62f : 24f;
                stageYaw = Mathf.LerpAngle(stageYaw, StageFace + 14f + swing * Mathf.Sin(stageT * .55f), 1f - Mathf.Exp(-3.5f * dt));
            }

            for (int i = 0; i < 2; i++) { view[i].CopyFrom(Sim.f[i]); view[i].vel = Vector3.zero; }
            view[0].pos = Vector3.zero; view[0].yaw = stageYaw * Mathf.Deg2Rad;
            view[1].pos = view[0].Forward * 2.4f; view[1].yaw = view[0].yaw + Mathf.PI;
            views[1].SetHidden(true);
            if (shown == "guard") views[0].Override(null, 0); else views[0].Stand(stageT, stageFresh);
            stageFresh = false;
            views[0].Render(view[0], view[1], null, dt);
            views[0].SetSweat(.1f);

            float h = Sim.f[0].def.height;
            fcam.stageArea = hud.CareerStageArea(cam.aspect);
            if (shown == "hair") { fcam.stageLow = h - .70f; fcam.stageHigh = h + .20f; fcam.stageWide = .80f; }
            else if (shown == "shorts") { fcam.stageLow = h * .22f; fcam.stageHigh = h * .74f; fcam.stageWide = 1f; }
            else { fcam.stageLow = -.07f; fcam.stageHigh = h + .16f; fcam.stageWide = 1.15f; }
            fcam.Update(view[0], view[1], null, dt, FightCamera.Shot.Stage);
            if (fcam.JustCut) look.CameraCut();
            arena.UpdateFenceFade(cam.transform.position, Vector3.zero);
            look.Update(dt, Vector3.up * ((fcam.stageLow + fcam.stageHigh) * .5f), true, 12f);
        }

        // ------------------------------------------------------------ pictures of created fighters
        /// <summary>The picture the career screens show for the player: their own fighter when there is one, else the stock body
        /// (a career from before Build 007 has the stock picture's bare head until CHANGE LOOK takes a new one).</summary>
        string MePortrait => hud.HasPortrait(CareerMeId) ? CareerMeId : career.Me.model;

        /// <summary>Fighter i stands relaxed for a head-and-chest picture, or in the fight stance for a full-body one, then goes back
        /// to what they were doing on the next frame. The red corner looks to the right, the blue corner to the left: at each
        /// other on the tape.</summary>
        Texture2D Photograph(int i, bool full = false, float turn = -1f)
        {
            var v = views[i];
            if (v?.rig == null || Sim == null) return null;
            if (full) { v.Override(null, 0); v.poser.Snap(); }
            else v.Stand(1.1f, true);
            for (int k = 0; k < (full ? 20 : 1); k++) v.Render(view[i], view[1 - i], null, 1f / 30f); // the guard needs a moment to come up
            var picture = PortraitBooth.Shoot(v, Sim.f[i].def.height, full, i == 0, turn);
            v.Override(null, 0);
            return picture;
        }

        /// <summary>Tools: the full-body picture of a fighter in the current fight.</summary>
        public Texture2D DebugPosePicture(int i) => Photograph(i, true, 20f);

        /// <summary>The career's fighter, photographed on the stage (a new career, or a new look) and saved next to the career.</summary>
        void PhotographMe()
        {
            CareerEngine.DeletePortrait();
            hud.SetPortrait(CareerMeId, null);
            if (!PreviewUp) return;
            var picture = Photograph(0);
            if (picture == null) return;
            try { File.WriteAllBytes(CareerEngine.PortraitPath, picture.EncodeToPNG()); }
            catch (System.Exception e) { Debug.LogWarning("Octagon career: picture not saved: " + e.Message); }
            hud.SetPortrait(CareerMeId, picture);
        }

        void LoadMyPicture()
        {
            hud.SetPortrait(CareerMeId, null);
            try
            {
                if (career == null || !File.Exists(CareerEngine.PortraitPath)) return;
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Fighter picture", wrapMode = TextureWrapMode.Clamp };
                if (t.LoadImage(File.ReadAllBytes(CareerEngine.PortraitPath))) hud.SetPortrait(CareerMeId, t);
                else OctagonUtil.Kill(t);
            }
            catch (System.Exception e) { Debug.LogWarning("Octagon career: picture could not be read: " + e.Message); }
        }

        /// <summary>The tale of the tape, the fight HUD and the result card use the fighters' own pictures. Invented fighters are
        /// photographed when the fight is built, full body for the tape (an opponent's hair and shorts come from their id);
        /// roster fighters keep the owner's photos.</summary>
        void CareerFightPictures()
        {
            string[] ids = { CareerMeId, CareerOppId };
            hud.SetPortrait(CareerOppId, null);
            for (int i = 0; i < 2; i++)
            {
                var d = Sim.f[i].def;
                hud.SetPose(ids[i], null);
                if (!d.paintShorts) continue;
                if (!hud.HasPortrait(ids[i])) hud.SetPortrait(ids[i], Photograph(i)); // the player's own comes with the career
                if (!hud.HasPortrait(ids[i])) continue;
                hud.SetPose(ids[i], Photograph(i, true));
                d.portrait = ids[i];
            }
        }

        void UseMyPicture()
        {
            var me = Data.Fighter(CareerMeId); // an unknown id gives the first roster fighter
            if (me != null && me.id == CareerMeId && hud.HasPortrait(CareerMeId)) me.portrait = CareerMeId;
        }

        // ------------------------------------------------------------ tests
        /// <summary>Tests: the fighter preview's rig (hair, painted shorts).</summary>
        public AnimatedFighterRig DebugPreviewRig => views[0]?.rig;
        public bool DebugStageOn => StageOn;
        public Rect DebugStageArea => hud.CareerStageArea(cam.aspect);
        public float DebugStageYaw => stageYaw;
        /// <summary>Tests: turn the fighter by hand, like a drag (degrees).</summary>
        public void DebugStageTurn(float degrees) { stageHands = true; stageYaw += degrees; }
        public void DebugCreateLook(int hair, int hairColor, int shorts, int trim, int style)
        {
            if (spec == null) BeginCreate();
            spec.hair = hair; spec.hairColor = hairColor; spec.shorts = shorts; spec.trim = trim; spec.shortsStyle = style;
            PreviewCreated();
            RefreshCareer();
        }
        public void DebugCreateBody(int body) { if (spec == null) BeginCreate(); bodyIdx = Mathf.Clamp(body, 0, CareerData.Bodies.Length - 1); ApplySpecChoices(); PreviewCreated(); RefreshCareer(); }
    }
}
