using System;
using System.IO;

namespace GarminMusicManager.Core.Library
{
    public static class AudioSniffer
    {
        public static bool LooksLikeAudio(string path)
        {
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite))
                {
                    byte[] header = new byte[16];
                    int read = stream.Read(header, 0, header.Length);
                    return LooksLikeAudio(header, read);
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool LooksLikeAudio(byte[] header, int length)
        {
            if (header == null || length < 4) return false;
            if (StartsWith(header, length, 0, "ID3")) return true;
            if (header[0] == 0xFF && (header[1] & 0xE0) == 0xE0) return true;
            if (length >= 8 && header[4] == 'f' && header[5] == 't'
                && header[6] == 'y' && header[7] == 'p') return true;
            if (length >= 12 && StartsWith(header, length, 0, "RIFF")
                && header[8] == 'W' && header[9] == 'A' && header[10] == 'V' && header[11] == 'E')
                return true;
            if (StartsWith(header, length, 0, "OggS")) return true;
            if (StartsWith(header, length, 0, "fLaC")) return true;
            if (header[0] == 0x30 && header[1] == 0x26 && header[2] == 0xB2 && header[3] == 0x75)
                return true;
            return false;
        }

        private static bool StartsWith(byte[] data, int length, int offset, string ascii)
        {
            if (offset + ascii.Length > length) return false;
            for (int i = 0; i < ascii.Length; i++)
                if (data[offset + i] != (byte)ascii[i]) return false;
            return true;
        }
    }
}
