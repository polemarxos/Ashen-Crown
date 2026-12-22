using System.Collections.Generic;
using System.IO;
using System.Text;

namespace AshenCrown
{
    /// <summary>Writes JPEG frames as an MJPEG .avi (plays in VLC, Windows Media Player / Films &amp; TV, browsers via a player).</summary>
    public static class MjpegAvi
    {
        public static byte[] Build(IList<byte[]> jpegs, int width, int height, float fps)
        {
            int n = jpegs.Count;
            int rate = UnityEngine.Mathf.Max(1, UnityEngine.Mathf.RoundToInt(fps));
            int maxFrame = 0; foreach (var j in jpegs) maxFrame = UnityEngine.Mathf.Max(maxFrame, j.Length);
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms, Encoding.ASCII);
            void Four(string s) => w.Write(Encoding.ASCII.GetBytes(s));
            Four("RIFF"); long riffSize = ms.Position; w.Write(0); Four("AVI ");
            // header list
            Four("LIST"); long hdrlSize = ms.Position; w.Write(0); Four("hdrl");
            Four("avih"); w.Write(56);
            w.Write(1000000 / rate); w.Write(maxFrame * rate); w.Write(0); w.Write(0x10);   // AVIF_HASINDEX
            w.Write(n); w.Write(0); w.Write(1); w.Write(maxFrame); w.Write(width); w.Write(height);
            w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            Four("LIST"); long strlSize = ms.Position; w.Write(0); Four("strl");
            Four("strh"); w.Write(56);
            Four("vids"); Four("MJPG"); w.Write(0); w.Write((short)0); w.Write((short)0); w.Write(0);
            w.Write(1); w.Write(rate); w.Write(0); w.Write(n); w.Write(maxFrame); w.Write(-1); w.Write(0);
            w.Write((short)0); w.Write((short)0); w.Write((short)width); w.Write((short)height);
            Four("strf"); w.Write(40);
            w.Write(40); w.Write(width); w.Write(height); w.Write((short)1); w.Write((short)24); Four("MJPG");
            w.Write(width * height * 3); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            Patch(w, strlSize); Patch(w, hdrlSize);
            // frames
            Four("LIST"); long moviSize = ms.Position; w.Write(0); long moviStart = ms.Position; Four("movi");
            var offs = new List<int>(n);
            foreach (var j in jpegs)
            {
                offs.Add((int)(ms.Position - moviStart));
                Four("00dc"); w.Write(j.Length); w.Write(j);
                if ((j.Length & 1) == 1) w.Write((byte)0);
            }
            Patch(w, moviSize);
            Four("idx1"); w.Write(n * 16);
            for (int i = 0; i < n; i++) { Four("00dc"); w.Write(0x10); w.Write(offs[i]); w.Write(jpegs[i].Length); }
            Patch(w, riffSize);
            w.Flush();
            return ms.ToArray();
        }

        static void Patch(BinaryWriter w, long sizePos)
        {
            long end = w.BaseStream.Position;
            w.BaseStream.Position = sizePos;
            w.Write((int)(end - sizePos - 4));
            w.BaseStream.Position = end;
        }
    }
}
