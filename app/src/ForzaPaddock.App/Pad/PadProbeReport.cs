using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace ForzaPaddock.App.Pad
{
    /// <summary>
    /// <c>--pad-probe [file]</c>: what the app finds of a DualSense, without writing anything to it (the
    /// HID side, the link, the report length and the sound card). Writes to the file, or to the console.
    /// For developers.
    /// </summary>
    internal static class PadProbeReport
    {
        public static void Write(string? file, string? silentTestOn = null)
        {
            var text = new StringBuilder();
            if (silentTestOn != null) SilentTest(silentTestOn, text);
            var hid = DualSenseHid.Find();
            text.AppendLine("hid.state: " + hid.State);
            if (hid.State == PadState.Ready || hid.State == PadState.Busy)
            {
                text.AppendLine("hid.model: " + hid.Model);
                text.AppendLine("hid.link: " + hid.Link);
                text.AppendLine("hid.outputLength: " + hid.OutputLength.ToString(CultureInfo.InvariantCulture));
                text.AppendLine("hid.path: " + hid.Path);
            }
            if (hid.Error.Length > 0) text.AppendLine("hid.error: " + hid.Error);
            var speaker = PadSpeaker.Find();
            text.AppendLine("speaker.found: " + speaker.Found);
            if (speaker.Found)
            {
                text.AppendLine("speaker.name: " + speaker.Name);
                text.AppendLine("speaker.channels: " + speaker.Channels.ToString(CultureInfo.InvariantCulture));
                text.AppendLine("speaker.rate: " + speaker.Rate.ToString(CultureInfo.InvariantCulture));
            }
            else if (speaker.State != 0)
            {
                text.AppendLine("speaker.name: " + speaker.Name);
                text.AppendLine("speaker.state: " + speaker.State.ToString(CultureInfo.InvariantCulture) + (speaker.Disabled ? " (turned off in Windows)" : ""));
            }
            if (speaker.Error.Length > 0) text.AppendLine("speaker.error: " + speaker.Error);
            if (file != null) File.WriteAllText(file, text.ToString(), new UTF8Encoding(false));
            else Console.Write(text.ToString());
        }

        /// <summary>
        /// Runs the haptics sound for a second on another sound card, at volume 0, so it plays only
        /// silence: checks the Windows audio code without a controller and without a sound.
        /// </summary>
        private static void SilentTest(string cardName, StringBuilder text)
        {
            using (var speaker = new PadSpeaker(new[] { cardName }, needActuators: false) { Volume = 0f })
            {
                var played = speaker.Play(ForzaPaddock.Core.Pad.HapticSamples.Make(ForzaPaddock.Core.Pad.HapticSample.Crash));
                System.Threading.Thread.Sleep(1200);
                text.AppendLine("silent.card: " + speaker.Probe.Name);
                text.AppendLine("silent.format: " + speaker.Probe.Channels.ToString(CultureInfo.InvariantCulture) + " ch, " + speaker.Probe.Rate.ToString(CultureInfo.InvariantCulture) + " Hz");
                text.AppendLine("silent.started: " + played);
                text.AppendLine("silent.running: " + speaker.Running);
                text.AppendLine("silent.frames: " + speaker.FramesWritten.ToString(CultureInfo.InvariantCulture));
                if (speaker.Error.Length > 0) text.AppendLine("silent.error: " + speaker.Error);
            }
        }
    }
}
