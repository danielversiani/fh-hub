using System;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>How the controller is plugged in: the report's frame differs.</summary>
    public enum PadLink
    {
        Usb,
        Bluetooth,
    }

    /// <summary>
    /// The output report that sets a DualSense's adaptive triggers (ADR-0026). It marks only the
    /// trigger bits as valid, so the rumble, the light bar and the LEDs stay with whoever drives them
    /// (Steam Input, the game, another program).
    /// </summary>
    /// <remarks>
    /// <para>The layout is a public fact, written down by the Linux driver (hid-playstation) and many
    /// tools; no code is copied from them. A 47-byte block is common to both links:</para>
    /// <list type="bullet">
    /// <item>byte 0, valid flags: 0x04 the right trigger, 0x08 the left trigger;</item>
    /// <item>bytes 10–20, the right trigger's effect; bytes 21–31, the left trigger's.</item>
    /// </list>
    /// <para>By USB the block follows the report ID 0x02. By Bluetooth the report is 0x31, then a byte
    /// with a 4-bit sequence number in its high half, then the tag 0x10, then the block; the last four
    /// of its 78 bytes hold a CRC-32 (little-endian) of the seed byte 0xA2 followed by bytes 0–73.</para>
    /// <para>Windows wants the buffer as long as the device's own output report, so the app pads these
    /// with zeros up to it.</para>
    /// </remarks>
    public static class DualSenseReport
    {
        public const byte UsbId = 0x02;
        public const byte BluetoothId = 0x31;
        public const int CommonLength = 47;
        public const int UsbLength = 1 + CommonLength;
        public const int BluetoothLength = 78;

        public const byte RightTriggerFlag = 0x04;
        public const byte LeftTriggerFlag = 0x08;
        public const int RightTriggerOffset = 10;
        public const int LeftTriggerOffset = 21;

        private const byte BluetoothTag = 0x10;
        private const byte BluetoothCrcSeed = 0xA2;

        /// <summary>Where the common block starts in a report of this link.</summary>
        public static int CommonStart(PadLink link) => link == PadLink.Usb ? 1 : 3;

        /// <summary>
        /// A report that sets the triggers given and leaves the rest of the controller alone; a null
        /// trigger is left as it is. The sequence counts Bluetooth reports (0–15, it wraps).
        /// </summary>
        public static byte[] Triggers(PadLink link, TriggerEffect? left, TriggerEffect? right, int sequence = 0)
        {
            var common = new byte[CommonLength];
            byte flags = 0;
            if (right != null)
            {
                flags |= RightTriggerFlag;
                right.CopyTo(common, RightTriggerOffset);
            }
            if (left != null)
            {
                flags |= LeftTriggerFlag;
                left.CopyTo(common, LeftTriggerOffset);
            }
            common[0] = flags;
            return Frame(link, common, sequence);
        }

        /// <summary>Wraps a 47-byte common block in the frame of its link.</summary>
        public static byte[] Frame(PadLink link, byte[] common, int sequence = 0)
        {
            if (common.Length != CommonLength) throw new ArgumentException("The common block has 47 bytes.", nameof(common));
            if (link == PadLink.Usb)
            {
                var usb = new byte[UsbLength];
                usb[0] = UsbId;
                Buffer.BlockCopy(common, 0, usb, 1, CommonLength);
                return usb;
            }
            var bt = new byte[BluetoothLength];
            bt[0] = BluetoothId;
            bt[1] = (byte)((sequence & 0x0F) << 4);
            bt[2] = BluetoothTag;
            Buffer.BlockCopy(common, 0, bt, 3, CommonLength);
            var crc = Crc32.Compute(BluetoothCrcSeed, bt, 0, BluetoothLength - 4);
            bt[74] = (byte)crc;
            bt[75] = (byte)(crc >> 8);
            bt[76] = (byte)(crc >> 16);
            bt[77] = (byte)(crc >> 24);
            return bt;
        }

        /// <summary>The report's bytes copied into a buffer of the device's own length, padded with zeros.</summary>
        public static byte[] Padded(byte[] report, int length)
        {
            if (length < report.Length) throw new ArgumentException("The device's report is shorter than the DualSense's.", nameof(length));
            var buffer = new byte[length];
            Buffer.BlockCopy(report, 0, buffer, 0, report.Length);
            return buffer;
        }
    }

    /// <summary>The common CRC-32 (the one of zip and Ethernet: reflected, polynomial 0xEDB88320).</summary>
    public static class Crc32
    {
        private static readonly uint[] Table = MakeTable();

        private static uint[] MakeTable()
        {
            var table = new uint[256];
            for (var n = 0u; n < 256; n++)
            {
                var c = n;
                for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                table[n] = c;
            }
            return table;
        }

        public static uint Compute(byte[] data, int offset, int count) => Finish(Update(0xFFFFFFFFu, data, offset, count));

        /// <summary>The CRC of one seed byte followed by the data (the DualSense's Bluetooth check).</summary>
        public static uint Compute(byte seed, byte[] data, int offset, int count) =>
            Finish(Update(Update(0xFFFFFFFFu, new[] { seed }, 0, 1), data, offset, count));

        private static uint Update(uint crc, byte[] data, int offset, int count)
        {
            for (var i = offset; i < offset + count; i++) crc = Table[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
            return crc;
        }

        private static uint Finish(uint crc) => ~crc;
    }
}
