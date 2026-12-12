#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
namespace GemPuzzle {

/// <summary>A single jewel. X/Y are in cell units so they can be animated between cells.</summary>
public sealed class Gem
{
    public int T;
    public double X, Y, S = 1, A = 1;
}

/// <summary>Pure game rules: grid, gold tiles, matching, level layouts. No UI code.</summary>
public sealed class Board
{
    public const int N = 8;
    public Gem?[,] G = new Gem?[N, N];
    public int[,] Tiles = new int[N, N];   // layers still to clear (0 = gold)
    public int[,] Req = new int[N, N];     // layers the level started with
    public int NTypes = 6;
    private readonly Random _rng = new();

    private static readonly Func<int, int, bool>[] Patterns =
    {
        (r, c) => r >= 6,
        (r, c) => r == c || r + c == N - 1,
        (r, c) => r >= 1 && r <= 6 && c >= 1 && c <= 6 && (r == 1 || r == 6 || c == 1 || c == 6),
        (r, c) => c == 3 || c == 4 || r == 3 || r == 4,
        (r, c) => r == 0 || c == 0 || r == N - 1 || c == N - 1,
        (r, c) => (r + c) % 2 == 0,
        (r, c) => Math.Abs(r - 3.5) + Math.Abs(c - 3.5) <= 4,
        (r, c) => true,
    };

    public int RandType() => _rng.Next(NTypes);
    public Gem NewGem(int t, int r, int c) => new() { T = t, X = c, Y = r };

    public void LoadLevel(int n, bool fill = true)
    {
        NTypes = n >= 6 ? 7 : 6;
        var pat = Patterns[(n - 1) % Patterns.Length];
        int loop = (n - 1) / Patterns.Length;
        double dbl = Math.Min(0.35, Math.Max(0, (n - 4) * 0.03));
        for (int r = 0; r < N; r++)
            for (int c = 0; c < N; c++)
            {
                int L = 0;
                if (pat(r, c) || (loop > 0 && (r * 5 + c * 3 + n) % 11 == 0))
                {
                    L = 1;
                    uint h = unchecked((uint)(r * 31 + c * 17 + n * 13 + 1) * 2654435761u);
                    if (h % 100 / 100.0 < dbl) L = 2;
                }
                Req[r, c] = Tiles[r, c] = L;
            }
        if (fill) Fill();
    }

    /// <summary>Rebuild a saved position: level layout plus the saved jewels and remaining tile layers.</summary>
    public bool Restore(int level, int[] types, int[] tiles)
    {
        if (types.Length != N * N || tiles.Length != N * N) return false;
        LoadLevel(level, fill: false);
        for (int i = 0; i < N * N; i++)
        {
            int r = i / N, c = i % N;
            if (types[i] < 0 || types[i] >= NTypes || tiles[i] < 0 || tiles[i] > Req[r, c]) return false;
            Tiles[r, c] = tiles[i];
            G[r, c] = NewGem(types[i], r, c);
        }
        return !HasMatch();
    }

    public (int cells, int layers, int totalLayers) Remaining()
    {
        int n = 0, l = 0, t = 0;
        for (int r = 0; r < N; r++)
            for (int c = 0; c < N; c++)
            {
                t += Req[r, c];
                if (Tiles[r, c] > 0) { n++; l += Tiles[r, c]; }
            }
        return (n, l, t);
    }

    public void Fill()
    {
        do
        {
            for (int r = 0; r < N; r++)
                for (int c = 0; c < N; c++)
                {
                    int t, tries = 0;
                    do
                    {
                        t = RandType(); tries++;
                    } while (tries < 30 && (
                        (c >= 2 && G[r, c - 1]!.T == t && G[r, c - 2]!.T == t) ||
                        (r >= 2 && G[r - 1, c]!.T == t && G[r - 2, c]!.T == t)));
                    G[r, c] = NewGem(t, r, c);
                }
        } while (HasMatch() || FindMoves().Count == 0);
    }

    public (List<(int r, int c)> cells, List<int> groups) FindMatches()
    {
        var mark = new bool[N, N];
        var groups = new List<int>();
        for (int r = 0; r < N; r++)
        {
            int c = 0;
            while (c < N)
            {
                var g = G[r, c]; int e = c + 1;
                if (g != null) while (e < N && G[r, e] != null && G[r, e]!.T == g.T) e++;
                if (g != null && e - c >= 3) { for (int k = c; k < e; k++) mark[r, k] = true; groups.Add(e - c); }
                c = e;
            }
        }
        for (int c = 0; c < N; c++)
        {
            int r = 0;
            while (r < N)
            {
                var g = G[r, c]; int e = r + 1;
                if (g != null) while (e < N && G[e, c] != null && G[e, c]!.T == g.T) e++;
                if (g != null && e - r >= 3) { for (int k = r; k < e; k++) mark[k, c] = true; groups.Add(e - r); }
                r = e;
            }
        }
        var list = new List<(int, int)>();
        for (int r = 0; r < N; r++) for (int c = 0; c < N; c++) if (mark[r, c]) list.Add((r, c));
        return (list, groups);
    }

    public bool HasMatch() => FindMatches().cells.Count > 0;

    public void Swap((int r, int c) a, (int r, int c) b) => (G[a.r, a.c], G[b.r, b.c]) = (G[b.r, b.c], G[a.r, a.c]);

    public List<((int r, int c) a, (int r, int c) b)> FindMoves()
    {
        var mv = new List<((int, int), (int, int))>();
        for (int r = 0; r < N; r++)
            for (int c = 0; c < N; c++)
                foreach (var (dr, dc) in new[] { (0, 1), (1, 0) })
                {
                    int r2 = r + dr, c2 = c + dc;
                    if (r2 >= N || c2 >= N) continue;
                    Swap((r, c), (r2, c2));
                    bool ok = HasMatch();
                    Swap((r, c), (r2, c2));
                    if (ok) mv.Add(((r, c), (r2, c2)));
                }
        return mv;
    }

    /// <summary>Re-deal the existing jewel types until there are no matches but at least one move.</summary>
    public void Reshuffle()
    {
        var ts = new List<int>();
        foreach (var g in G) ts.Add(g!.T);
        for (int tries = 0; tries < 200; tries++)
        {
            for (int i = ts.Count - 1; i > 0; i--) { int j = _rng.Next(i + 1); (ts[i], ts[j]) = (ts[j], ts[i]); }
            int k = 0;
            foreach (var g in G) g!.T = ts[k++];
            if (!HasMatch() && FindMoves().Count > 0) return;
        }
        Fill();
    }
}
}
