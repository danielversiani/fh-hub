using System;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>
    /// Where a controller box's inputs come from (the owner, 2026-12-12: one variation for the player's own
    /// inputs and one for the ghost's, the ghost of a lap imported from another player included).
    /// </summary>
    public enum PadSource
    {
        /// <summary>Nothing to show.</summary>
        None,
        /// <summary>The physical controller, read by the app (every button and both sticks).</summary>
        Controller,
        /// <summary>What the game receives, from the Data Out (pedals, steering, clutch, handbrake, gear).</summary>
        Game,
        /// <summary>What the ghost did at the player's place on the track (ADR-0029), mapped like <see cref="Game"/>.</summary>
        Ghost,
    }

    /// <summary>The physical controller read (only for <see cref="PadSource.Controller"/>).</summary>
    public enum PadFamily { Unknown, DualSense, Xbox }

    /// <summary>
    /// A controller box's look: <see cref="Auto"/> follows the controller found (the photo DualSense for a
    /// DualSense, and since 2026-12-15 the black photo Xbox for anything else, where it was the drawn Xbox).
    /// <see cref="DualSense"/> is the drawn DualSense ("DualSense (desenho)" since 2026-12-12) and
    /// <see cref="DualSensePhoto"/> the owner's own photo (<see cref="PadPhoto"/>); <see cref="Xbox"/> is the drawn
    /// Xbox ("Xbox (desenho)" since 2026-12-15) and <see cref="XboxPhotoBlack"/> / <see cref="XboxPhotoWhite"/> the
    /// two Elite Series 2 photos (<see cref="XboxPhoto"/>). The names are stored in the options: new looks go at the
    /// end, none is renamed or renumbered.
    /// </summary>
    public enum PadLook { Auto, DualSense, Xbox, Minimal, DualSensePhoto, XboxPhotoBlack, XboxPhotoWhite }

    /// <summary>What the looks have in common.</summary>
    public static class PadLookExtensions
    {
        /// <summary>A DualSense look, drawn or photo: its demo acts out a DualSense.</summary>
        public static bool IsDualSense(this PadLook look) => look == PadLook.DualSense || look == PadLook.DualSensePhoto;

        /// <summary>One of the two photo Xbox looks (2026-12-15).</summary>
        public static bool IsXboxPhoto(this PadLook look) => look == PadLook.XboxPhotoBlack || look == PadLook.XboxPhotoWhite;
    }

    /// <summary>How a controller box's lit parts glow.</summary>
    public enum PadGlow { Soft, Neon, Bloom }

    /// <summary>The own box's source: read the physical controller, or show what the game receives.</summary>
    public enum PadSourceChoice { Controller, Game }

    /// <summary>
    /// A controller's buttons by place, the same on both families: South = A / Cross, East = B / Circle,
    /// West = X / Square, North = Y / Triangle; View = Back / Create; Menu = Start / Options; Guide = the Xbox /
    /// PS button; Share = the Xbox Series Share button (the DualSense has none). Since 2026-12-14 the DualSense's
    /// mute button and the DualSense Edge's two Fn and two back buttons are read too, from the full input report only,
    /// for the presets' controller shortcuts (<see cref="PadShortcut"/>); the controller boxes do not draw them.
    /// </summary>
    [Flags]
    public enum PadButtons : uint
    {
        None = 0,
        South = 1,
        East = 2,
        West = 4,
        North = 8,
        LeftBumper = 16,
        RightBumper = 32,
        View = 64,
        Menu = 128,
        LeftStick = 256,
        RightStick = 512,
        Up = 1024,
        Down = 2048,
        Left = 4096,
        Right = 8192,
        Guide = 16384,
        Touchpad = 32768,
        Share = 65536,
        /// <summary>The DualSense's mute button (the full report only).</summary>
        Mute = 1 << 17,
        /// <summary>The DualSense Edge's left Fn button, under the left stick (the full report only).</summary>
        LeftFunction = 1 << 18,
        /// <summary>The DualSense Edge's right Fn button, under the right stick (the full report only).</summary>
        RightFunction = 1 << 19,
        /// <summary>The DualSense Edge's left back button (the full report only).</summary>
        LeftPaddle = 1 << 20,
        /// <summary>The DualSense Edge's right back button (the full report only).</summary>
        RightPaddle = 1 << 21,
    }

    /// <summary>
    /// What a controller box draws at one moment: a physical controller's sticks, triggers and buttons, or
    /// the game's (or the ghost's) pedals, steering, clutch, handbrake and gear laid onto a controller by
    /// <see cref="FromGame"/>.
    /// </summary>
    public struct PadInputs
    {
        /// <summary>
        /// The buttons <see cref="FromGame"/> lights (handbrake, clutch, gear up, gear down): the only ones
        /// with meaning when <see cref="HasButtons"/> is false.
        /// </summary>
        public const PadButtons MappedButtons = PadButtons.South | PadButtons.LeftBumper | PadButtons.East | PadButtons.West;

        public PadSource Source;
        public PadFamily Family;
        /// <summary>-1..1, +X to the right and +Y UP.</summary>
        public float LeftX, LeftY, RightX, RightY;
        /// <summary>0..1 (LT / L2 and RT / R2).</summary>
        public float LeftTrigger, RightTrigger;
        public PadButtons Buttons;
        /// <summary>The left stick has data (false for game or ghost data recorded without the steering).</summary>
        public bool HasSticks;
        /// <summary>The right stick has data: only a real controller.</summary>
        public bool HasRightStick;
        /// <summary>
        /// A real controller: every button is live. False for game and ghost values, where only
        /// <see cref="MappedButtons"/> mean something.
        /// </summary>
        public bool HasButtons;
        /// <summary>The game's numbers (0 = reverse, 11 = neutral); -1 when not known.</summary>
        public int Gear;
        /// <summary>
        /// The game's values (0..1; steer -1..1, left negative). For <see cref="PadSource.Controller"/>
        /// filled from the current packet while driving, else 0 (<see cref="HasGame"/> says which).
        /// </summary>
        public float Throttle, Brake, Steer, Clutch, Handbrake;
        /// <summary>The five game values above (and <see cref="Gear"/>) are real.</summary>
        public bool HasGame;

        /// <summary>Nothing to show (<see cref="PadSource.None"/>, gear not known).</summary>
        public static PadInputs Nothing => new PadInputs { Gear = -1 };

        /// <summary>One of these buttons is down (pass one button to ask about it).</summary>
        public bool Pressed(PadButtons b) => (Buttons & b) != 0;

        /// <summary>No button down, triggers released and sticks in the middle (after the dead zone).</summary>
        public bool AtRest =>
            Buttons == PadButtons.None && LeftTrigger < RestTrigger && RightTrigger < RestTrigger &&
            LeftX * LeftX + LeftY * LeftY < RestStick * RestStick && RightX * RightX + RightY * RightY < RestStick * RestStick;

        private const float RestTrigger = 0.04f;
        private const float RestStick = 0.05f;

        /// <summary>
        /// The game's (or a ghost's) values laid onto a controller. This mapping is the app's convention,
        /// NOT a claim about the game's default button scheme (not checked in the game): RT = throttle,
        /// LT = brake, left stick X = steering (Y stays 0), South (A / Cross) held from half handbrake,
        /// LB / L1 from half clutch, East (B / Circle) lit for <see cref="GearFlash.FlashMs"/> after a gear
        /// up and West (X / Square) after a gear down (<see cref="GearFlash"/>). No right stick, and only
        /// <see cref="MappedButtons"/> mean something.
        /// </summary>
        /// <param name="hasSteer">The steering is known (a ghost recorded before 2026-12-12 has none).</param>
        public static PadInputs FromGame(float throttle, float brake, float steer, float clutch, float handbrake, int gear,
                                         bool hasSteer, bool shiftedUp, bool shiftedDown, PadSource source)
        {
            throttle = Unit(throttle);
            brake = Unit(brake);
            clutch = Unit(clutch);
            handbrake = Unit(handbrake);
            steer = hasSteer ? Signed(steer) : 0f;
            var buttons = PadButtons.None;
            if (handbrake >= 0.5f) buttons |= PadButtons.South;
            if (clutch >= 0.5f) buttons |= PadButtons.LeftBumper;
            if (shiftedUp) buttons |= PadButtons.East;
            if (shiftedDown) buttons |= PadButtons.West;
            return new PadInputs
            {
                Source = source,
                Family = PadFamily.Unknown,
                LeftX = steer,
                RightTrigger = throttle,
                LeftTrigger = brake,
                Buttons = buttons,
                HasSticks = hasSteer,
                Gear = gear,
                Throttle = throttle,
                Brake = brake,
                Steer = steer,
                Clutch = clutch,
                Handbrake = handbrake,
                HasGame = true,
            };
        }

        /// <summary>What the game receives now (<see cref="PadSource.Game"/>), from a packet with a car.</summary>
        public static PadInputs FromPacket(Packet p, GearFlash flash, long nowMs) =>
            FromGame(p.Throttle01, p.Brake01, p.Steer01, p.Clutch01, p.HandBrake01, p.Gear, true, flash.Up(nowMs), flash.Down(nowMs), PadSource.Game);

        /// <summary>What the ghost did at the player's place (<see cref="PadSource.Ghost"/>; ADR-0029).</summary>
        public static PadInputs FromGhost(GhostValues g, GearFlash flash, long nowMs) =>
            FromGame(g.Throttle, g.Brake, g.Steer, g.Clutch, g.Handbrake, g.Gear, g.HasInputs, flash.Up(nowMs), flash.Down(nowMs), PadSource.Ghost);

        /// <summary>
        /// A controller reading with the game's values of a packet (the minimal look shows the gear), or
        /// with none when <paramref name="p"/> is null or carries no car.
        /// </summary>
        public PadInputs WithGame(Packet? p)
        {
            var r = this;
            if (p == null || !p.HasCar)
            {
                r.Throttle = r.Brake = r.Steer = r.Clutch = r.Handbrake = 0f;
                r.Gear = -1;
                r.HasGame = false;
                return r;
            }
            r.Throttle = Unit(p.Throttle01);
            r.Brake = Unit(p.Brake01);
            r.Steer = Signed(p.Steer01);
            r.Clutch = Unit(p.Clutch01);
            r.Handbrake = Unit(p.HandBrake01);
            r.Gear = p.Gear;
            r.HasGame = true;
            return r;
        }

        internal static float Unit(float v) => float.IsNaN(v) ? 0f : Math.Max(0f, Math.Min(1f, v));

        internal static float Signed(float v) => float.IsNaN(v) ? 0f : Math.Max(-1f, Math.Min(1f, v));
    }

    /// <summary>
    /// Lights a button for a moment after each gear change (<see cref="PadInputs.FromGame"/>): fed with the
    /// gear at every packet, asked at every frame. Up means a higher gear among the real ones, with neutral
    /// (11) taken as between reverse (0) and first; only the last change shows. Not thread-safe.
    /// </summary>
    public sealed class GearFlash
    {
        public const long FlashMs = 200;
        /// <summary>The game's number for neutral.</summary>
        public const int Neutral = 11;

        private int _gear = -1;
        private long _upAt = long.MinValue / 2;
        private long _downAt = long.MinValue / 2;

        /// <summary>The gear now (the game's numbers; -1 or anything outside 0–11 = not known, which starts over).</summary>
        public void Update(int gear, long nowMs)
        {
            if (gear < 0 || gear > Neutral)
            {
                _gear = -1;
                return;
            }
            if (_gear >= 0 && gear != _gear)
            {
                if (Rank(gear) > Rank(_gear))
                {
                    _upAt = nowMs;
                    _downAt = long.MinValue / 2;
                }
                else
                {
                    _downAt = nowMs;
                    _upAt = long.MinValue / 2;
                }
            }
            _gear = gear;
        }

        public bool Up(long nowMs) => nowMs >= _upAt && nowMs - _upAt < FlashMs;

        public bool Down(long nowMs) => nowMs >= _downAt && nowMs - _downAt < FlashMs;

        public void Reset()
        {
            _gear = -1;
            _upAt = _downAt = long.MinValue / 2;
        }

        /// <summary>The order of the gears: reverse 0, neutral 0.5, then 1, 2, 3…</summary>
        public static float Rank(int gear) => gear == Neutral ? 0.5f : gear;
    }
}
