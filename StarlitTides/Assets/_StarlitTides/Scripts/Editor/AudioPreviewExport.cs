// Renders every generated sound to WAV files so the soundtrack can be auditioned outside the game.
//
//   Starlit Tides > Audio > Export Preview WAVs   (writes to Builds/AudioPreview, then opens the folder)
//   batch: -executeMethod StarlitTides.EditorTools.AudioPreviewExport.Batch [-audioOut <folder>]
//
// Per zone: bed, drive, full (both stems as heard at full intensity), arrival sting, ambience layer.
// Per boss: core, rage, full, intro sting, calmed sting. Then every effect variant and the shared loops.
// The log lists how long each piece took to render (the game renders them on background threads).

using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace StarlitTides.EditorTools
{
    public static class AudioPreviewExport
    {
        [MenuItem("Starlit Tides/Audio/Export Preview WAVs")]
        public static void Export()
        {
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Builds", "AudioPreview");
            Run(dir);
            EditorUtility.RevealInFinder(dir);
        }

        public static void Batch()
        {
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Builds", "AudioPreview");
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-audioOut") dir = args[i + 1];
            Run(dir);
        }

        static void Run(string dir)
        {
            Directory.CreateDirectory(dir);
            Stopwatch total = Stopwatch.StartNew();
            Parallel.For(0, 6, z =>
            {
                Stopwatch w = Stopwatch.StartNew();
                RenderedTrack t = MusicComposer.Zone(z);
                long ms = w.ElapsedMilliseconds;
                Write(dir, "zone" + z + "_bed", t.bed);
                Write(dir, "zone" + z + "_drive", t.drive);
                Write(dir, "zone" + z + "_full", Sum(t.bed, 0.8f, t.drive, 1f));
                Write(dir, "zone" + z + "_sting", t.sting);
                Write(dir, "zone" + z + "_ambience", t.ambience);
                Debug.Log("[AudioPreview] zone " + z + " rendered in " + ms + " ms");

                w.Restart();
                RenderedTrack b = MusicComposer.Boss(z);
                ms = w.ElapsedMilliseconds;
                Write(dir, "boss" + z + "_core", b.bed);
                Write(dir, "boss" + z + "_rage", b.drive);
                Write(dir, "boss" + z + "_full", Sum(b.bed, 0.8f, b.drive, 1f));
                Write(dir, "boss" + z + "_intro", b.sting);
                Write(dir, "boss" + z + "_calmed", b.sting2);
                Debug.Log("[AudioPreview] boss " + z + " rendered in " + ms + " ms");
            });

            Stopwatch fw = Stopwatch.StartNew();
            var fx = SoundBank.Effects();
            Debug.Log("[AudioPreview] effects rendered in " + fw.ElapsedMilliseconds + " ms");
            foreach (var kv in fx)
                for (int i = 0; i < kv.Value.Count; i++) Write(dir, "fx_" + kv.Key + (kv.Value.Count > 1 ? "_" + i : ""), kv.Value[i]);

            fw.Restart();
            Write(dir, "loop_sea", SoundBank.Waves());
            Write(dir, "loop_wind", SoundBank.Wind());
            Write(dir, "loop_rain", SoundBank.Rain());
            Write(dir, "loop_boat", SoundBank.BoatWater());
            Debug.Log("[AudioPreview] loops rendered in " + fw.ElapsedMilliseconds + " ms");
            Debug.Log("[AudioPreview] done in " + total.ElapsedMilliseconds + " ms -> " + dir);
        }

        static float[] Sum(float[] a, float ga, float[] b, float gb)
        {
            float[] o = new float[Math.Max(a.Length, b.Length)];
            for (int i = 0; i < o.Length; i++)
            {
                float v = (i < a.Length ? a[i] * ga : 0f) + (i < b.Length ? b[i] * gb : 0f);
                o[i] = Math.Max(-1f, Math.Min(1f, v));
            }
            return o;
        }

        /// <summary>16-bit stereo PCM WAV.</summary>
        static void Write(string dir, string name, float[] stereo)
        {
            if (stereo == null) return;
            using (var fs = new FileStream(Path.Combine(dir, name + ".wav"), FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int bytes = stereo.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes);
                w.Write(new[] { 'W', 'A', 'V', 'E' });
                w.Write(new[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)2);
                w.Write(Synth.Rate); w.Write(Synth.Rate * 4); w.Write((short)4); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
                foreach (float f in stereo) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(f * 32767f), -32768, 32767));
            }
        }
    }
}
