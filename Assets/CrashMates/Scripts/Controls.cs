using UnityEngine;
using UnityEngine.InputSystem;

namespace CrashMates
{
    /// <summary>What one side of the dummy (one arm + one leg) is told to do this frame.</summary>
    public struct SideInput
    {
        public Vector2 leg;      // swing the leg this way (camera relative); let go to plant it = a step
        public Vector2 arm;      // reach with the arm (up = overhead, down = pull / hang)
        public bool grab;        // hand closes on whatever it touches
        public bool jump;        // pressed this frame; both sides together = big jump
        public bool respawn;     // pressed this frame
        public bool recover;     // pressed this frame: help the body back up (B)
        public bool step;        // timing controls: STEP pressed this frame (A / Space)
        public Vector2 steer;    // timing controls: which way to step (left stick / A,D); zero = straight on
        public int arrow;        // arrow sequence: 1 up, 2 right, 3 down, 4 left pressed this frame (arrow keys / D-pad)
    }

    /// <summary>
    /// The ONE fixed control set (Sudhi: "a fixed set of controls, not changeable") for the Xbox
    /// pad and for the keyboard. The tutorial, the pause card and the help line all read these
    /// rows, so they always say the same thing.
    /// </summary>
    public static class Keymap
    {
        /// <summary>Timing controls (Sudhi's FIFA-power-bar idea): press STEP when your slider is in
        /// the gap. Off = the older direct-stick walking (the test bot still uses that).</summary>
        public static bool Timing = true;

        public static readonly (string key, string what)[] Pad =
        {
            ("A", "STEP: press when your slider is in the gap"),
            ("LEFT STICK", "steer the step"),
            ("RIGHT STICK", "your arm"),
            ("RT", "grab (hold)"),
            ("X", "jump: together!"),
            ("D-PAD", "arrow sequences (levers, getting up)"),
            ("B", "get up"),
            ("Y", "back to the last flag"),
            ("START", "pause"),
        };

        public static readonly (string key, string what)[] Keyboard =
        {
            ("SPACE", "STEP: press when your slider is in the gap"),
            ("A  D", "steer the step"),
            ("W  S", "arm up / pull down"),
            ("SHIFT", "grab (hold)"),
            ("E", "jump: together!"),
            ("ARROWS", "arrow sequences (levers, getting up)"),
            ("Q", "get up"),
            ("R", "back to the last flag"),
            ("ESC", "pause"),
        };

        public static string Step(bool pad) => pad ? "A" : "SPACE";
        public static string Jump(bool pad) => pad ? "X" : "E";
        public static string Grab(bool pad) => pad ? "RT" : "SHIFT";
        public static string Arm(bool pad) => pad ? "RIGHT STICK" : "W / S";
        public static string GetUp(bool pad) => pad ? "B" : "Q";
        public static string Respawn(bool pad) => pad ? "Y" : "R";
        public static string Pause(bool pad) => pad ? "START" : "ESC";
    }

    public enum DeviceKind { Gamepad, KeyboardLeft, KeyboardRight }

    /// <summary>One human and the device they joined with.</summary>
    public class Seat
    {
        public DeviceKind kind;
        public Gamepad pad;
        public Color color;
        public string label;

        public bool Is(Gamepad g) => kind == DeviceKind.Gamepad && pad == g;

        public string DeviceName => kind switch
        {
            DeviceKind.KeyboardLeft => "Keyboard",
            DeviceKind.KeyboardRight => "Keyboard",
            _ => pad != null ? pad.displayName : "Controller",
        };

        public bool Connected => kind != DeviceKind.Gamepad || (pad != null && pad.added);

        // ---------- menu buttons ----------

        public bool ConfirmPressed()
        {
            var kb = Keyboard.current;
            switch (kind)
            {
                case DeviceKind.KeyboardLeft:
                case DeviceKind.KeyboardRight: return kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
                default: return pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame);
            }
        }

        /// <summary>Leave. On the menu B works too; during a run only View/Esc, because B is "recover".</summary>
        public bool BackPressed(bool menu = true)
        {
            var kb = Keyboard.current;
            switch (kind)
            {
                case DeviceKind.KeyboardLeft:
                case DeviceKind.KeyboardRight: return kb != null && kb.escapeKey.wasPressedThisFrame;
                default: return pad != null && ((menu && pad.buttonEast.wasPressedThisFrame) || pad.selectButton.wasPressedThisFrame);
            }
        }

        // ---------- rumble ----------

        float rumbleUntil;

        public void Rumble(float low, float high, float seconds)
        {
            if (kind != DeviceKind.Gamepad || pad == null) return;
            pad.SetMotorSpeeds(low, high);
            rumbleUntil = Time.unscaledTime + seconds;
        }

        public void UpdateRumble()
        {
            if (rumbleUntil > 0f && Time.unscaledTime > rumbleUntil && pad != null)
            {
                pad.SetMotorSpeeds(0f, 0f);
                rumbleUntil = 0f;
            }
        }

        // ---------- duo: this seat drives one side ----------

        public SideInput ReadSide()
        {
            var s = new SideInput();
            var kb = Keyboard.current;
            switch (kind)
            {
                case DeviceKind.KeyboardLeft:
                case DeviceKind.KeyboardRight:
                    if (kb == null) break;
                    // The one keyboard set: SPACE step, A/D steer, W/S arm, SHIFT grab, E jump, Q get up, R respawn.
                    s.steer = new Vector2((kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f), 0f);
                    s.arm = new Vector2(0f, (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f));
                    s.grab = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                    s.step = kb.spaceKey.wasPressedThisFrame;
                    s.jump = kb.eKey.wasPressedThisFrame;
                    s.recover = kb.qKey.wasPressedThisFrame;
                    s.respawn = kb.rKey.wasPressedThisFrame;
                    s.arrow = Arrow(kb);
                    // Older direct walking (timing off): arrow keys swing the leg, Space jumps.
                    if (!Keymap.Timing)
                    {
                        s.leg = Keys(kb.upArrowKey, kb.downArrowKey, kb.leftArrowKey, kb.rightArrowKey);
                        s.jump |= kb.spaceKey.wasPressedThisFrame;
                    }
                    else s.leg = s.steer;   // only used to swing the legs while hanging
                    break;
                default:
                    if (pad == null) break;
                    s.leg = Dead(pad.leftStick.ReadValue());
                    s.steer = s.leg;
                    s.arm = Dead(pad.rightStick.ReadValue());
                    s.grab = pad.rightTrigger.ReadValue() > 0.35f || pad.rightShoulder.isPressed
                          || pad.leftTrigger.ReadValue() > 0.35f || pad.leftShoulder.isPressed;
                    s.step = pad.buttonSouth.wasPressedThisFrame;
                    s.arrow = Arrow(pad);
                    // Timing: A steps, X jumps. Timing off (test bot): A jumps as before.
                    s.jump = pad.buttonWest.wasPressedThisFrame || (!Keymap.Timing && pad.buttonSouth.wasPressedThisFrame);
                    s.respawn = pad.buttonNorth.wasPressedThisFrame;
                    s.recover = pad.buttonEast.wasPressedThisFrame;
                    break;
            }
            return s;
        }

        // ---------- solo: this seat drives both sides ----------

        public void ReadSolo(out SideInput left, out SideInput right)
        {
            left = new SideInput();
            right = new SideInput();
            var kb = Keyboard.current;
            bool jump = false, respawn = false, recover = false, step = false;
            switch (kind)
            {
                case DeviceKind.KeyboardLeft:
                case DeviceKind.KeyboardRight:
                    if (kb == null) break;
                    if (Keymap.Timing)
                    {
                        // Same keys as always; SPACE steps whichever leg's turn it is, SHIFT grabs with both hands.
                        left.steer = right.steer = new Vector2((kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f), 0f);
                        left.leg = right.leg = left.steer;
                        left.grab = right.grab = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                        step = kb.spaceKey.wasPressedThisFrame;
                        jump = kb.eKey.wasPressedThisFrame;
                        if (left.grab && kb.sKey.isPressed) { left.leg = right.leg = new Vector2(0f, -1f); }
                    }
                    else
                    {
                        left.leg = Keys(kb.wKey, kb.sKey, kb.aKey, kb.dKey);
                        right.leg = Keys(kb.upArrowKey, kb.downArrowKey, kb.leftArrowKey, kb.rightArrowKey);
                        left.grab = kb.leftShiftKey.isPressed;
                        right.grab = kb.rightShiftKey.isPressed;
                        jump = kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame;
                    }
                    respawn = kb.rKey.wasPressedThisFrame;
                    recover = kb.qKey.wasPressedThisFrame;
                    break;
                default:
                    if (pad == null) break;
                    left.leg = Dead(pad.leftStick.ReadValue());
                    right.leg = Keymap.Timing ? left.leg : Dead(pad.rightStick.ReadValue());
                    left.steer = right.steer = left.leg;
                    left.grab = pad.leftTrigger.ReadValue() > 0.35f || pad.leftShoulder.isPressed;
                    right.grab = pad.rightTrigger.ReadValue() > 0.35f || pad.rightShoulder.isPressed;
                    if (Keymap.Timing && (left.grab || right.grab)) left.grab = right.grab = true;
                    step = pad.buttonSouth.wasPressedThisFrame;
                    jump = pad.buttonWest.wasPressedThisFrame || (!Keymap.Timing && pad.buttonSouth.wasPressedThisFrame);
                    respawn = pad.buttonNorth.wasPressedThisFrame;
                    recover = pad.buttonEast.wasPressedThisFrame;
                    break;
            }
            SoloArm(ref left);
            SoloArm(ref right);
            left.jump = right.jump = jump;
            left.step = step;
            left.arrow = kind == DeviceKind.Gamepad ? Arrow(pad) : Arrow(kb);   // Timing hands a solo STEP to whichever leg's turn it is
            left.respawn = respawn;
            left.recover = recover;
        }

        /// <summary>Solo has no spare stick for arms: holding grab reaches up and forward,
        /// and pulling that side's stick back while holding on climbs.</summary>
        static void SoloArm(ref SideInput s)
        {
            if (!s.grab) { s.arm = Vector2.zero; return; }
            if (s.leg.y < -0.5f) { s.arm = new Vector2(0f, -1f); s.leg = Vector2.zero; }
            else s.arm = new Vector2(0f, 0.85f);
        }

        static Vector2 Keys(UnityEngine.InputSystem.Controls.KeyControl up, UnityEngine.InputSystem.Controls.KeyControl down,
                            UnityEngine.InputSystem.Controls.KeyControl left, UnityEngine.InputSystem.Controls.KeyControl right)
        {
            var v = new Vector2((right.isPressed ? 1f : 0f) - (left.isPressed ? 1f : 0f),
                                (up.isPressed ? 1f : 0f) - (down.isPressed ? 1f : 0f));
            return Vector2.ClampMagnitude(v, 1f);
        }

        static int Arrow(Keyboard kb)
        {
            if (kb == null) return 0;
            if (kb.upArrowKey.wasPressedThisFrame) return 1;
            if (kb.rightArrowKey.wasPressedThisFrame) return 2;
            if (kb.downArrowKey.wasPressedThisFrame) return 3;
            if (kb.leftArrowKey.wasPressedThisFrame) return 4;
            return 0;
        }

        static int Arrow(Gamepad p)
        {
            if (p == null) return 0;
            if (p.dpad.up.wasPressedThisFrame) return 1;
            if (p.dpad.right.wasPressedThisFrame) return 2;
            if (p.dpad.down.wasPressedThisFrame) return 3;
            if (p.dpad.left.wasPressedThisFrame) return 4;
            return 0;
        }

        static Vector2 Dead(Vector2 v)
        {
            float m = v.magnitude;
            if (m < 0.15f) return Vector2.zero;
            return v * (Mathf.Min(1f, (m - 0.15f) / 0.85f) / m);
        }
    }
}
