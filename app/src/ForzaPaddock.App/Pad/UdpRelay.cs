using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace ForzaPaddock.App.Pad
{
    /// <summary>
    /// Passes UDP messages on unchanged, both ways, on the loopback: what a client sends to the listening
    /// port goes to the target, and the target's answers go back to the client that last wrote. Each
    /// message is handed to <see cref="Seen"/> after it was passed on, so watching never slows it down.
    /// </summary>
    /// <remarks>
    /// Listens on 127.0.0.1 and, when the PC has it, on ::1 (a program that sends to "localhost" may use
    /// either). One thread per socket, stopped by closing the sockets.
    /// </remarks>
    internal sealed class UdpRelay : IDisposable
    {
        // Windows reports an unreachable port on the next receive of a UDP socket; this turns that off.
        private const int SioUdpConnReset = -1744830452;

        private readonly int _listenPort;
        private readonly IPEndPoint _target;
        private readonly object _gate = new object();
        private UdpClient? _v4, _v6, _up;
        private volatile UdpClient? _replyVia;
        private volatile IPEndPoint? _replyTo;
        private volatile bool _running;
        private int _fromClient, _fromTarget;

        /// <param name="seen">Each message after it was passed on: the UTC time it arrived (ticks), true when it came from the client, and its bytes.</param>
        public UdpRelay(int listenPort, IPEndPoint target, Action<long, bool, byte[]> seen)
        {
            _listenPort = listenPort;
            _target = target;
            Seen = seen;
        }

        public Action<long, bool, byte[]> Seen { get; }
        public bool Running => _running;
        public int FromClient => Volatile.Read(ref _fromClient);
        public int FromTarget => Volatile.Read(ref _fromTarget);

        /// <summary>Opens the sockets and starts passing on. Throws <see cref="SocketException"/> when the port is taken.</summary>
        public void Start()
        {
            lock (_gate)
            {
                if (_running) return;
                try
                {
                    _v4 = Bind(IPAddress.Loopback, _listenPort);
                    _up = Bind(IPAddress.Loopback, 0);
                }
                catch (SocketException)
                {
                    Close();
                    throw;
                }
                try
                {
                    _v6 = Bind(IPAddress.IPv6Loopback, _listenPort);
                }
                catch (SocketException)
                {
                    _v6 = null;
                }
                Interlocked.Exchange(ref _fromClient, 0);
                Interlocked.Exchange(ref _fromTarget, 0);
                _replyTo = null;
                _replyVia = null;
                _running = true;
                Run("v4", () => FromClientLoop(_v4!, _up!));
                if (_v6 != null)
                {
                    var v6 = _v6;
                    Run("v6", () => FromClientLoop(v6, _up!));
                }
                var up = _up;
                Run("answers", () => FromTargetLoop(up!));
            }
        }

        public void Stop()
        {
            lock (_gate)
            {
                _running = false;
                Close();
            }
        }

        public void Dispose() => Stop();

        private static UdpClient Bind(IPAddress address, int port)
        {
            var client = new UdpClient(address.AddressFamily);
            try
            {
                client.Client.IOControl((IOControlCode)SioUdpConnReset, new byte[] { 0, 0, 0, 0 }, null);
            }
            catch (SocketException)
            {
            }
            try
            {
                client.Client.Bind(new IPEndPoint(address, port));
            }
            catch
            {
                client.Close();
                throw;
            }
            return client;
        }

        // Under _gate.
        private void Close()
        {
            _v4?.Close();
            _v6?.Close();
            _up?.Close();
            _v4 = _v6 = _up = null;
        }

        private static void Run(string name, ThreadStart loop) =>
            new Thread(loop) { IsBackground = true, Name = "UDP relay " + name }.Start();

        private void FromClientLoop(UdpClient socket, UdpClient up)
        {
            var any = new IPEndPoint(socket.Client.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0);
            while (_running)
            {
                var from = any;
                var data = Receive(socket, ref from);
                if (data == null) return;
                if (data.Length == 0) continue;
                var at = DateTime.UtcNow.Ticks;
                _replyTo = from;
                _replyVia = socket;
                if (!Send(up, data, _target)) return;
                Interlocked.Increment(ref _fromClient);
                Seen(at, true, data);
            }
        }

        private void FromTargetLoop(UdpClient up)
        {
            while (_running)
            {
                var from = new IPEndPoint(IPAddress.Any, 0);
                var data = Receive(up, ref from);
                if (data == null) return;
                if (data.Length == 0) continue;
                var at = DateTime.UtcNow.Ticks;
                var to = _replyTo;
                var via = _replyVia;
                if (to != null && via != null) Send(via, data, to);
                Interlocked.Increment(ref _fromTarget);
                Seen(at, false, data);
            }
        }

        /// <summary>The next message; empty to skip (an unreachable port reported late), null once the socket closed.</summary>
        private static byte[]? Receive(UdpClient socket, ref IPEndPoint from)
        {
            try
            {
                return socket.Receive(ref from);
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset || e.SocketErrorCode == SocketError.MessageSize)
            {
                return new byte[0];
            }
            catch (Exception e) when (e is SocketException || e is ObjectDisposedException)
            {
                return null;
            }
        }

        /// <summary>False once the socket closed; a message that could not go is dropped, as UDP would.</summary>
        private static bool Send(UdpClient socket, byte[] data, IPEndPoint to)
        {
            try
            {
                socket.Send(data, data.Length, to);
                return true;
            }
            catch (SocketException)
            {
                return true;
            }
            catch (ObjectDisposedException)
            {
                return false;
            }
        }
    }
}
