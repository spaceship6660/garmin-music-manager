using System.Text;
using GarminMusicManager.Core.Import;

namespace GarminMusicManager.Tests
{
    public static class ToneWavTests
    {
        [Test]
        public static void CreatesValidPcmSilence()
        {
            byte[] wav = ToneWav.CreateSilence(44100, 1);
            Check.Equal(44 + 44100 * 2, wav.Length, "wav length");
            Check.Equal("RIFF", Encoding.ASCII.GetString(wav, 0, 4), "riff");
            Check.Equal("WAVE", Encoding.ASCII.GetString(wav, 8, 4), "wave");
            Check.Equal("fmt ", Encoding.ASCII.GetString(wav, 12, 4), "fmt");
            Check.Equal("data", Encoding.ASCII.GetString(wav, 36, 4), "data");
            Check.Equal(88200, wav.Length - 44, "data bytes");
        }
    }
}
