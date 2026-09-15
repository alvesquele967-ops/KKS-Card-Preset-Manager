using System;
using System.IO;
using System.Text;

namespace YuyeCardImporter
{
    internal sealed class PngInspection
    {
        public bool IsValidPng { get; set; }
        public bool IsCharacterCard { get; set; }
        public bool IsSceneCard { get; set; }
        public long PngEndOffset { get; set; }
        public long TrailingBytes { get; set; }
        public string CardFormat { get; set; }
    }

    internal static class PngCardInspector
    {
        private static readonly byte[] PngSignature =
            { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        public static PngInspection Inspect(string path)
        {
            PngInspection result = new PngInspection();
            result.CardFormat = string.Empty;

            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 65536, FileOptions.SequentialScan))
            using (BinaryReader reader = new BinaryReader(stream))
            {
                if (stream.Length < 20 || !Matches(reader.ReadBytes(8), PngSignature))
                    return result;

                while (stream.Position + 12 <= stream.Length)
                {
                    byte[] lengthBytes = reader.ReadBytes(4);
                    uint length = ReadBigEndianUInt32(lengthBytes);
                    byte[] typeBytes = reader.ReadBytes(4);
                    string type = Encoding.ASCII.GetString(typeBytes);

                    long next = stream.Position + (long)length + 4L;
                    if (next < stream.Position || next > stream.Length)
                        return result;

                    stream.Position = next;
                    if (type == "IEND")
                    {
                        result.IsValidPng = true;
                        result.PngEndOffset = stream.Position;
                        result.TrailingBytes = stream.Length - stream.Position;
                        break;
                    }
                }

                if (!result.IsValidPng || result.TrailingBytes <= 0)
                    return result;

                int sampleLength = (int)Math.Min(result.TrailingBytes, 131072L);
                byte[] sample = reader.ReadBytes(sampleLength);

                if (HasSceneVersionHeader(sample))
                {
                    result.IsSceneCard = true;
                    result.CardFormat = "KKS Scene";
                }
                else if (ContainsAscii(sample, "KoiKatuCharaSun"))
                {
                    result.IsCharacterCard = true;
                    result.CardFormat = "KKS";
                }
                else if (ContainsAscii(sample, "KoiKatuCharaSP") ||
                         ContainsAscii(sample, "KoiKatuChara"))
                {
                    result.IsCharacterCard = true;
                    result.CardFormat = "KK";
                }
                else if (ContainsAscii(sample, "EroMakeChara"))
                {
                    result.IsCharacterCard = true;
                    result.CardFormat = "EC";
                }
            }

            return result;
        }

        private static bool HasSceneVersionHeader(byte[] data)
        {
            if (data == null || data.Length < 8) return false;
            int length = data[0];
            if (length < 5 || length > 24 || data.Length < length + 1) return false;
            string version = Encoding.ASCII.GetString(data, 1, length);
            int dots = 0;
            foreach (char c in version)
            {
                if (c == '.') { dots++; continue; }
                if (c < '0' || c > '9') return false;
            }
            return dots >= 2;
        }

        private static bool Matches(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length)
                return false;
            for (int i = 0; i < left.Length; i++)
                if (left[i] != right[i]) return false;
            return true;
        }

        private static uint ReadBigEndianUInt32(byte[] bytes)
        {
            if (bytes == null || bytes.Length != 4) return 0;
            return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) |
                   ((uint)bytes[2] << 8) | bytes[3];
        }

        private static bool ContainsAscii(byte[] data, string value)
        {
            byte[] pattern = Encoding.ASCII.GetBytes(value);
            for (int i = 0; i <= data.Length - pattern.Length; i++)
            {
                int j;
                for (j = 0; j < pattern.Length; j++)
                    if (data[i + j] != pattern[j]) break;
                if (j == pattern.Length) return true;
            }
            return false;
        }
    }
}
