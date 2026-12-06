using System.IO;
using System.IO.Compression;

namespace CoopSpectator.Infrastructure
{
    internal static class CoopOpenSeaWirePayload
    {
        internal static byte[] Compress(byte[] bytes)
        {
            using (var output = new MemoryStream())
            {
                using (var gzip = new GZipStream(output, CompressionLevel.Fastest, true))
                    gzip.Write(bytes, 0, bytes.Length);
                return output.ToArray();
            }
        }

        internal static byte[] Expand(byte[] bytes, int maxWireBytes, int maxExpandedBytes)
        {
            if (bytes == null || bytes.Length < 2 || bytes.Length > maxWireBytes) return null;
            // Legacy payloads are JSON objects. The gzip header identifies
            // compressed payloads without changing the fragment format.
            if (bytes[0] != 0x1f || bytes[1] != 0x8b) return bytes;

            using (var input = new MemoryStream(bytes, false))
            using (var gzip = new GZipStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                var buffer = new byte[8192];
                int count;
                while ((count = gzip.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (output.Length + count > maxExpandedBytes) return null;
                    output.Write(buffer, 0, count);
                }
                return output.ToArray();
            }
        }
    }
}
