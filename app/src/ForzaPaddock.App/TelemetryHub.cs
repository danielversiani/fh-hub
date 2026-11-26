using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App
{
    /// <summary>
    /// Receives the game's Data Out on this PC, forwards a copy to another port when asked (so SimHub
    /// and other tools keep working: only one program can listen on a port), and feeds the session.
    /// </summary>
    internal sealed class TelemetryHub : IDisposable
    {
        private readonly object _lock = new object();
        private readonly TelemetrySession _session;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private UdpClient? _listener;
        private UdpClient? _relay;
        private Thread? _receiver;
        private Thread? _demo;
        private volatile bool _demoOn;

        public TelemetryHub(IReferenceStore store, LapStore laps)
        {
            _session = new TelemetrySession(store);
            _session.Laps.LapFinished += laps.Save;
        }

        public int ListenPort { get; private set; }
        public int RelayPort { get; private set; }
        /// <summary>Set when the port could not be opened.</summary>
        public string? Error { get; private set; }
        public bool DemoOn => _demoOn;

        public void Start(int listenPort, int relayPort)
        {
            StopListener();
            ListenPort = listenPort;
            RelayPort = relayPort > 0 && relayPort != listenPort ? relayPort : 0;
            Error = null;
            // Windows lets a socket on 127.0.0.1 take the packets of a program already listening on
            // all addresses (SimHub does), and that program would stop receiving without a word.
            // So a port someone already has is refused, never shared.
            if (IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners().Any(e => e.Port == listenPort))
            {
                Error = T.Format("status.portBusy", listenPort);
                return;
            }
            try
            {
                // Loopback only: the game runs on this PC, and nothing outside it can send to the app.
                _listener = new UdpClient(AddressFamily.InterNetwork) { ExclusiveAddressUse = true };
                _listener.Client.Bind(new IPEndPoint(IPAddress.Loopback, listenPort));
            }
            catch (SocketException)
            {
                Error = T.Format("status.portBusy", listenPort);
                _listener?.Close();
                _listener = null;
                return;
            }
            if (RelayPort > 0) _relay = new UdpClient();
            var listener = _listener;
            var relay = _relay;
            var relayTo = new IPEndPoint(IPAddress.Loopback, RelayPort);
            _receiver = new Thread(() => Receive(listener, relay, relayTo)) { IsBackground = true, Name = "Data Out" };
            _receiver.Start();
        }

        private void Receive(UdpClient listener, UdpClient? relay, IPEndPoint relayTo)
        {
            var from = new IPEndPoint(IPAddress.Any, 0);
            while (true)
            {
                byte[] data;
                try
                {
                    data = listener.Receive(ref from);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (SocketException)
                {
                    // Closed by Stop, or a transient error on Windows (e.g. ICMP reset): keep going
                    // unless the socket is gone.
                    if (listener.Client == null) return;
                    continue;
                }
                if (relay != null)
                {
                    try
                    {
                        relay.Send(data, data.Length, relayTo);
                    }
                    catch (SocketException)
                    {
                        // Nobody listening on the relay port is fine.
                    }
                }
                if (_demoOn) continue;
                var p = Packet.Parse(data, data.Length);
                if (p != null) Push(p);
            }
        }

        private void Push(Packet p)
        {
            lock (_lock) _session.Update(p, _clock.ElapsedMilliseconds);
        }

        public Frame Snapshot()
        {
            lock (_lock) return _session.Snapshot(_clock.ElapsedMilliseconds);
        }

        /// <summary>Made-up laps at the game's pace, to try the boxes without the game.</summary>
        public void SetDemo(bool on)
        {
            if (on == _demoOn) return;
            _demoOn = on;
            if (!on) return;
            _demo = new Thread(DemoLoop) { IsBackground = true, Name = "Demo" };
            _demo.Start();
        }

        private void DemoLoop()
        {
            uint clock = 1000;
            var timer = Stopwatch.StartNew();
            long next = 0;
            while (_demoOn)
            {
                foreach (var p in SyntheticDrive.Event(3, paceGain: 0.015f, carOrdinal: 9999, startClockMs: clock))
                {
                    if (!_demoOn) return;
                    Push(p);
                    clock = p.TimestampMs;
                    next += 1000 / SyntheticDrive.Rate;
                    var wait = next - timer.ElapsedMilliseconds;
                    if (wait > 0) Thread.Sleep((int)wait);
                }
                // A short pause in the menus between events.
                for (var i = 0; i < SyntheticDrive.Rate * 2 && _demoOn; i++)
                {
                    Push(SyntheticDrive.Menu(clock));
                    Thread.Sleep(1000 / SyntheticDrive.Rate);
                }
                next = timer.ElapsedMilliseconds;
            }
        }

        private void StopListener()
        {
            _listener?.Close();
            _listener = null;
            _relay?.Close();
            _relay = null;
            _receiver = null;
        }

        public void Dispose()
        {
            _demoOn = false;
            StopListener();
        }
    }
}
