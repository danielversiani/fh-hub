using System;
using System.IO;
using System.IO.Compression;

namespace ForzaPaddock.App.Obs
{
    /// <summary>
    /// A PNG made fast, for the pictures sent to OBS: RGBA with transparency, rows unfiltered, deflated at
    /// the fastest level. The pictures are mostly see-through, so they stay small. GDI+'s own encoder took
    /// tens of milliseconds a picture, which held OBS to a few pictures a second (owner, 2026-11-28).
    /// </summary>
    internal static class FastPng
    {
        private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
        private static readonly uint[] CrcTable = MakeCrcTable();

        /// <param name="bgra">Rows of 32-bit pixels in memory order B, G, R, A (GDI+'s Format32bppArgb).</param>
        /// <param name="stride">Bytes from one row to the next.</param>
        /// <param name="premultiplied">
        /// The colours are multiplied by their alpha (Format32bppPArgb, how the boxes are drawn): undone
        /// here, on the PNG's own thread, instead of by GDI+ on the app's (2026-11-29).
        /// </param>
        public static byte[] Encode(byte[] bgra, int width, int height, int stride, bool premultiplied = false)
        {
            if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            // The rows as PNG wants them: a filter byte (0, none), then R, G, B, A.
            var rowBytes = width * 4;
            var raw = new byte[(rowBytes + 1) * height];
            var o = 0;
            for (var y = 0; y < height; y++)
            {
                raw[o++] = 0;
                var i = y * stride;
                for (var x = 0; x < width; x++, i += 4)
                {
                    int a = bgra[i + 3];
                    if (!premultiplied || a == 255)
                    {
                        raw[o++] = bgra[i + 2];
                        raw[o++] = bgra[i + 1];
                        raw[o++] = bgra[i];
                    }
                    else if (a == 0)
                    {
                        raw[o++] = 0;
                        raw[o++] = 0;
                        raw[o++] = 0;
                    }
                    else
                    {
                        raw[o++] = (byte)Math.Min(255, (bgra[i + 2] * 255 + a / 2) / a);
                        raw[o++] = (byte)Math.Min(255, (bgra[i + 1] * 255 + a / 2) / a);
                        raw[o++] = (byte)Math.Min(255, (bgra[i] * 255 + a / 2) / a);
                    }
                    raw[o++] = (byte)a;
                }
            }

            using (var png = new MemoryStream(raw.Length / 8 + 256))
            {
                png.Write(Signature, 0, Signature.Length);
                var header = new byte[13];
                BigEndian(header, 0, (uint)width);
                BigEndian(header, 4, (uint)height);
                header[8] = 8; // bits per channel
                header[9] = 6; // RGBA
                Chunk(png, "IHDR", header, header.Length);

                using (var data = new MemoryStream(raw.Length / 8 + 64))
                {
                    // zlib: a header for "deflate, fastest", the deflated rows, then their Adler-32.
                    data.WriteByte(0x78);
                    data.WriteByte(0x01);
                    using (var deflate = new DeflateStream(data, CompressionLevel.Fastest, leaveOpen: true))
                        deflate.Write(raw, 0, raw.Length);
                    var adler = new byte[4];
                    BigEndian(adler, 0, Adler32(raw));
                    data.Write(adler, 0, 4);
                    Chunk(png, "IDAT", data.GetBuffer(), (int)data.Length);
                }
                Chunk(png, "IEND", new byte[0], 0);
                return png.ToArray();
            }
        }

        private static void Chunk(Stream s, string type, byte[] data, int length)
        {
            var head = new byte[8];
            BigEndian(head, 0, (uint)length);
            for (var i = 0; i < 4; i++) head[4 + i] = (byte)type[i];
            s.Write(head, 0, 8);
            s.Write(data, 0, length);
            var crc = 0xFFFFFFFFu;
            for (var i = 4; i < 8; i++) crc = CrcTable[(crc ^ head[i]) & 0xFF] ^ (crc >> 8);
            for (var i = 0; i < length; i++) crc = CrcTable[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
            var tail = new byte[4];
            BigEndian(tail, 0, crc ^ 0xFFFFFFFFu);
            s.Write(tail, 0, 4);
        }

        private static uint Adler32(byte[] data)
        {
            uint a = 1, b = 0;
            var i = 0;
            while (i < data.Length)
            {
                // Sums stay under 2^32 for 5,552 bytes at a time.
                var end = Math.Min(data.Length, i + 5552);
                for (; i < end; i++)
                {
                    a += data[i];
                    b += a;
                }
                a %= 65521;
                b %= 65521;
            }
            return (b << 16) | a;
        }

        private static void BigEndian(byte[] b, int at, uint v)
        {
            b[at] = (byte)(v >> 24);
            b[at + 1] = (byte)(v >> 16);
            b[at + 2] = (byte)(v >> 8);
            b[at + 3] = (byte)v;
        }

        private static uint[] MakeCrcTable()
        {
            var table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                var c = n;
                for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                table[n] = c;
            }
            return table;
        }
    }
}
