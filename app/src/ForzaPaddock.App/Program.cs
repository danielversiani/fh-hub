using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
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
            // The player's language, before any text is made (the pictures of --preview too).
            T.Use(AppSettings.Load().Language);
            // Another language for the pictures of --preview, without touching the settings.
            var language = Array.IndexOf(args, "--lang");
            if (language >= 0 && language + 1 < args.Length)
            {
                T.Use(args[language + 1]);
                args = args.Where((a, i) => i != language && i != language + 1).ToArray();
            }
            if (args.Length >= 2 && args[0] == "--preview-3d")
            {
                Application.EnableVisualStyles();
                Preview.Render3D(args[1], args.Length >= 3 ? args[2] : null);
                return;
            }
            if (args.Length >= 2 && args[0] == "--see-through")
            {
                Preview.SeeThroughCheck(args[1]);
                return;
            }
            if (args.Length >= 3 && args[0] == "--ocr")
            {
                Preview.Ocr(args[1], args.Skip(2).ToArray());
                return;
            }
            if (args.Length >= 2 && args[0] == "--preview")
            {
                Application.EnableVisualStyles();
                Preview.Render(args[1], args.Length >= 3 ? args[2] : null);
                return;
            }
            if (args.Length >= 2 && args[0] == "--obs-bench")
            {
                Preview.ObsBench(args[1]);
                return;
            }
            if (args.Length >= 1 && args[0] == "--pad-probe")
            {
                var silent = Array.IndexOf(args, "--silent-test");
                Pad.PadProbeReport.Write(args.Length >= 2 && args[1] != "--silent-test" ? args[1] : null,
                                         silent >= 0 && silent + 1 < args.Length ? args[silent + 1] : null);
                return;
            }
            if (args.Length >= 2 && args[0] == "--perf-bench")
            {
                PerfBench.Run(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--obs-demo")
            {
                Preview.ObsDemo(int.Parse(args[1], CultureInfo.InvariantCulture));
                return;
            }
            if (args.Length >= 2 && args[0] == "--send-demo")
            {
                SendDemo(int.Parse(args[1], CultureInfo.InvariantCulture));
                return;
            }
#if COLLABORATOR
            // A local test server instead of the site (pnpm collab:local).
            var api = Array.IndexOf(args, "--collab-api");
            if (api >= 0 && api + 1 < args.Length) Collab.CollabClient.Api = args[api + 1];
            var selfTest = Array.IndexOf(args, "--collab-selftest");
            if (selfTest >= 0 && selfTest + 2 < args.Length)
            {
                Collab.CollabUi.SelfTest(args[selfTest + 1], args[selfTest + 2]);
                return;
            }
#endif
            // One copy at a time: two would fight over the Data Out port.
            using (var single = new Mutex(true, "ForzaPaddock.App", out var first))
            {
                // Restarted by the app itself (a new language): wait for the old copy to close.
                if (!first && args.Contains("--restarted"))
                {
                    try
                    {
                        first = single.WaitOne(TimeSpan.FromSeconds(20));
                    }
                    catch (AbandonedMutexException)
                    {
                        first = true;
                    }
                }
                if (!first)
                {
                    MessageBox.Show(T.Get("already.running"), "Forza Paddock");
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Power.KeepFullSpeed();
                Application.Run(new MainForm(startHidden: args.Contains("--autostart"), loadPreset: args.Contains("--load-preset")));
                GC.KeepAlive(single);
            }
        }

        /// <summary>
        /// Asks Windows not to slow the app down when it is in the background (the game has the focus):
        /// Windows 11 can run such programs in "efficiency mode", with slower processors and coarser
        /// timers, and the boxes would move in jumps. Ignored on Windows versions without it.
        /// </summary>
        private static class Power
        {
            [StructLayout(LayoutKind.Sequential)]
            private struct ThrottlingState
            {
                public uint Version;
                public uint ControlMask;
                public uint StateMask;
            }

            private const int ProcessPowerThrottling = 4;
            private const uint ExecutionSpeed = 0x1;
            private const uint IgnoreTimerResolution = 0x4;

            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool SetProcessInformation(IntPtr process, int informationClass, ref ThrottlingState information, uint size);

            public static void KeepFullSpeed()
            {
                try
                {
                    // Control these two, with their state off: never throttled.
                    var state = new ThrottlingState { Version = 1, ControlMask = ExecutionSpeed | IgnoreTimerResolution, StateMask = 0 };
                    SetProcessInformation(Process.GetCurrentProcess().Handle, ProcessPowerThrottling, ref state, (uint)Marshal.SizeOf(typeof(ThrottlingState)));
                }
                catch (EntryPointNotFoundException)
                {
                    // Windows 7: no such thing.
                }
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
