using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace Phosphor94
{
    /// <summary>
    /// Compact single-line share code encoder/decoder (BR1:&lt;base64url(deflate(payload+crc32))&gt;)
    /// for custom maps with strict validation and IEEE 802.3 CRC32 integrity checks.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class MapShareCode
    {
        private const string Prefix = "BR1:";
        private const byte FormatVersion = 1;
        private const int HeaderSize = 7; // version(1) + theme(1) + width(2) + height(2) + nameLen(1)
        private const int CrcSize = 4;
        private const int MaxNameBytes = 48;
        private const int MaxDecompressedBytes = 65536;

        private static uint[] _crcTable;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _crcTable = null;
        }

        public static string Encode(CustomMapEntry entry)
        {
            if (entry == null)
                entry = CustomMapRepository.CreateBlankDraft();

            string[] rows = CustomMapRepository.SanitizeRows(entry.Rows);
            int height = rows.Length;
            int width = rows[0].Length;
            byte themeByte = (byte)CustomMapRepository.SanitizeTheme(entry.Theme);
            string cleanName = CustomMapRepository.SanitizeName(entry.Name, "自定义");
            byte[] nameBytes = Encoding.UTF8.GetBytes(cleanName);
            int nameLen = nameBytes.Length;
            if (nameLen > MaxNameBytes)
            {
                int safeLen = 0;
                for (int i = 0; i < cleanName.Length; i++)
                {
                    int charBytes = Encoding.UTF8.GetByteCount(cleanName, i, 1);
                    if (safeLen + charBytes > MaxNameBytes) break;
                    safeLen += charBytes;
                }
                nameLen = safeLen;
            }

            int payloadSize = HeaderSize + nameLen + (width * height);
            byte[] buffer = new byte[payloadSize + CrcSize];

            int offset = 0;
            buffer[offset++] = FormatVersion;
            buffer[offset++] = themeByte;
            buffer[offset++] = (byte)(width & 0xFF);
            buffer[offset++] = (byte)((width >> 8) & 0xFF);
            buffer[offset++] = (byte)(height & 0xFF);
            buffer[offset++] = (byte)((height >> 8) & 0xFF);
            buffer[offset++] = (byte)nameLen;

            for (int i = 0; i < nameLen; i++)
                buffer[offset++] = nameBytes[i];

            for (int r = 0; r < height; r++)
            {
                string row = rows[r];
                for (int c = 0; c < width; c++)
                    buffer[offset++] = (byte)row[c];
            }

            uint crc = ComputeCrc32(buffer, 0, payloadSize);
            buffer[offset++] = (byte)(crc & 0xFF);
            buffer[offset++] = (byte)((crc >> 8) & 0xFF);
            buffer[offset++] = (byte)((crc >> 16) & 0xFF);
            buffer[offset++] = (byte)((crc >> 24) & 0xFF);

            byte[] compressed;
            using (var ms = new MemoryStream())
            {
                using (var deflate = new DeflateStream(ms, System.IO.Compression.CompressionLevel.Optimal, true))
                {
                    deflate.Write(buffer, 0, buffer.Length);
                }
                compressed = ms.ToArray();
            }

            return Prefix + ToBase64Url(compressed);
        }

        public static bool TryDecode(string rawInput, out CustomMapEntry entry, out string error)
        {
            entry = null;
            error = null;

            string compact = StripWhitespace(rawInput);
            if (string.IsNullOrEmpty(compact))
            {
                error = "剪贴板为空";
                return false;
            }

            if (compact.Length < Prefix.Length ||
                !compact.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            {
                error = "无效的分享码";
                return false;
            }

            string body = compact.Substring(Prefix.Length);
            if (string.IsNullOrEmpty(body) || !TryFromBase64Url(body, out byte[] compressed))
            {
                error = "无效的分享码";
                return false;
            }

            if (!TryDecompress(compressed, out byte[] raw))
            {
                error = "分享码已损坏";
                return false;
            }

            int minBytes = HeaderSize + (CustomMapRepository.MinWidth * CustomMapRepository.MinHeight) + CrcSize;
            if (raw.Length < minBytes)
            {
                error = "分享码已损坏";
                return false;
            }

            int payloadSize = raw.Length - CrcSize;
            uint storedCrc =
                (uint)raw[payloadSize] |
                ((uint)raw[payloadSize + 1] << 8) |
                ((uint)raw[payloadSize + 2] << 16) |
                ((uint)raw[payloadSize + 3] << 24);
            uint computedCrc = ComputeCrc32(raw, 0, payloadSize);

            if (storedCrc != computedCrc)
            {
                error = "分享码已损坏";
                return false;
            }

            byte version = raw[0];
            byte themeByte = raw[1];
            int width = raw[2] | (raw[3] << 8);
            int height = raw[4] | (raw[5] << 8);
            int nameLen = raw[6];

            if (version != FormatVersion ||
                themeByte > 2 ||
                width < CustomMapRepository.MinWidth || width > CustomMapRepository.MaxWidth ||
                height < CustomMapRepository.MinHeight || height > CustomMapRepository.MaxHeight ||
                nameLen > MaxNameBytes)
            {
                error = "分享码已损坏";
                return false;
            }

            int tileCount = width * height;
            if (HeaderSize + nameLen + tileCount != payloadSize)
            {
                error = "分享码已损坏";
                return false;
            }

            string rawName = Encoding.UTF8.GetString(raw, HeaderSize, nameLen);
            string cleanName = CustomMapRepository.SanitizeName(rawName, "导入地图");

            int tilesOffset = HeaderSize + nameLen;
            string[] rows = new string[height];
            char[] rowBuf = new char[width];

            for (int r = 0; r < height; r++)
            {
                int rowStart = tilesOffset + r * width;
                for (int c = 0; c < width; c++)
                {
                    byte b = raw[rowStart + c];
                    char ch = (char)b;
                    if (b >= 128 || !CustomMapRepository.IsValidTileChar(ch))
                    {
                        error = "分享码含非法图块";
                        return false;
                    }
                    rowBuf[c] = ch;
                }
                rows[r] = new string(rowBuf);
            }

            entry = new CustomMapEntry
            {
                Id = null,
                Name = cleanName,
                Theme = (SectorTheme)themeByte,
                Rows = rows
            };
            return true;
        }

        private static string StripWhitespace(string input)
        {
            if (string.IsNullOrEmpty(input))
                return string.Empty;

            var sb = new StringBuilder(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                char ch = input[i];
                if (!char.IsWhiteSpace(ch))
                    sb.Append(ch);
            }
            return sb.ToString();
        }

        private static string ToBase64Url(byte[] bytes)
        {
            string b64 = Convert.ToBase64String(bytes);
            return b64.Replace('+', '-').Replace('/', '_').TrimEnd('=');
        }

        private static bool TryFromBase64Url(string input, out byte[] bytes)
        {
            bytes = null;
            int mod = input.Length % 4;
            if (mod == 1)
                return false;

            string b64 = input.Replace('-', '+').Replace('_', '/');
            if (mod == 2) b64 += "==";
            else if (mod == 3) b64 += "=";

            try
            {
                bytes = Convert.FromBase64String(b64);
                return bytes != null && bytes.Length > 0;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryDecompress(byte[] compressed, out byte[] decompressed)
        {
            decompressed = null;
            try
            {
                using (var input = new MemoryStream(compressed))
                using (var deflate = new DeflateStream(input, CompressionMode.Decompress))
                using (var output = new MemoryStream())
                {
                    byte[] chunk = new byte[4096];
                    int total = 0;
                    int read;
                    while ((read = deflate.Read(chunk, 0, chunk.Length)) > 0)
                    {
                        total += read;
                        if (total > MaxDecompressedBytes)
                            return false;
                        output.Write(chunk, 0, read);
                    }
                    decompressed = output.ToArray();
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static uint ComputeCrc32(byte[] data, int offset, int count)
        {
            uint[] table = GetCrcTable();
            uint crc = 0xFFFFFFFFu;
            int end = offset + count;
            for (int i = offset; i < end; i++)
            {
                byte idx = (byte)((crc ^ data[i]) & 0xFFu);
                crc = (crc >> 8) ^ table[idx];
            }
            return crc ^ 0xFFFFFFFFu;
        }

        private static uint[] GetCrcTable()
        {
            if (_crcTable != null)
                return _crcTable;

            uint[] table = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int k = 0; k < 8; k++)
                {
                    if ((c & 1u) != 0)
                        c = 0xEDB88320u ^ (c >> 1);
                    else
                        c >>= 1;
                }
                table[i] = c;
            }
            _crcTable = table;
            return _crcTable;
        }
    }
}
