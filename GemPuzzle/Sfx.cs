using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;

namespace GemPuzzle;

/// <summary>
/// Sound effects synthesised in code (no audio assets). Each effect is written once to a temp WAV
/// and played through a small pool of MediaPlayers so rapid sounds can overlap.
/// </summary>
public static class Sfx
{
    private const int Rate = 44100;
    private const int Voices = 4;

    private static readonly Dictionary<string, MediaPlayer[]> Pools = new();
    private static readonly Dictionary<string, int> Next = new();
    public static bool Muted;

    public static void Init()
    {
        try
        {
            string dir = Path.Combine(Path.GetTempPath(), "GemPuzzleSfx");
            Directory.CreateDirectory(dir);

            Register(dir, "select", Note(0.07, 900, 1100, 0.35, 30, 1));
            Register(dir, "swap", Note(0.13, 330, 720, 0.32, 16, 1, 0.25));
            Register(dir, "invalid", Note(0.24, 190, 120, 0.35, 9, 1, 0.55, 0.3));

            double[] steps = { 0, 2, 4, 7, 9, 12 };                      // rising pentatonic per combo level
            for (int n = 1; n <= 6; n++)
            {
                double f = 523.25 * Math.Pow(2, steps[n - 1] / 12.0);
                var buf = new float[(int)(Rate * 0.6)];
                Mix(buf, 0.00, Note(0.40, f, f, 0.38, 8, 1, 0.4, 0.2));
                Mix(buf, 0.05, Note(0.40, f * 1.5, f * 1.5, 0.30, 8, 1, 0.3, 0.1));
                Mix(buf, 0.10, Note(0.40, f * 2, f * 2, 0.22, 9, 1, 0.2));
                Register(dir, "match" + n, buf);
            }

            var gild = new float[(int)(Rate * 0.5)];
            Mix(gild, 0.00, Note(0.30, 1568, 1568, 0.25, 11, 1, 0.2));
            Mix(gild, 0.06, Note(0.30, 2093, 2093, 0.22, 11, 1, 0.2));
            Register(dir, "gild", gild);

            var win = new float[(int)(Rate * 1.5)];
            double[] arp = { 523.25, 659.25, 783.99, 1046.5, 1318.5 };
            for (int i = 0; i < arp.Length; i++) Mix(win, i * 0.12, Note(0.7, arp[i], arp[i], 0.32, 5, 1, 0.4, 0.15));
            Register(dir, "win", win);

            Register(dir, "shuffle", Note(0.4, 260, 1000, 0.28, 3, 1, 0.3));
        }
        catch { Muted = true; }   // never let audio problems break the game
    }

    public static void Play(string name)
    {
        if (Muted || !Pools.TryGetValue(name, out var pool)) return;
        try
        {
            int i = Next[name]; Next[name] = (i + 1) % pool.Length;
            var p = pool[i];
            p.Stop();
            p.Position = TimeSpan.Zero;
            p.Play();
        }
        catch { }
    }

    public static void Match(int combo) => Play("match" + Math.Clamp(combo, 1, 6));

    // ------------------------------------------------------------------ synthesis
    private static void Register(string dir, string name, float[] samples)
    {
        string path = Path.Combine(dir, name + ".wav");
        WriteWav(path, samples);
        var pool = new MediaPlayer[Voices];
        for (int i = 0; i < Voices; i++)
        {
            pool[i] = new MediaPlayer();
            pool[i].Open(new Uri(path));
        }
        Pools[name] = pool;
        Next[name] = 0;
    }

    /// <summary>A decaying tone sweeping f0 to f1 with optional 2nd/3rd harmonics.</summary>
    private static float[] Note(double dur, double f0, double f1, double vol, double decay, double h1, double h2 = 0, double h3 = 0)
    {
        int n = (int)(dur * Rate);
        var b = new float[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / Rate, u = (double)i / n;
            double f = f0 + (f1 - f0) * u;
            phase += 2 * Math.PI * f / Rate;
            double s = h1 * Math.Sin(phase) + h2 * Math.Sin(2 * phase) + h3 * Math.Sin(3 * phase);
            double env = Math.Min(1, t / 0.004) * Math.Exp(-decay * t) * Math.Min(1, (dur - t) / 0.01);
            b[i] = (float)(s * env * vol);
        }
        return b;
    }

    private static void Mix(float[] dest, double startSec, float[] src)
    {
        int off = (int)(startSec * Rate);
        for (int i = 0; i < src.Length && off + i < dest.Length; i++) dest[off + i] += src[i];
    }

    private static void WriteWav(string path, float[] s)
    {
        using var w = new BinaryWriter(File.Create(path));
        int bytes = s.Length * 2;
        w.Write("RIFF"u8.ToArray()); w.Write(36 + bytes); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8.ToArray()); w.Write(bytes);
        foreach (var f in s) w.Write((short)(Math.Clamp(f, -1f, 1f) * 32000));
    }
}
