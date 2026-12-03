using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Pad
{
    /// <summary>
    /// The DualSense (ADR-0026): the lab (stage 1), which sets the triggers and plays the body haptics
    /// only when the player asks, and the live effects (stage 2), which follow the car from the Data Out
    /// once the player turns them on. Nothing is written when the app opens; the triggers are let go in
    /// the menus and pauses, after <see cref="StaleMs"/> without telemetry and when the app closes, but
    /// only if this app set them.
    /// </summary>
    /// <remarks>
    /// Threads: the window's thread runs the lab and <see cref="Tick"/>; the telemetry thread runs
    /// <see cref="OnPacket"/>. Everything that touches the controller is under one lock. Starting the
    /// sound can take a moment, so the live part never starts it on the telemetry thread.
    /// </remarks>
    internal sealed class PadLab : IDisposable
    {
        /// <summary>No packet for this long: the game was closed or stopped sending.</summary>
        public const long StaleMs = 2000;
        /// <summary>How often the live part looks for a controller it does not have.</summary>
        private const long LookEveryMs = 5000;
        /// <summary>While driving, the effects are sent again this often, in case another program wiped them.</summary>
        private const long RefreshMs = 1000;
        /// <summary>Out of the car this long (menus, pauses): the body haptics stop, so the sound can close.</summary>
        private const long QuietEndMs = 2000;
        /// <summary>How long a trigger effect tried from the page stays on.</summary>
        public const long TestMs = 3000;

        private const int RumbleOff = 0, RumbleStarting = 1, RumbleOn = 2;

        private readonly object _gate = new object();
        private readonly PadSpeaker _speaker = new PadSpeaker();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly LiveTriggers _liveTriggers = new LiveTriggers();
        private readonly LiveHaptics _liveHaptics = new LiveHaptics();
        private readonly List<HapticVoice> _toPlay = new List<HapticVoice>();
        private DualSenseHid? _device;
        private bool _wroteTriggers;
        private PadFeel _feel = new PadFeel();

        // The live part's own record: what it last sent, so the lab's effects stand in the menus.
        private TriggerEffect _liveLeft = TriggerEffect.Off, _liveRight = TriggerEffect.Off;
        private bool _liveHolds;
        private long _lastWrite;
        private long _lastPacket = long.MinValue;
        private long _lastLook = long.MinValue / 2;
        private int _looking;
        private int _rumble;
        private long _rumbleRetry = long.MinValue / 2;
        private long _outOfCarSince = long.MinValue;
        private int _changes;
        private int _writes;
        // A trigger effect tried from the page, let go after TestMs (the window's thread). A slip effect
        // sweeps from its start to its top over the test, as a slide that grows.
        private TriggerEffect? _testLeft, _testRight;
        private long _testUntil = long.MinValue;
        private FeelEffect? _testSweep;
        private volatile bool _paused;
        // The window's thread only: whether the sound is still moving under the rumble.
        private long _framesSeen, _framesAt;

        public PadProbe Hid { get; private set; } = new PadProbe();
        public SpeakerProbe Speaker { get; private set; } = new SpeakerProbe();
        public bool Looked { get; private set; }

        /// <summary>The effects last sent, to show and to send again.</summary>
        public TriggerEffect Left { get; private set; } = TriggerEffect.Off;
        public TriggerEffect Right { get; private set; } = TriggerEffect.Off;

        public bool TriggersHeld => !Left.Equals(TriggerEffect.Off) || !Right.Equals(TriggerEffect.Off);

        public string HapticsError => _speaker.Error;

        /// <summary>Goes up whenever what the page shows may have changed (read from the window's thread).</summary>
        public int Changes => Volatile.Read(ref _changes);

        /// <summary>The last error of the live part, or empty.</summary>
        public string LiveError { get; private set; } = "";

        /// <summary>True while live packets are coming in with a car on the road.</summary>
        public bool LiveDriving { get; private set; }

        /// <summary>What the live part last sent to each trigger with a car on the road, to show on the page.</summary>
        public TriggerEffect LiveLeft { get; private set; } = TriggerEffect.Off;
        public TriggerEffect LiveRight { get; private set; } = TriggerEffect.Off;

        /// <summary>How many times the live part wrote to the triggers since the app opened.</summary>
        public int LiveWrites => Volatile.Read(ref _writes);

        /// <summary>
        /// The live effects stand still, without turning the player's switch off: while the app passes
        /// Race Element's messages to DSX, DSX has the triggers.
        /// </summary>
        public bool Paused
        {
            get => _paused;
            set
            {
                if (_paused == value) return;
                _paused = value;
                if (value) LeaveLive();
                Interlocked.Increment(ref _changes);
            }
        }

        /// <summary>The player's live choices (the app's settings hold the same object).</summary>
        public PadFeel Feel
        {
            get => _feel;
            set
            {
                _feel = value ?? new PadFeel();
                _speaker.Volume = _feel.body;
            }
        }

        /// <summary>The body haptics overall (the lab's samples and the live effects).</summary>
        public float HapticVolume
        {
            get => _feel.body;
            set
            {
                _feel.body = Math.Max(0f, Math.Min(1f, value));
                _speaker.Volume = _feel.body;
            }
        }

        /// <summary>Looks for both sides of the controller away from the window's thread (reads only).</summary>
        public static Task<(PadProbe hid, SpeakerProbe speaker)> LookAsync() =>
            Task.Run(() => (DualSenseHid.Find(), PadSpeaker.Find()));

        /// <summary>Takes in what <see cref="LookAsync"/> found.</summary>
        public void Use((PadProbe hid, SpeakerProbe speaker) found)
        {
            lock (_gate)
            {
                Hid = found.hid;
                Speaker = found.speaker;
                Looked = true;
                if (_device != null && (Hid.State != PadState.Ready || Hid.Path != _device.Probe.Path))
                {
                    _device.Dispose();
                    _device = null;
                }
            }
            Interlocked.Increment(ref _changes);
        }

        /// <summary>Sets the triggers given (null leaves one as it is). False if the controller could not take it.</summary>
        public bool SetTriggers(TriggerEffect? left, TriggerEffect? right)
        {
            lock (_gate) return Write(left, right);
        }

        /// <summary>Sends the current effects again (to see whether another program keeps wiping them).</summary>
        public bool Resend()
        {
            lock (_gate) return TriggersHeld && Write(Left, Right);
        }

        public bool Release() => SetTriggers(TriggerEffect.Off, TriggerEffect.Off);

        /// <summary>Plays a sample; the sound card is looked up again, so turning it on in Windows works at once.</summary>
        public bool Play(HapticSample sample)
        {
            var played = _speaker.Play(HapticSamples.Make(sample));
            if (_speaker.Probe.Found || _speaker.Probe.State != 0)
            {
                Speaker = _speaker.Probe;
                Interlocked.Increment(ref _changes);
            }
            return played;
        }

        /// <summary>Stops every sound; the live rumble comes back with the next packet on the road.</summary>
        public void StopHaptics()
        {
            _speaker.StopAll();
            EndRumble();
        }

        /// <summary>Turns the live effects on or off; off lets go of what they set.</summary>
        public void SetLive(bool on)
        {
            _feel.live = on;
            LiveError = "";
            if (!on) LeaveLive();
            Interlocked.Increment(ref _changes);
        }

        /// <summary>Tries one live effect on its trigger for <see cref="TestMs"/>. False if nothing was sent.</summary>
        public bool TestTrigger(FeelEffect effect)
        {
            var (left, right) = LiveTriggers.Sample(effect, _feel, 0f);
            if (left == null && right == null) return false;
            lock (_gate)
            {
                if (!Write(left, right)) return false;
                _testLeft = left;
                _testRight = right;
                _testUntil = _clock.ElapsedMilliseconds + TestMs;
                _testSweep = PadFeel.FollowsSlip(effect) ? effect : (FeelEffect?)null;
            }
            return true;
        }

        /// <summary>Plays one live body effect with the player's settings (side −1 or 1 for the kerb).</summary>
        public bool TestBody(FeelEffect effect, int side = -1)
        {
            var voice = LiveHaptics.Sample(effect, _feel, side);
            if (voice == null) return false;
            var played = _speaker.Play(voice);
            if (_speaker.Probe.Found || _speaker.Probe.State != 0)
            {
                Speaker = _speaker.Probe;
                Interlocked.Increment(ref _changes);
            }
            return played;
        }

        /// <summary>One packet of the Data Out (telemetry thread). Never throws: the telemetry must go on.</summary>
        /// <param name="shiftNow">The speedometer says shift up now.</param>
        public void OnPacket(Packet p, bool shiftNow)
        {
            var feel = _feel;
            if (!feel.live || _paused) return;
            try
            {
                var now = _clock.ElapsedMilliseconds;
                HapticVoice[]? knocks = null;
                lock (_gate)
                {
                    // Turned off while this packet waited: what it would write was already let go.
                    if (!feel.live || _paused) return;
                    Interlocked.Exchange(ref _lastPacket, now);
                    LiveDriving = p.HasCar;
                    var (left, right) = _liveTriggers.Update(p, feel, now, shiftNow);
                    var changed = !left.Equals(_liveLeft) || !right.Equals(_liveRight);
                    if (changed || (p.HasCar && _liveHolds && now - _lastWrite >= RefreshMs))
                    {
                        if (_device == null && Hid.State != PadState.Ready) LookLater(now);
                        else if (Write(left, right))
                        {
                            _liveLeft = left;
                            _liveRight = right;
                            _liveHolds = !left.Equals(TriggerEffect.Off) || !right.Equals(TriggerEffect.Off);
                            _lastWrite = now;
                            Interlocked.Increment(ref _writes);
                            if (p.HasCar)
                            {
                                LiveLeft = left;
                                LiveRight = right;
                            }
                        }
                    }

                    _toPlay.Clear();
                    _liveHaptics.Update(p, feel, now, _toPlay.Add, shiftNow);
                    Body(p, feel, now);
                    if (_toPlay.Count > 0) knocks = _toPlay.ToArray();
                }
                // A short knock goes in only while the sound runs: adding it does not wait.
                if (knocks != null && Volatile.Read(ref _rumble) == RumbleOn)
                    foreach (var voice in knocks)
                        _speaker.Play(voice);
            }
            catch (Exception e)
            {
                LiveError = e.Message;
                Interlocked.Increment(ref _changes);
            }
        }

        /// <summary>The window's timer: lets go when the telemetry stops.</summary>
        public void Tick()
        {
            var now = _clock.ElapsedMilliseconds;
            if (_testUntil != long.MinValue && now >= _testUntil) EndTest();
            else if (_testSweep != null) Sweep(now);
            if (!_feel.live || _paused) return;
            // The sound stopped under the rumble (the cable pulled out): it starts again with the next packet.
            if (Volatile.Read(ref _rumble) == RumbleOn)
            {
                var frames = _speaker.FramesWritten;
                if (frames != _framesSeen)
                {
                    _framesSeen = frames;
                    _framesAt = now;
                }
                else if (now - _framesAt > 1000) EndRumble();
            }
            else _framesAt = now;
            var last = Interlocked.Read(ref _lastPacket);
            if (last == long.MinValue || now - last < StaleMs) return;
            Interlocked.Exchange(ref _lastPacket, long.MinValue);
            LeaveLive();
            Interlocked.Increment(ref _changes);
        }

        /// <summary>A slip effect being tried: its frequency climbs with the time, while the trigger still has it.</summary>
        private void Sweep(long now)
        {
            lock (_gate)
            {
                if (_testSweep == null || _testUntil == long.MinValue) return;
                var progress = 1f - (_testUntil - now) / (float)TestMs;
                var (left, right) = LiveTriggers.Sample(_testSweep.Value, _feel, progress);
                // Something else took the trigger (the lab, the live part): the test is over.
                if ((_testLeft != null && !Left.Equals(_testLeft)) || (_testRight != null && !Right.Equals(_testRight)))
                {
                    _testSweep = null;
                    return;
                }
                if ((left == null || left.Equals(Left)) && (right == null || right.Equals(Right))) return;
                if (!Write(left, right)) return;
                if (left != null) _testLeft = left;
                if (right != null) _testRight = right;
            }
        }

        /// <summary>Lets go of a tried effect, if it is still what the trigger has.</summary>
        private void EndTest()
        {
            lock (_gate)
            {
                _testUntil = long.MinValue;
                _testSweep = null;
                var left = _testLeft != null && Left.Equals(_testLeft) ? TriggerEffect.Off : null;
                var right = _testRight != null && Right.Equals(_testRight) ? TriggerEffect.Off : null;
                _testLeft = _testRight = null;
                if (left != null || right != null) Write(left, right);
            }
            Interlocked.Increment(ref _changes);
        }

        public void Dispose()
        {
            EndRumble();
            lock (_gate)
            {
                if (_wroteTriggers && _device != null && TriggersHeld)
                    _device.WriteTriggers(TriggerEffect.Off, TriggerEffect.Off);
                _device?.Dispose();
                _device = null;
            }
            _speaker.Dispose();
        }

        // Under _gate.
        private bool Write(TriggerEffect? left, TriggerEffect? right)
        {
            if (_device == null && Hid.State == PadState.Ready)
            {
                _device = DualSenseHid.Open(Hid);
                // Taken by another program or gone: the next look says which, and nothing retries every packet.
                if (_device == null) Forget();
            }
            if (_device == null) return false;
            if (!_device.WriteTriggers(left, right))
            {
                // Unplugged, most likely: look again before the next try.
                _device.Dispose();
                _device = null;
                Forget();
                return false;
            }
            _wroteTriggers = true;
            var held = TriggersHeld;
            if (left != null) Left = left;
            if (right != null) Right = right;
            if (held != TriggersHeld) Interlocked.Increment(ref _changes);
            return true;
        }

        // Under _gate.
        private void Forget()
        {
            Hid = new PadProbe { State = PadState.Missing };
            Interlocked.Increment(ref _changes);
        }

        /// <summary>Lets go of what the live part set and stops its rumble.</summary>
        private void LeaveLive()
        {
            lock (_gate)
            {
                if (_liveHolds && Left.Equals(_liveLeft) && Right.Equals(_liveRight)) Write(TriggerEffect.Off, TriggerEffect.Off);
                _liveLeft = _liveRight = TriggerEffect.Off;
                _liveHolds = false;
                LiveDriving = false;
                _outOfCarSince = long.MinValue;
            }
            EndRumble();
        }

        // Under _gate: keeps the continuous rumble going while on the road, and lets it end out of the car.
        private void Body(Packet p, PadFeel feel, long now)
        {
            if (!p.HasCar)
            {
                if (_outOfCarSince == long.MinValue) _outOfCarSince = now;
                else if (now - _outOfCarSince >= QuietEndMs) EndRumble();
                return;
            }
            _outOfCarSince = long.MinValue;
            var wanted = feel.kerbs!.Use > 0f || feel.puddles!.Use > 0f || feel.engine!.Use > 0f || feel.impacts!.Use > 0f || feel.shifts!.Use > 0f;
            if (!wanted)
            {
                EndRumble();
                return;
            }
            if (_liveHaptics.Rumble.Ended) Interlocked.CompareExchange(ref _rumble, RumbleOff, RumbleOn);
            if (now < Interlocked.Read(ref _rumbleRetry) || Interlocked.CompareExchange(ref _rumble, RumbleStarting, RumbleOff) != RumbleOff) return;
            var voice = _liveHaptics.Rumble.Ended ? _liveHaptics.Renew() : _liveHaptics.Rumble;
            Task.Run(() =>
            {
                var started = _speaker.Play(voice);
                if (!started) Interlocked.Exchange(ref _rumbleRetry, _clock.ElapsedMilliseconds + LookEveryMs);
                // Ended while starting (the player turned it off, the game paused): start again later.
                Interlocked.Exchange(ref _rumble, started && !voice.Ended ? RumbleOn : RumbleOff);
                if (!started) Interlocked.Increment(ref _changes);
            });
        }

        private void EndRumble()
        {
            _liveHaptics.Rumble.End();
            Interlocked.CompareExchange(ref _rumble, RumbleOff, RumbleOn);
        }

        // Under _gate: the live part found no controller; look again away from the telemetry thread.
        private void LookLater(long now)
        {
            if (now - _lastLook < LookEveryMs || Interlocked.CompareExchange(ref _looking, 1, 0) != 0) return;
            _lastLook = now;
            LookAsync().ContinueWith(t =>
            {
                if (t.Status == TaskStatus.RanToCompletion) Use(t.Result);
                Interlocked.Exchange(ref _looking, 0);
            }, TaskScheduler.Default);
        }
    }
}
