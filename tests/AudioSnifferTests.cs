using System.Text;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.Tests
{
    public static class AudioSnifferTests
    {
        [Test]
        public static void DetectsKnownSignatures()
        {
            Check.True(AudioSniffer.LooksLikeAudio(Encoding.ASCII.GetBytes("ID3\u0004\u0000\u0000"),
                6), "id3");
            byte[] riff = new byte[12];
            riff[0] = (byte)'R'; riff[1] = (byte)'I'; riff[2] = (byte)'F'; riff[3] = (byte)'F';
            riff[8] = (byte)'W'; riff[9] = (byte)'A'; riff[10] = (byte)'V'; riff[11] = (byte)'E';
            Check.True(AudioSniffer.LooksLikeAudio(riff, riff.Length), "wav");
            byte[] ftyp = new byte[12];
            ftyp[4] = (byte)'f'; ftyp[5] = (byte)'t'; ftyp[6] = (byte)'y'; ftyp[7] = (byte)'p';
            Check.True(AudioSniffer.LooksLikeAudio(ftyp, ftyp.Length), "m4a");
            Check.True(AudioSniffer.LooksLikeAudio(Encoding.ASCII.GetBytes("OggS"), 4), "ogg");
            Check.True(AudioSniffer.LooksLikeAudio(Encoding.ASCII.GetBytes("fLaC"), 4), "flac");
            Check.True(AudioSniffer.LooksLikeAudio(new byte[] { 0xFF, 0xFB, 0x90, 0x00 }, 4), "mp3");
        }

        [Test]
        public static void RejectsUnknownBytes()
        {
            Check.True(!AudioSniffer.LooksLikeAudio(new byte[] { 1, 2, 3, 4, 5, 6 }, 6),
                "random bytes");
            Check.True(!AudioSniffer.LooksLikeAudio(new byte[] { 1, 2 }, 2), "too short");
        }
    }
}
