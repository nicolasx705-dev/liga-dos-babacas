using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace LigaDosBabacasLauncher
{
    public class DeltaInfo
    {
        public string from, asset, sha256, source_sha256;
        public long bytes;
    }

    public static class PatchDelta
    {
        public static bool Matches(string path, string hash)
        {
            if (String.IsNullOrEmpty(hash) || !File.Exists(path)) return false;
            using (var sha = SHA256.Create())
            using (var f = File.OpenRead(path))
                return String.Equals(hash, BitConverter.ToString(sha.ComputeHash(f)).Replace("-", ""), StringComparison.OrdinalIgnoreCase);
        }

        public static void Build(string original, string delta, string result, long length, string expected)
        {
            if (length <= 0 || length > Int32.MaxValue) throw new InvalidDataException();
            using (var src = File.OpenRead(original))
            using (var file = File.OpenRead(delta))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var r = new BinaryReader(gzip))
            using (var dst = new FileStream(result, FileMode.CreateNew, FileAccess.Write))
            {
                if (r.ReadInt32() != 0x3144424C) throw new InvalidDataException();
                var buf = new byte[131072];
                while (dst.Position < length)
                {
                    int offset = r.ReadInt32(), count = r.ReadInt32();
                    if (offset < -1 || count <= 0 || count > length - dst.Position) throw new InvalidDataException();
                    Stream input = gzip;
                    if (offset >= 0)
                    {
                        if (count > src.Length - offset) throw new InvalidDataException();
                        src.Position = offset;
                        input = src;
                    }
                    while (count > 0)
                    {
                        int n = input.Read(buf, 0, Math.Min(count, buf.Length));
                        if (n == 0) throw new EndOfStreamException();
                        dst.Write(buf, 0, n);
                        count -= n;
                    }
                }
                if (gzip.ReadByte() != -1) throw new InvalidDataException();
                dst.Flush(true);
            }
            if (!Matches(result, expected)) throw new InvalidDataException("Falha na verificação do patch.");
        }
    }
}
