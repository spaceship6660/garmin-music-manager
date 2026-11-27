using System.IO;
using System.Text;

namespace GarminMusicManager.Core.Import
{
    public static class ToneWav
    {
        public static byte[] CreateSilence(int sampleRate, int seconds)
        {
            int dataSize = sampleRate * seconds * 2;
            using (MemoryStream memory = new MemoryStream(44 + dataSize))
            using (BinaryWriter writer = new BinaryWriter(memory, Encoding.ASCII))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + dataSize);
                writer.Write(Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(sampleRate);
                writer.Write(sampleRate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(dataSize);
                writer.Write(new byte[dataSize]);
                writer.Flush();
                return memory.ToArray();
            }
        }
    }
}
