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
            DeviceKind.KeyboardLeft => "Keyboard (left half)",
            DeviceKind.KeyboardRight => "Keyboard (right half)",
            _ => pad != null ? pad.displayName : "Controller",
        };

        public bool Connected => kind != DeviceKind.Gamepad || (pad != null && pad.added);

        // ---------- menu buttons ----------

        public bool ConfirmPressed()
        {
            var kb = Keyboard.current;
            switch (kind)
            {
                case DeviceKind.KeyboardLeft: return kb != null && kb.spaceKey.wasPressedThisFrame;
                case DeviceKind.KeyboardRight: return kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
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
                    if (kb == null) break;
                    s.leg = Keys(kb.wKey, kb.sKey, kb.aKey, kb.dKey);
                    s.arm = Keys(kb.tKey, kb.gKey, kb.fKey, kb.hKey);
                    s.grab = kb.leftShiftKey.isPressed || kb.eKey.isPressed;
                    s.jump = kb.spaceKey.wasPressedThisFrame;
                    s.respawn = kb.zKey.wasPressedThisFrame;
                    s.recover = kb.qKey.wasPressedThisFrame;
                    break;
                case DeviceKind.KeyboardRight:
                    if (kb == null) break;
                    s.leg = Keys(kb.upArrowKey, kb.downArrowKey, kb.leftArrowKey, kb.rightArrowKey);
                    s.arm = Keys(kb.iKey, kb.kKey, kb.jKey, kb.lKey) + Keys(kb.numpad8Key, kb.numpad5Key, kb.numpad4Key, kb.numpad6Key);
                    s.arm = Vector2.ClampMagnitude(s.arm, 1f);
                    s.grab = kb.rightShiftKey.isPressed || kb.slashKey.isPressed;
                    s.jump = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                    s.respawn = kb.backspaceKey.wasPressedThisFrame;
                    s.recover = kb.rightCtrlKey.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame;
                    break;
                default:
                    if (pad == null) break;
                    s.leg = Dead(pad.leftStick.ReadValue());
                    s.arm = Dead(pad.rightStick.ReadValue());
                    s.grab = pad.rightTrigger.ReadValue() > 0.35f || pad.rightShoulder.isPressed
                          || pad.leftTrigger.ReadValue() > 0.35f || pad.leftShoulder.isPressed;
                    s.jump = pad.buttonSouth.wasPressedThisFrame;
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
            bool jump = false, respawn = false, recover = false;
            switch (kind)
            {
                case DeviceKind.KeyboardLeft:
                case DeviceKind.KeyboardRight:
                    if (kb == null) break;
                    left.leg = Keys(kb.wKey, kb.sKey, kb.aKey, kb.dKey);
                    right.leg = Keys(kb.upArrowKey, kb.downArrowKey, kb.leftArrowKey, kb.rightArrowKey);
                    left.grab = kb.leftShiftKey.isPressed || kb.eKey.isPressed;
                    right.grab = kb.rightShiftKey.isPressed || kb.slashKey.isPressed;
                    jump = kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame;
                    respawn = kb.zKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame;
                    recover = kb.qKey.wasPressedThisFrame || kb.rightCtrlKey.wasPressedThisFrame;
                    break;
                default:
                    if (pad == null) break;
                    left.leg = Dead(pad.leftStick.ReadValue());
                    right.leg = Dead(pad.rightStick.ReadValue());
                    left.grab = pad.leftTrigger.ReadValue() > 0.35f || pad.leftShoulder.isPressed;
                    right.grab = pad.rightTrigger.ReadValue() > 0.35f || pad.rightShoulder.isPressed;
                    jump = pad.buttonSouth.wasPressedThisFrame;
                    respawn = pad.buttonNorth.wasPressedThisFrame;
                    recover = pad.buttonEast.wasPressedThisFrame;
                    break;
            }
            SoloArm(ref left);
            SoloArm(ref right);
            left.jump = right.jump = jump;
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

        static Vector2 Dead(Vector2 v)
        {
            float m = v.magnitude;
            if (m < 0.15f) return Vector2.zero;
            return v * (Mathf.Min(1f, (m - 0.15f) / 0.85f) / m);
        }
    }
}
