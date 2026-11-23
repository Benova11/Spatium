using System.IO;
using System.IO.Compression;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// A 16-bit greyscale PNG writer (Sprint 6 T2: the Moon's relief heights), for data Unity's own encoders would round to 8 bits.
    /// Samples big-endian, one filter byte (none) a row, zlib-wrapped deflate, CRCs per chunk.
    /// </summary>
    static class Png16
    {
        static readonly uint[] Crc = BuildCrc();

        /// <param name="samples">width × height samples, two bytes each, big-endian, rows top to bottom.</param>
        public static byte[] Encode(byte[] samples, int width, int height)
        {
            var raw = new MemoryStream(samples.Length + height);
            int stride = width * 2;
            for (int y = 0; y < height; y++)
            {
                raw.WriteByte(0);
                raw.Write(samples, y * stride, stride);
            }

            byte[] data = raw.ToArray();
            var compressed = new MemoryStream();
            // zlib: CMF/FLG (deflate, 32 KB window, default level), the deflate stream, then the Adler-32 of the data.
            compressed.WriteByte(0x78);
            compressed.WriteByte(0x9C);
            using (var deflate = new DeflateStream(compressed, CompressionLevel.Optimal, true))
            {
                deflate.Write(data, 0, data.Length);
            }

            uint adler = Adler32(data);
            compressed.WriteByte((byte)(adler >> 24));
            compressed.WriteByte((byte)(adler >> 16));
            compressed.WriteByte((byte)(adler >> 8));
            compressed.WriteByte((byte)adler);

            var png = new MemoryStream();
            png.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, 0, 8);
            var header = new byte[13];
            WriteUInt(header, 0, (uint)width);
            WriteUInt(header, 4, (uint)height);
            header[8] = 16;   // bit depth
            header[9] = 0;    // greyscale
            Chunk(png, "IHDR", header);
            Chunk(png, "IDAT", compressed.ToArray());
            Chunk(png, "IEND", new byte[0]);
            return png.ToArray();
        }

        static void Chunk(Stream stream, string type, byte[] data)
        {
            var length = new byte[4];
            WriteUInt(length, 0, (uint)data.Length);
            stream.Write(length, 0, 4);
            var body = new byte[4 + data.Length];
            for (int i = 0; i < 4; i++)
            {
                body[i] = (byte)type[i];
            }

            System.Array.Copy(data, 0, body, 4, data.Length);
            stream.Write(body, 0, body.Length);
            var crc = new byte[4];
            WriteUInt(crc, 0, Checksum(body));
            stream.Write(crc, 0, 4);
        }

        static void WriteUInt(byte[] buffer, int offset, uint value)
        {
            buffer[offset] = (byte)(value >> 24);
            buffer[offset + 1] = (byte)(value >> 16);
            buffer[offset + 2] = (byte)(value >> 8);
            buffer[offset + 3] = (byte)value;
        }

        static uint Checksum(byte[] bytes)
        {
            uint c = 0xffffffffu;
            for (int i = 0; i < bytes.Length; i++)
            {
                c = Crc[(c ^ bytes[i]) & 0xff] ^ (c >> 8);
            }

            return c ^ 0xffffffffu;
        }

        static uint[] BuildCrc()
        {
            var table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++)
                {
                    c = (c & 1) != 0 ? 0xedb88320u ^ (c >> 1) : c >> 1;
                }

                table[n] = c;
            }

            return table;
        }

        static uint Adler32(byte[] data)
        {
            uint a = 1, b = 0;
            for (int i = 0; i < data.Length; i++)
            {
                a = (a + data[i]) % 65521u;
                b = (b + a) % 65521u;
            }

            return (b << 16) | a;
        }
    }
}
