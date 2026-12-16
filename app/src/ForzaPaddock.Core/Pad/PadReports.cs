using System;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>
    /// A physical controller's state as the controller boxes read it (the owner, 2026-12-12): the DualSense's
    /// input reports and XInput's gamepad, turned into <see cref="PadInputs"/>. Pure functions with no
    /// allocation, called at every report or poll.
    /// </summary>
    /// <remarks>
    /// The DualSense's input report layout is a public fact (the same sources as its output report, see
    /// app/THIRD_PARTY_NOTICES.md; the mute, Fn and back buttons' bits as SDL reads them, zlib licence); no code is
    /// copied. XInput's is Microsoft's documented XINPUT_GAMEPAD.
    /// </remarks>
    public static class PadReports
    {
        /// <summary>A stick nearer the middle than this (of its full reach) reads 0: a resting stick never sits exactly at the centre.</summary>
        public const float Deadzone = 0.08f;

        /// <summary>The DualSense's input report id over USB, and the short one over Bluetooth before anything asks for the full one.</summary>
        public const byte UsbReport = 0x01;
        /// <summary>The full input report over Bluetooth.</summary>
        public const byte BluetoothReport = 0x31;

        // XINPUT_GAMEPAD.wButtons (Microsoft's documentation).
        public const ushort XDpadUp = 0x0001, XDpadDown = 0x0002, XDpadLeft = 0x0004, XDpadRight = 0x0008;
        public const ushort XStart = 0x0010, XBack = 0x0020, XLeftThumb = 0x0040, XRightThumb = 0x0080;
        public const ushort XLeftShoulder = 0x0100, XRightShoulder = 0x0200, XA = 0x1000, XB = 0x2000, XX = 0x4000, XY = 0x8000;

        /// <summary>
        /// Reads a DualSense (or DualSense Edge) input report, its id first. Over USB: report 0x01, 64 bytes.
        /// Over Bluetooth: the full report 0x31 (78 bytes, the same fields one byte later) or the short
        /// report 0x01 (about 10 bytes) the controller sends until something asks it for the full one. False,
        /// with <see cref="PadInputs.Nothing"/>, for any other report or one too short.
        /// </summary>
        public static bool DualSense(byte[] report, int length, bool bluetooth, out PadInputs pad)
        {
            pad = PadInputs.Nothing;
            if (report == null || length < 10 || length > report.Length) return false;
            int sticks, triggers, face, shoulders, system;
            var full = true;
            if (report[0] == BluetoothReport && bluetooth)
            {
                if (length < 12) return false;
                // [1] is the report's tag; then as over USB.
                sticks = 2;
                triggers = 6;
                face = 9;
                shoulders = 10;
                system = 11;
            }
            else if (report[0] == UsbReport && !bluetooth)
            {
                if (length < 11) return false;
                sticks = 1;
                triggers = 5;
                face = 8;
                shoulders = 9;
                system = 10;
            }
            else if (report[0] == UsbReport)
            {
                // Bluetooth's short report: the buttons before the triggers.
                full = false;
                sticks = 1;
                face = 5;
                shoulders = 6;
                system = 7;
                triggers = 8;
            }
            else return false;

            pad.Source = PadSource.Controller;
            pad.Family = PadFamily.DualSense;
            pad.HasSticks = pad.HasRightStick = pad.HasButtons = true;
            // 0–255 with 128 in the middle, Y growing down.
            Stick(Centred(report[sticks]), -Centred(report[sticks + 1]), out pad.LeftX, out pad.LeftY);
            Stick(Centred(report[sticks + 2]), -Centred(report[sticks + 3]), out pad.RightX, out pad.RightY);
            pad.LeftTrigger = report[triggers] / 255f;
            pad.RightTrigger = report[triggers + 1] / 255f;

            var b = Hat(report[face] & 0x0F);
            var f = report[face];
            if ((f & 0x10) != 0) b |= PadButtons.West;
            if ((f & 0x20) != 0) b |= PadButtons.South;
            if ((f & 0x40) != 0) b |= PadButtons.East;
            if ((f & 0x80) != 0) b |= PadButtons.North;
            var s = report[shoulders];
            if ((s & 0x01) != 0) b |= PadButtons.LeftBumper;
            if ((s & 0x02) != 0) b |= PadButtons.RightBumper;
            if ((s & 0x10) != 0) b |= PadButtons.View;
            if ((s & 0x20) != 0) b |= PadButtons.Menu;
            if ((s & 0x40) != 0) b |= PadButtons.LeftStick;
            if ((s & 0x80) != 0) b |= PadButtons.RightStick;
            var y = report[system];
            if ((y & 0x01) != 0) b |= PadButtons.Guide;
            if ((y & 0x02) != 0) b |= PadButtons.Touchpad;
            // The full report only (in the short one the rest of that byte is a counter): the mute button and the
            // DualSense Edge's Fn and back buttons (2026-12-14, the presets' controller shortcuts; SDL's layout).
            if (full)
            {
                if ((y & 0x04) != 0) b |= PadButtons.Mute;
                if ((y & 0x10) != 0) b |= PadButtons.LeftFunction;
                if ((y & 0x20) != 0) b |= PadButtons.RightFunction;
                if ((y & 0x40) != 0) b |= PadButtons.LeftPaddle;
                if ((y & 0x80) != 0) b |= PadButtons.RightPaddle;
            }
            pad.Buttons = b;
            return true;
        }

        /// <summary>
        /// Whether a DualSense report read by <see cref="DualSense"/> is a full one, which carries the mute button and the
        /// DualSense Edge's Fn and back buttons (<see cref="PadShortcuts.FullReportOnly"/>): over USB always; over
        /// Bluetooth only the report 0x31, which the controller sends once a program asked for it.
        /// </summary>
        public static bool DualSenseFull(byte[] report, int length, bool bluetooth) =>
            report != null && length > 0 && length <= report.Length && (bluetooth ? report[0] == BluetoothReport && length >= 12 : report[0] == UsbReport && length >= 11);

        /// <summary>An XInput controller's state (XINPUT_GAMEPAD): triggers 0–255, sticks ±32767 with +Y up.</summary>
        public static PadInputs XInput(ushort buttons, byte leftTrigger, byte rightTrigger, short leftX, short leftY, short rightX, short rightY)
        {
            var pad = PadInputs.Nothing;
            pad.Source = PadSource.Controller;
            pad.Family = PadFamily.Xbox;
            pad.HasSticks = pad.HasRightStick = pad.HasButtons = true;
            Stick(leftX / 32767f, leftY / 32767f, out pad.LeftX, out pad.LeftY);
            Stick(rightX / 32767f, rightY / 32767f, out pad.RightX, out pad.RightY);
            pad.LeftTrigger = leftTrigger / 255f;
            pad.RightTrigger = rightTrigger / 255f;
            var b = PadButtons.None;
            if ((buttons & XDpadUp) != 0) b |= PadButtons.Up;
            if ((buttons & XDpadDown) != 0) b |= PadButtons.Down;
            if ((buttons & XDpadLeft) != 0) b |= PadButtons.Left;
            if ((buttons & XDpadRight) != 0) b |= PadButtons.Right;
            if ((buttons & XStart) != 0) b |= PadButtons.Menu;
            if ((buttons & XBack) != 0) b |= PadButtons.View;
            if ((buttons & XLeftThumb) != 0) b |= PadButtons.LeftStick;
            if ((buttons & XRightThumb) != 0) b |= PadButtons.RightStick;
            if ((buttons & XLeftShoulder) != 0) b |= PadButtons.LeftBumper;
            if ((buttons & XRightShoulder) != 0) b |= PadButtons.RightBumper;
            if ((buttons & XA) != 0) b |= PadButtons.South;
            if ((buttons & XB) != 0) b |= PadButtons.East;
            if ((buttons & XX) != 0) b |= PadButtons.West;
            if ((buttons & XY) != 0) b |= PadButtons.North;
            pad.Buttons = b;
            return pad;
        }

        /// <summary>
        /// A stick with the round dead zone: 0 inside <see cref="Deadzone"/>, then scaled so the rest of the
        /// reach still goes from 0 to 1, in the same direction. Clamped to the unit circle.
        /// </summary>
        public static void Stick(float x, float y, out float outX, out float outY)
        {
            if (float.IsNaN(x) || float.IsNaN(y))
            {
                outX = outY = 0f;
                return;
            }
            var m = (float)Math.Sqrt(x * x + y * y);
            if (m <= Deadzone)
            {
                outX = outY = 0f;
                return;
            }
            var scaled = Math.Min(1f, (m - Deadzone) / (1f - Deadzone));
            outX = x / m * scaled;
            outY = y / m * scaled;
        }

        /// <summary>The d-pad's hat (0 up, then clockwise in eighths; 8 or more = none) as the four buttons.</summary>
        public static PadButtons Hat(int hat)
        {
            switch (hat)
            {
                case 0: return PadButtons.Up;
                case 1: return PadButtons.Up | PadButtons.Right;
                case 2: return PadButtons.Right;
                case 3: return PadButtons.Down | PadButtons.Right;
                case 4: return PadButtons.Down;
                case 5: return PadButtons.Down | PadButtons.Left;
                case 6: return PadButtons.Left;
                case 7: return PadButtons.Up | PadButtons.Left;
                default: return PadButtons.None;
            }
        }

        private static float Centred(byte v) => Math.Max(-1f, (v - 128) / 127f);
    }

    /// <summary>
    /// Made-up controller values for the boxes editor and the page previews (like the owner's HTML demo of
    /// 2026-12-12): the triggers rise and fall, the sticks turn in circles and the buttons light in turn.
    /// Deterministic in the time given.
    /// </summary>
    public static class PadDemo
    {
        /// <summary>How long each button stays lit in the demo's round.</summary>
        public const double ButtonSeconds = 0.4;
        /// <summary>The made-up gears' length (seconds per gear).</summary>
        public const double GearSeconds = 1.5;

        // Each family's buttons in the order they light (the DualSense has no Share; the Xbox no touchpad).
        private static readonly PadButtons[] Common =
        {
            PadButtons.South, PadButtons.East, PadButtons.North, PadButtons.West, PadButtons.Up, PadButtons.Right, PadButtons.Down,
            PadButtons.Left, PadButtons.LeftBumper, PadButtons.RightBumper, PadButtons.View, PadButtons.Menu, PadButtons.Guide,
            PadButtons.LeftStick, PadButtons.RightStick,
        };
        private static readonly PadButtons[] DualSenseRound = With(PadButtons.Touchpad);
        private static readonly PadButtons[] XboxRound = With(PadButtons.Share);
        private static readonly PadButtons[] AnyRound = With(PadButtons.Touchpad, PadButtons.Share);

        /// <summary>A physical controller of this family (<see cref="PadSource.Controller"/>), with game values for the gear.</summary>
        public static PadInputs At(double seconds, PadFamily family)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds)) seconds = 0;
            var round = family == PadFamily.DualSense ? DualSenseRound : family == PadFamily.Xbox ? XboxRound : AnyRound;
            var turn = 2 * Math.PI * seconds;
            var pad = PadInputs.Nothing;
            pad.Source = PadSource.Controller;
            pad.Family = family;
            pad.HasSticks = pad.HasRightStick = pad.HasButtons = true;
            // The right trigger rises and falls every 2 s; the left one half a turn behind.
            pad.RightTrigger = (float)(0.5 - 0.5 * Math.Cos(turn / 2.0));
            pad.LeftTrigger = (float)(0.5 + 0.5 * Math.Cos(turn / 2.0));
            // The left stick goes round every 3 s, the right one the other way every 4 s.
            pad.LeftX = (float)(0.85 * Math.Cos(turn / 3.0));
            pad.LeftY = (float)(0.85 * Math.Sin(turn / 3.0));
            pad.RightX = (float)(0.85 * Math.Cos(-turn / 4.0));
            pad.RightY = (float)(0.85 * Math.Sin(-turn / 4.0));
            var step = (long)Math.Floor(seconds / ButtonSeconds);
            pad.Buttons = round[(int)(((step % round.Length) + round.Length) % round.Length)];
            pad.Throttle = pad.RightTrigger;
            pad.Brake = pad.LeftTrigger;
            pad.Steer = pad.LeftX;
            pad.Handbrake = pad.Pressed(PadButtons.South) ? 1f : 0f;
            pad.Gear = Gear(seconds, out _, out _);
            pad.HasGame = true;
            return pad;
        }

        /// <summary>A ghost (<see cref="PadSource.Ghost"/>): game values only, no right stick, the mapped buttons only.</summary>
        public static PadInputs Ghost(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds)) seconds = 0;
            var turn = 2 * Math.PI * seconds;
            // Throttle most of the time, a brake when it lifts; the steering sways; a handbrake now and then.
            var throttle = (float)Math.Max(0, Math.Min(1, 0.6 + 0.6 * Math.Sin(turn / 2.5)));
            var brake = (float)Math.Max(0, Math.Min(1, -0.9 * Math.Sin(turn / 2.5) - 0.2));
            var steer = (float)(0.7 * Math.Sin(turn / 3.5));
            var phase = ((seconds % 6.0) + 6.0) % 6.0;
            var handbrake = phase > 5.2 && phase < 5.7 ? 1f : 0f;
            var gear = Gear(seconds, out var up, out var down);
            return PadInputs.FromGame(throttle, brake, steer, 0f, handbrake, gear, true, up, down, PadSource.Ghost);
        }

        /// <summary>Gears 1 to 6 and back to 1, one every <see cref="GearSeconds"/>, with the moment after each change.</summary>
        private static int Gear(double seconds, out bool up, out bool down)
        {
            var step = (long)Math.Floor(seconds / GearSeconds);
            var gear = (int)(((step % 6) + 6) % 6) + 1;
            var since = seconds - step * GearSeconds;
            var flash = since * 1000.0 < GearFlash.FlashMs;
            up = flash && gear != 1;
            down = flash && gear == 1;
            return gear;
        }

        private static PadButtons[] With(params PadButtons[] more)
        {
            var all = new PadButtons[Common.Length + more.Length];
            Array.Copy(Common, all, Common.Length);
            Array.Copy(more, 0, all, Common.Length, more.Length);
            return all;
        }
    }
}
