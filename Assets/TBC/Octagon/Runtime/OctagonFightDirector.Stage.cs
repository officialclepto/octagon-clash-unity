using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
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
        bool StageOn => state == AppState.Menu && fe == "career" && (cs == CScreen.Create || cs == CScreen.Attributes || cs == CScreen.Look || cs == CScreen.Face) && spec != null && PreviewUp;
        float StageFace => Mathf.Atan2(fcam.stageSide.x, fcam.stageSide.z) * Mathf.Rad2Deg;

        /// <summary>The fighter being created, as the player has them now. The first call sets up the stage; after that only what they wear changes (or the
        /// body), so the camera and the turn carry on. Everything slow is worked out on another thread while the picture goes on: every tap
        /// on HAIR used to stop the game for a moment.</summary>
        void PreviewCreated()
        {
            if (spec == null) return;
            var def = new FighterDef
            {
                id = PreviewId, name = (string.IsNullOrEmpty(spec.last) ? spec.first : spec.last).ToUpperInvariant(), nickname = spec.nickname,
                model = spec.model, portrait = spec.model, height = CareerData.BodyHeight(spec.model), stance = spec.stance,
                fullName = (spec.first + " " + spec.last).Trim().ToUpperInvariant(), hometown = spec.hometown, placeholderIdentity = true,
            };
            CareerEngine.ApplyLook(def, spec.hair, spec.hairColor, spec.shorts, spec.trim, spec.shortsStyle, spec.skin);
            attractP = -1; // the main menu rebuilds its own pair on the way back
            FighterLook.KeepBare = true;
            if (!PreviewUp)
            {
                // an empty stage: they come on once they are dressed, a few frames later
                lookStage++;
                bool paint = def.paintShorts; int hair = def.hairStyle;
                def.paintShorts = false; def.hairStyle = 0;
                BuildFight(PreviewFight(def, spec.style), true);
                def.paintShorts = paint; def.hairStyle = hair;
                stageT = 0; stageYaw = StageFace + 14f; stageHands = false; stageView = "";
                stageFresh = true; wears = "";
            }
            lookNext = def; lookNextStyle = spec.style;
            if (lookJob == null) NextLook();
        }

        FightConfig PreviewFight(FighterDef def, string style)
        {
            Data.SetRuntimeFighter(def, Data.Style(style));
            var c = MakeConfig(true);
            c.fighterA = def.id;
            if (c.fighterB == def.id || string.IsNullOrEmpty(c.fighterB)) c.fighterB = Data.fighters[0].id;
            return c;
        }

        /// <summary>A created fighter's look on its way: its files come from the disk, then it is worked out on another thread.</summary>
        sealed class LookJob
        {
            public readonly FighterDef def; public readonly string style, outfit;
            readonly OctagonAnimLibrary.CharacterInfo body; // null: nothing to make
            readonly List<ResourceRequest> files;
            FighterLook.Making made; Task work;

            /// <param name="wears">What they have on already: when that is the same, only another name or stance is on its way.</param>
            public LookJob(FighterDef d, string fightStyle = null, string wears = "")
            {
                def = d; style = fightStyle; outfit = Outfit(d);
                if (outfit != wears) { var lib = OctagonAnimLibrary.Load(); body = lib != null ? lib.Character(d.model) : null; }
                if (body == null) { work = Task.CompletedTask; return; }
                files = FighterLook.Fetch(body.key, d);
                if (files.Count == 0) Begin();
            }

            void Begin()
            {
                made = FighterLook.Begin(AnimatedFighterRig.SkinOf(body), body.key, def);
                work = made != null ? Task.Run(made.Work) : Task.CompletedTask;
            }

            public bool Makes => body != null;
            /// <summary>Asked every frame.</summary>
            public bool Ready
            {
                get
                {
                    if (work == null) { foreach (var f in files) if (!f.isDone) return false; Begin(); }
                    return work.IsCompleted;
                }
            }
            /// <summary>The finished look (waits for it, if need be).</summary>
            public FighterLook.Making Take() { if (work == null) Begin(); work.Wait(); return made; }
            public void Drop() { if (work != null) Take()?.Drop(); }
        }

        static string Outfit(FighterDef d) => d.model + (d.paintShorts ? "|" + d.shorts + d.shortsTrim + d.shortsStyle : "") + "|" + d.hairStyle + (d.hairStyle > 0 ? "|" + d.hair : "");

        // the look in the making, and the newest choice after it: who taps through the choices skips the ones in between
        LookJob lookJob; int lookJobStage, lookStage; FighterDef lookNext; string lookNextStyle;
        string wears = ""; // what the fighter on the stage has on; nothing: they are not on yet

        void NextLook()
        {
            lookJob = new LookJob(lookNext, lookNextStyle, wears); lookJobStage = lookStage; lookNext = null;
            if (lookJob.Makes) DebugLooksMade++;
        }

        /// <summary>Every frame: a look that is worked out is put on, and the next one begins if the player has gone on choosing.</summary>
        /// <param name="now">Wait for it (a photo is due, or a test looks at the result).</param>
        void TakeLook(bool now = false)
        {
            while (lookJob != null && (now || lookJob.Ready))
            {
                var job = lookJob; lookJob = null;
                if (PreviewUp && lookJobStage == lookStage) Dress(job.def, job.style, job.Take()); else job.Drop();
                if (!PreviewUp) lookNext = null; else if (lookNext != null) NextLook();
            }
            if (lookJob == null && FighterLook.KeepBare && !StageOn) FighterLook.KeepBare = false;
            LooksAhead();
        }

        // ---- the looks of the next bout
        readonly List<LookJob> ahead = new List<LookJob>();
        readonly List<(FighterDef def, string outfit)> wanted = new List<(FighterDef, string)>();

        /// <summary>On the career pages the player's own fighter, and in fight week the opponent, are painted beside the picture. (A drill or a fight used to
        /// begin with the picture standing still for that.)</summary>
        void WantLooks()
        {
            wanted.Clear();
            if (state != AppState.Menu || fe != "career" || career == null || career.Retired || cs == CScreen.Create || cs == CScreen.Attributes || cs == CScreen.Look || cs == CScreen.Face) return;
            void Want(FighterDef d) { if (d.paintShorts || d.hairStyle > 0) wanted.Add((d, Outfit(d))); }
            Want(career.ToDef(career.Me, CareerMeId, Data, false));
            if (career.FightWeek && career.Opponent != null) Want(career.ToDef(career.Opponent, CareerOppId, Data, false));
        }

        /// <summary>Every frame: one look at a time is worked out; one that nobody wants any more goes.</summary>
        void LooksAhead()
        {
            bool busy = false;
            for (int i = ahead.Count - 1; i >= 0; i--)
            {
                if (!ahead[i].Ready) { busy = true; continue; }
                bool keep = false;
                foreach (var w in wanted) keep |= w.outfit == ahead[i].outfit;
                if (!keep) { ahead[i].Drop(); ahead.RemoveAt(i); }
            }
            if (busy || lookJob != null) return;
            foreach (var w in wanted)
            {
                bool has = false;
                foreach (var job in ahead) has |= job.outfit == w.outfit;
                if (!has) { ahead.Add(new LookJob(w.def)); return; }
            }
        }

        /// <summary>The look of a fighter who is about to come on, if it has been worked out ahead; otherwise null, and it is made on the spot.</summary>
        FighterLook.Making LookAhead(FighterDef def)
        {
            if (ahead.Count == 0) return null;
            string outfit = Outfit(def);
            int i = ahead.FindIndex(job => job.outfit == outfit);
            if (i < 0) return null;
            var found = ahead[i]; ahead.RemoveAt(i);
            return found.Take();
        }

        void Dress(FighterDef def, string style, FighterLook.Making made)
        {
            var c = PreviewFight(def, style);
            bool snap = Sim.f[0].def.stance != def.stance;
            Sim = new FightSim(Data, c);
            string outfit = Outfit(def);
            if (views[0].rig != null && views[0].rig.Body == def.model) { if (outfit != wears) views[0].Relook(def, made); }
            else
            {
                views[0].Destroy();
                views[0] = new FighterView(transform, Sim.f[0].def, mats, true, made);
                Face();
                stageFresh = snap = true;
            }
            for (int i = 0; i < 2; i++) { prev[i].CopyFrom(Sim.f[i]); view[i].CopyFrom(Sim.f[i]); }
            if (snap) views[0].poser.Snap();
            wears = outfit;
        }

        void RenderStage(float dt)
        {
            stageT += dt;
            int k = cFocus[(int)cs];
            string row = (cs == CScreen.Create || cs == CScreen.Look) && k >= 0 && k < cIds.Count ? cIds[k] : "";
            string shown = cs == CScreen.Face ? "face" // Build 013: close on the marks
                : row == "hair" || row == "haircolor" ? "hair" : row == "shorts" || row == "shortsstyle" || row == "trim" ? "shorts"
                : row == "stance" || row == "style" ? "guard" : "";
            StageWounds();
            if (shown != stageView) { stageView = shown; stageHands = false; }

            float turn = hud.TakeStageTurn();
            var pad = Gamepad.current;
            if (pad != null) { float rx = pad.rightStick.ReadValue().x; if (Mathf.Abs(rx) > .2f) turn -= rx * 170f * dt; }
            if (Mathf.Abs(turn) > 1e-3f) { stageHands = true; stageYaw += turn; } // stays where the player leaves it until they look at something else
            else if (!stageHands)
            {
                // (the face turns gently either side of straight on, so the marks on both sides show)
                float swing = shown == "hair" ? 78f : shown == "face" ? 26f : shown == "shorts" ? 62f : 24f;
                stageYaw = Mathf.LerpAngle(stageYaw, StageFace + (shown == "face" ? 0f : 14f) + swing * Mathf.Sin(stageT * .55f), 1f - Mathf.Exp(-3.5f * dt));
            }

            for (int i = 0; i < 2; i++) { view[i].CopyFrom(Sim.f[i]); view[i].vel = Vector3.zero; }
            view[0].pos = Vector3.zero; view[0].yaw = stageYaw * Mathf.Deg2Rad;
            view[1].pos = view[0].Forward * 2.4f; view[1].yaw = view[0].yaw + Mathf.PI;
            views[1].SetHidden(true);
            views[0].SetHidden(wears == "");
            if (shown == "guard") views[0].Override(null, 0); else views[0].Stand(stageT, stageFresh, AnimatedFighterRig.GestureIdle); // Build 015: the owner's idle
            stageFresh = false;
            views[0].Render(view[0], view[1], null, dt);
            views[0].SetSweat(.1f);

            float h = Sim.f[0].def.height;
            fcam.stageArea = hud.CareerStageArea(cam.aspect);
            if (shown == "hair") { fcam.stageLow = h - .70f; fcam.stageHigh = h + .20f; fcam.stageWide = .80f; }
            else if (shown == "face") { fcam.stageLow = h - .36f; fcam.stageHigh = h + .08f; fcam.stageWide = .46f; }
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
            TakeLook(true); // in what they have just chosen
            if (!PreviewUp) return;
            views[0].SetHidden(false); // saved before the stage had its first picture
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
        /// <summary>Tests: looks arrive when they are ready, like in the game; otherwise a test's frame waits for them.</summary>
        public bool DebugLookLive;
        public int DebugLooksMade { get; private set; }
        public bool DebugLookBusy => lookJob != null;
        public bool DebugLookReady => lookJob == null || lookJob.Ready;
        /// <summary>Tests: how many looks of the next bout lie ready, and whether one is being worked out.</summary>
        public (int ready, bool busy) DebugLooksAhead { get { int n = 0; foreach (var job in ahead) if (job.Ready) n++; return (n, n < ahead.Count); } }
        public void DebugTakeLook() => TakeLook();
        public Rect DebugStageArea => hud.CareerStageArea(cam.aspect);
        public float DebugStageYaw => stageYaw;
        /// <summary>Tests: turn the fighter by hand, like a drag (degrees).</summary>
        public void DebugStageTurn(float degrees) { stageHands = true; stageYaw += degrees; }
        public void DebugCreateLook(int hair, int hairColor, int shorts, int trim, int style)
        {
            if (spec == null) BeginCreate();
            spec.hair = hair; spec.hairColor = hairColor; spec.shorts = shorts; spec.trim = trim; spec.shortsStyle = style;
            PreviewCreated(); TakeLook(true);
            RefreshCareer();
        }
        public void DebugCreateBody(int body) { if (spec == null) BeginCreate(); bodyIdx = Mathf.Clamp(body, 0, CareerData.Bodies.Length - 1); ApplySpecChoices(); PreviewCreated(); TakeLook(true); RefreshCareer(); }
    }
}
