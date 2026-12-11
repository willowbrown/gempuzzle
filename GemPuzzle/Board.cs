using System;
using System.Collections.Generic;
using System.Linq;

namespace GemPuzzle;

/// <summary>Pure game logic: grid of gems, gilding tiles, matching, gravity.</summary>
public sealed class Board
{
    public const int N = 8;

    public readonly bool[,] Valid = new bool[N, N];
    public readonly int[,] Hits = new int[N, N];      // hits left before the tile turns gold
    public readonly Gem[,] Cells = new Gem[N, N];
    public int Types = 5;

    public static double WX(double col) => col - (N - 1) / 2.0;
    public static double WZ(double row) => row - (N - 1) / 2.0;

    // '#' = tile, '2' = reinforced tile (two matches), '.' = hole
    private static readonly string[][] Masks =
    {
        new[] { "########", "########", "########", "########", "########", "########", "########", "########" },
        new[] { "...##...", "..####..", ".######.", "########", "########", ".######.", "..####..", "...##..." },
        new[] { "########", "########", "##....##", "##....##", "##....##", "##....##", "########", "########" },
        new[] { "########", "########", "##2222##", "##2222##", "##2222##", "##2222##", "########", "########" },
        new[] { "..####..", "..####..", "########", "########", "########", "########", "..####..", "..####.." },
        new[] { "########", ".######.", "..####..", "...##...", "...##...", "..####..", ".######.", "########" },
        new[] { "########", "#......#", "#.####.#", "#.2222.#", "#.2222.#", "#.####.#", "#......#", "########" },
    };

    public static Board ForLevel(int level, Random rng)
    {
        var b = new Board();
        var mask = Masks[(level - 1) % Masks.Length];
        int cycle = (level - 1) / Masks.Length;
        double extra = Math.Min(0.6, 0.25 * cycle);
        for (int r = 0; r < N; r++)
            for (int c = 0; c < N; c++)
            {
                char ch = mask[r][c];
                if (ch == '.') continue;
                b.Valid[r, c] = true;
                b.Hits[r, c] = ch == '2' ? 2 : 1;
                if (ch == '#' && rng.NextDouble() < extra) b.Hits[r, c] = 2;
            }
        b.Types = Math.Min(Meshes.GemTypes, 5 + (level - 1) / 2);
        return b;
    }

    public int CountTiles() { int n = 0; for (int r = 0; r < N; r++) for (int c = 0; c < N; c++) if (Valid[r, c]) n++; return n; }
    public int CountGilded() { int n = 0; for (int r = 0; r < N; r++) for (int c = 0; c < N; c++) if (Valid[r, c] && Hits[r, c] == 0) n++; return n; }
    public bool AllGilded() => CountGilded() == CountTiles();

    /// <summary>Fills the board with a random layout that has no matches but at least one legal move.</summary>
    public void FillInitial(Random rng)
    {
        do
        {
            Array.Clear(Cells);
            for (int r = 0; r < N; r++)
                for (int c = 0; c < N; c++)
                {
                    if (!Valid[r, c]) continue;
                    int t;
                    do { t = rng.Next(Types); } while (WouldRun(r, c, t));
                    Cells[r, c] = new Gem(t) { Row = r, Col = c, X = c, Y = r };
                }
        } while (FindHint() == null);
    }

    private bool Same(int r, int c, int t) => r >= 0 && c >= 0 && Cells[r, c] != null && Cells[r, c].Type == t;
    private bool WouldRun(int r, int c, int t) =>
        (Same(r, c - 1, t) && Same(r, c - 2, t)) || (Same(r - 1, c, t) && Same(r - 2, c, t));

    public void Swap(Gem a, Gem b)
    {
        Cells[a.Row, a.Col] = b;
        Cells[b.Row, b.Col] = a;
        (a.Row, b.Row) = (b.Row, a.Row);
        (a.Col, b.Col) = (b.Col, a.Col);
    }

    /// <summary>All cells in runs of 3+. bonus = extra points for runs longer than 3.</summary>
    public List<(int r, int c)> FindMatches(out int bonus)
    {
        bonus = 0;
        var set = new HashSet<(int, int)>();
        for (int r = 0; r < N; r++)
        {
            int c = 0;
            while (c < N)
            {
                var g = Cells[r, c];
                if (g == null) { c++; continue; }
                int e = c + 1;
                while (e < N && Cells[r, e] != null && Cells[r, e].Type == g.Type) e++;
                if (e - c >= 3) { for (int k = c; k < e; k++) set.Add((r, k)); bonus += (e - c - 3) * 50; }
                c = e;
            }
        }
        for (int c = 0; c < N; c++)
        {
            int r = 0;
            while (r < N)
            {
                var g = Cells[r, c];
                if (g == null) { r++; continue; }
                int e = r + 1;
                while (e < N && Cells[e, c] != null && Cells[e, c].Type == g.Type) e++;
                if (e - r >= 3) { for (int k = r; k < e; k++) set.Add((k, c)); bonus += (e - r - 3) * 50; }
                r = e;
            }
        }
        return set.ToList();
    }

    /// <summary>Returns a swap (two adjacent cells) that creates a match, or null if none exists.</summary>
    public ((int r, int c) a, (int r, int c) b)? FindHint()
    {
        for (int r = 0; r < N; r++)
            for (int c = 0; c < N; c++)
            {
                if (Cells[r, c] == null) continue;
                if (c + 1 < N && Cells[r, c + 1] != null && SwapMatches(r, c, r, c + 1)) return ((r, c), (r, c + 1));
                if (r + 1 < N && Cells[r + 1, c] != null && SwapMatches(r, c, r + 1, c)) return ((r, c), (r + 1, c));
            }
        return null;
    }

    private bool SwapMatches(int r1, int c1, int r2, int c2)
    {
        (Cells[r1, c1], Cells[r2, c2]) = (Cells[r2, c2], Cells[r1, c1]);
        bool ok = FindMatches(out _).Count > 0;
        (Cells[r1, c1], Cells[r2, c2]) = (Cells[r2, c2], Cells[r1, c1]);
        return ok;
    }

    /// <summary>
    /// Drops gems to the lowest free cells of each column and creates new gems above the board.
    /// Returns every gem that has to animate (its Y differs from its Row).
    /// </summary>
    public List<Gem> Collapse(Random rng)
    {
        var moving = new List<Gem>();
        for (int c = 0; c < N; c++)
        {
            var rows = new List<int>();                       // valid rows, bottom to top
            for (int r = N - 1; r >= 0; r--) if (Valid[r, c]) rows.Add(r);
            var existing = rows.Where(r => Cells[r, c] != null).Select(r => Cells[r, c]).ToList();
            foreach (int r in rows) Cells[r, c] = null;

            int k = 0;
            for (; k < existing.Count; k++)
            {
                var g = existing[k];
                g.Row = rows[k]; g.Col = c;
                Cells[g.Row, c] = g;
                if (Math.Abs(g.Y - g.Row) > 1e-6) moving.Add(g);
            }
            for (int spawn = 0; k < rows.Count; k++, spawn++)
            {
                var g = new Gem(rng.Next(Types)) { Row = rows[k], Col = c, X = c, Y = -1 - spawn, Scale = 1 };
                Cells[g.Row, c] = g;
                moving.Add(g);
            }
        }
        return moving;
    }
}
