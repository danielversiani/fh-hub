using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Windows.Forms;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // Before anything can touch WebView2: its DLLs live inside this .exe.
            WebView2Host.InstallResolver();
            if (args.Length >= 2 && args[0] == "--preview-3d")
            {
                Application.EnableVisualStyles();
                Preview.Render3D(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--preview")
            {
                Application.EnableVisualStyles();
                Preview.Render(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--send-demo")
            {
                SendDemo(int.Parse(args[1], CultureInfo.InvariantCulture));
                return;
            }
            // One copy at a time: two would fight over the Data Out port.
            using (var single = new Mutex(true, "ForzaPaddock.App", out var first))
            {
                if (!first)
                {
                    MessageBox.Show(T.Get("already.running"), "Forza Paddock");
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(startHidden: args.Contains("--autostart")));
                GC.KeepAlive(single);
            }
        }

        /// <summary>
        /// <c>--send-demo &lt;port&gt;</c>: sends three made-up laps to that port on this PC, like the
        /// game's Data Out, to test the app (or the relay) without the game. For developers.
        /// </summary>
        private static void SendDemo(int port)
        {
            using (var udp = new UdpClient())
            {
                var to = new IPEndPoint(IPAddress.Loopback, port);
                var clock = Stopwatch.StartNew();
                long next = 0;
                foreach (var p in SyntheticDrive.Event(3, paceGain: 0.015f))
                {
                    var bytes = p.ToBytes();
                    udp.Send(bytes, bytes.Length, to);
                    next += 1000 / SyntheticDrive.Rate;
                    var wait = next - clock.ElapsedMilliseconds;
                    if (wait > 0) Thread.Sleep((int)wait);
                }
                var menu = SyntheticDrive.Menu(0).ToBytes();
                udp.Send(menu, menu.Length, to);
            }
        }
    }
}
