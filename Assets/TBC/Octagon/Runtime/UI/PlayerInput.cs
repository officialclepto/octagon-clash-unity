using UnityEngine;
using UnityEngine.InputSystem;

namespace TBC.Octagon
{
    /// <summary>
    /// Keyboard / gamepad / touch to <see cref="FighterCommand"/>. Edges are latched until a simulation tick consumes
    /// them, so a tap is never lost at high frame rates and never applied twice.
    /// Keyboard movement is fighter-relative (W advances); sticks are camera-relative.
    /// </summary>
    public sealed class PlayerInput
    {
        FighterCommand latched;
        bool padSlipPrev;
        // Build 010: a key is always all the way, so on a keyboard W walks just under the rush and W tapped twice and held rushes in
        float fwdTapTime = -9f; bool fwdRush;
        public const float KeyWalk = .8f; // FightSim rushes past .82
        public bool UsingTouch { get; private set; }
        /// <summary>Last device the player touched, so on-screen prompts name the right buttons.</summary>
        public PromptDevice Device { get; private set; } = PromptDevice.Keyboard;
        /// <summary>Show the prompts of this device until another one is used (a phone starts with touch; CI and films pick one).</summary>
        public void SetDevice(PromptDevice d) => Device = d;
        public bool PausePressed, ResetPressed, DebugPressed, ConfirmPressed, BackPressed, MutePressed;
        public Vector2 NavPressed;
        /// <summary>Any key or gamepad button pressed this frame (title screen "press any button").</summary>
        public bool Any;

        public void Poll(OctagonHud hud, Camera cam, FighterState me, FighterState op)
        {
            PausePressed = ResetPressed = DebugPressed = ConfirmPressed = BackPressed = MutePressed = false;
            NavPressed = Vector2.zero;
            Any = false;
            var c = new FighterCommand();
            var k = Keyboard.current;
            Vector2 local = Vector2.zero, stick = Vector2.zero;
            if (k != null)
            {
                local.x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
                bool fwdKey = k.wKey.isPressed || k.upArrowKey.isPressed;
                if ((k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame) && Time.unscaledTime > fwdTapTime)
                { fwdRush = Time.unscaledTime - fwdTapTime < .3f; fwdTapTime = Time.unscaledTime; }
                if (!fwdKey) fwdRush = false;
                local.y = (fwdKey ? (fwdRush ? 1f : KeyWalk) : 0f) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0);
                c.block = k.spaceKey.isPressed;
                c.level = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
                c.jab = k.jKey.wasPressedThisFrame; c.cross = k.kKey.wasPressedThisFrame;
                c.hook = k.uKey.wasPressedThisFrame; c.uppercut = k.iKey.wasPressedThisFrame;
                c.jabHeld = k.jKey.isPressed; c.crossHeld = k.kKey.isPressed; c.hookHeld = k.uKey.isPressed; c.uppercutHeld = k.iKey.isPressed;
                c.kick = k.oKey.wasPressedThisFrame; c.lowKick = k.lKey.wasPressedThisFrame;
                c.grapple = k.gKey.wasPressedThisFrame; c.switchStance = k.xKey.wasPressedThisFrame;
                bool back = local.y < -.5f; // S held: pull straight back instead
                if (k.qKey.wasPressedThisFrame) { c.slip = true; c.slipSide = back ? 2 : -1; }
                if (k.eKey.wasPressedThisFrame) { c.slip = true; c.slipSide = back ? 2 : 1; }
                PausePressed |= k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame;
                ResetPressed |= k.rKey.wasPressedThisFrame;
                DebugPressed |= k.f1Key.wasPressedThisFrame;
                MutePressed |= k.mKey.wasPressedThisFrame;
                ConfirmPressed |= k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
                BackPressed |= k.backspaceKey.wasPressedThisFrame;
                NavPressed.x += (k.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (k.leftArrowKey.wasPressedThisFrame ? 1 : 0);
                NavPressed.y += (k.upArrowKey.wasPressedThisFrame ? 1 : 0) - (k.downArrowKey.wasPressedThisFrame ? 1 : 0);
                if (k.anyKey.wasPressedThisFrame) { UsingTouch = false; Any = true; Device = PromptDevice.Keyboard; }
            }
            var g = Gamepad.current;
            if (g != null)
            {
                stick += g.leftStick.ReadValue();
                c.block |= g.leftTrigger.isPressed;
                c.level |= g.leftShoulder.isPressed;
                c.jab |= g.buttonWest.wasPressedThisFrame; c.cross |= g.buttonNorth.wasPressedThisFrame;
                c.hook |= g.buttonEast.wasPressedThisFrame; c.uppercut |= g.rightShoulder.wasPressedThisFrame;
                c.jabHeld |= g.buttonWest.isPressed; c.crossHeld |= g.buttonNorth.isPressed;
                c.hookHeld |= g.buttonEast.isPressed; c.uppercutHeld |= g.rightShoulder.isPressed;
                c.kick |= g.buttonSouth.wasPressedThisFrame; c.lowKick |= g.rightTrigger.wasPressedThisFrame;
                c.grapple |= g.dpad.down.wasPressedThisFrame || g.leftStickButton.wasPressedThisFrame;
                c.switchStance |= g.dpad.up.wasPressedThisFrame;
                float rx = g.rightStick.ReadValue().x, ry = g.rightStick.ReadValue().y;
                bool slipNow = Mathf.Abs(rx) > .7f || ry < -.7f;
                if (slipNow && !padSlipPrev) { c.slip = true; c.slipSide = ry < -.7f ? 2 : (rx > 0 ? 1 : -1); } // right stick down = pull back
                padSlipPrev = slipNow;
                PausePressed |= g.startButton.wasPressedThisFrame;
                ResetPressed |= g.selectButton.wasPressedThisFrame;
                ConfirmPressed |= g.buttonSouth.wasPressedThisFrame;
                NavPressed.x += (g.dpad.right.wasPressedThisFrame ? 1 : 0) - (g.dpad.left.wasPressedThisFrame ? 1 : 0);
                NavPressed.y += (g.dpad.up.wasPressedThisFrame ? 1 : 0) - (g.dpad.down.wasPressedThisFrame ? 1 : 0);
                BackPressed |= g.buttonEast.wasPressedThisFrame;
                bool padAny = g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame || g.buttonNorth.wasPressedThisFrame;
                Any |= padAny;
                if (padAny || g.leftStick.ReadValue().sqrMagnitude > .3f || g.leftTrigger.isPressed || g.rightShoulder.wasPressedThisFrame) { Device = PromptDevice.Gamepad; UsingTouch = false; }
            }
            if (hud != null)
            {
                var t = hud.Touch;
                if (t.active) UsingTouch = true;
                var ts = Touchscreen.current;
                if (ts != null && ts.primaryTouch.press.isPressed) Device = PromptDevice.Touch; // real touches only, not mouse clicks
                stick += t.stick;
                c.block |= t.block; c.level |= t.level;
                c.jab |= t.jab; c.cross |= t.cross; c.hook |= t.hook; c.uppercut |= t.uppercut;
                if (t.flick != 0) c.flick = t.flick; // Build 018
                c.jabHeld |= t.jabHeld; c.crossHeld |= t.crossHeld; c.hookHeld |= t.hookHeld; c.uppercutHeld |= t.uppercutHeld;
                c.kick |= t.kick; c.lowKick |= t.lowKick; c.grapple |= t.grapple;
                // a slip flicked on the button (sway pad) picks its own side; a tap slips toward the stick (or the lead side)
                if (t.slip) { c.slip = true; c.slipSide = t.slipSide != 0 ? t.slipSide : Mathf.Abs(t.stick.x) > .35f ? (t.stick.x > 0 ? 1 : -1) : 0; }
                if (t.slipSteer != 0) c.slipSteer = t.slipSteer;
                PausePressed |= t.pause;
            }

            // camera-relative stick -> fighter-relative command
            if (stick.sqrMagnitude > .02f && cam != null && me != null && op != null)
            {
                Vector3 camF = CombatGeometry.Flat(cam.transform.forward).normalized, camR = CombatGeometry.Flat(cam.transform.right).normalized;
                Vector3 world = camR * stick.x + camF * stick.y;
                Vector3 toward = CombatGeometry.Flat(op.pos - me.pos);
                if (toward.sqrMagnitude < 1e-4f) toward = me.Forward;
                toward.Normalize();
                Vector3 side = CombatGeometry.RightOf(toward);
                local += new Vector2(Vector3.Dot(world, side), Vector3.Dot(world, toward));
            }
            c.move = Vector2.ClampMagnitude(local, 1);
            latched.Merge(c);
        }

        /// <summary>Command for one simulation tick. Call <see cref="Consumed"/> after the first tick of a frame.</summary>
        public FighterCommand Current => latched;
        public void Consumed() { latched.ClearEdges(); }
        public void Clear() { latched = new FighterCommand(); }
    }
}
