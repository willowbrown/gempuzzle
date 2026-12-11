using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace GemPuzzle;

/// <summary>Procedural 3D meshes and materials (no external assets needed).</summary>
public static class Meshes
{
    public const int GemTypes = 7;

    public static readonly Color[] GemColors =
    {
        Color.FromRgb(228, 20, 50),    // ruby
        Color.FromRgb(20, 190, 90),    // emerald
        Color.FromRgb(30, 95, 245),    // sapphire
        Color.FromRgb(250, 190, 10),   // topaz
        Color.FromRgb(170, 60, 235),   // amethyst
        Color.FromRgb(200, 230, 255),  // diamond
        Color.FromRgb(255, 120, 10),   // citrine
    };

    // ---- mesh builder: flat shaded, each facet gets a texture coordinate that picks a shade ---------
    private sealed class MeshBuilder
    {
        private readonly List<Point3D> _p = new();
        private readonly List<Vector3D> _n = new();
        private readonly List<Point> _uv = new();
        private readonly List<int> _i = new();
        private readonly Point3D _center;
        private int _facet;
        private static readonly Vector3D Key = Normalized(new Vector3D(-0.35, 0.85, 0.4));

        public MeshBuilder(Point3D center) { _center = center; }

        private static Vector3D Normalized(Vector3D v) { v.Normalize(); return v; }

        public void Tri(Point3D a, Point3D b, Point3D c, bool newFacet = true)
        {
            var n = Vector3D.CrossProduct(b - a, c - a);
            if (n.LengthSquared < 1e-12) return;
            var mid = new Point3D((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3);
            if (Vector3D.DotProduct(n, mid - _center) < 0) { (b, c) = (c, b); n = -n; }
            n.Normalize();
            if (newFacet) _facet++;

            // Fake "reflection": brightness from the facet normal plus a per-facet offset so
            // neighbouring facets contrast strongly, like a cut stone.
            double t1 = 0.5 + 0.5 * Vector3D.DotProduct(n, Key);
            double alt = (_facet * 0.6180339887) % 1.0;
            double shade = n.Y > 0.93 ? 0.80 : Math.Clamp(0.10 + 0.55 * t1 + 0.40 * alt, 0.04, 1.0);

            int s = _p.Count;
            _p.Add(a); _p.Add(b); _p.Add(c);
            _n.Add(n); _n.Add(n); _n.Add(n);
            var uv = new Point(shade, 0.5);
            _uv.Add(uv); _uv.Add(uv); _uv.Add(uv);
            _i.Add(s); _i.Add(s + 1); _i.Add(s + 2);
        }

        public void Quad(Point3D a, Point3D b, Point3D c, Point3D d) { Tri(a, b, c); Tri(a, c, d, false); }

        public MeshGeometry3D Build()
        {
            var m = new MeshGeometry3D
            {
                Positions = new Point3DCollection(_p),
                Normals = new Vector3DCollection(_n),
                TextureCoordinates = new PointCollection(_uv),
                TriangleIndices = new Int32Collection(_i)
            };
            m.Freeze();
            return m;
        }
    }

    private readonly record struct Ring(double R, double Y, double Off);

    /// <summary>
    /// Builds a faceted gem by lofting rings. Rings whose angular offsets differ by half a step are
    /// joined with triangles (antiprism), which gives the kite/triangle facets of a brilliant cut.
    /// </summary>
    private static MeshGeometry3D Faceted(Ring[] rg, int seg, double rot, bool cap, double sx = 1, double sz = 1)
    {
        double mid = (rg[0].Y + rg[^1].Y) / 2;
        var mb = new MeshBuilder(new Point3D(0, mid, 0));
        Point3D P(int k, int j)
        {
            double a = rot + 2 * Math.PI * (j + rg[k].Off) / seg;
            return new Point3D(rg[k].R * Math.Cos(a) * sx, rg[k].Y, rg[k].R * Math.Sin(a) * sz);
        }
        for (int k = 0; k < rg.Length - 1; k++)
        {
            var A = rg[k]; var B = rg[k + 1];
            for (int j = 0; j < seg; j++)
            {
                if (A.R < 1e-6) mb.Tri(P(k, j), P(k + 1, j), P(k + 1, j + 1));
                else if (B.R < 1e-6) mb.Tri(P(k, j), P(k, j + 1), P(k + 1, j));
                else if (Math.Abs(A.Off - B.Off) < 1e-6) mb.Quad(P(k, j), P(k, j + 1), P(k + 1, j + 1), P(k + 1, j));
                else if (B.Off > A.Off)
                {
                    mb.Tri(P(k, j), P(k, j + 1), P(k + 1, j));
                    mb.Tri(P(k, j + 1), P(k + 1, j + 1), P(k + 1, j));
                }
                else
                {
                    mb.Tri(P(k, j - 1), P(k, j), P(k + 1, j));
                    mb.Tri(P(k, j), P(k + 1, j + 1), P(k + 1, j));
                }
            }
        }
        int top = rg.Length - 1;
        if (cap && rg[top].R > 1e-6)
        {
            var c = new Point3D(0, rg[top].Y, 0);
            for (int j = 0; j < seg; j++) mb.Tri(c, P(top, j), P(top, j + 1), j == 0);   // one flat table facet
        }
        return mb.Build();
    }

    private static MeshGeometry3D Box(double w, double h, double d)
    {
        double x = w / 2, y = h / 2, z = d / 2;
        var mb = new MeshBuilder(new Point3D(0, 0, 0));
        var v = new[]
        {
            new Point3D(-x,-y,-z), new Point3D(x,-y,-z), new Point3D(x,y,-z), new Point3D(-x,y,-z),
            new Point3D(-x,-y, z), new Point3D(x,-y, z), new Point3D(x,y, z), new Point3D(-x,y, z)
        };
        mb.Quad(v[0], v[1], v[2], v[3]); mb.Quad(v[4], v[5], v[6], v[7]);
        mb.Quad(v[0], v[1], v[5], v[4]); mb.Quad(v[3], v[2], v[6], v[7]);
        mb.Quad(v[0], v[3], v[7], v[4]); mb.Quad(v[1], v[2], v[6], v[5]);
        return mb.Build();
    }

    // ---- gem cuts ------------------------------------------------------------------------------
    private static Ring[] Brilliant(double girdle) => new[]
    {
        new Ring(0, 0, 0),
        new Ring(girdle * 0.42, 0.17, 0.5),      // pavilion
        new Ring(girdle, 0.37, 0),               // girdle (bottom)
        new Ring(girdle, 0.45, 0),               // girdle (top)
        new Ring(girdle * 0.84, 0.56, 0.5),      // crown / bezel
        new Ring(girdle * 0.57, 0.66, 0),        // table edge
    };

    private static readonly MeshGeometry3D[] _gemMeshes =
    {
        // ruby: round brilliant
        Faceted(Brilliant(0.47), 12, 0, true),
        // emerald: rectangular step cut with clipped corners
        Faceted(new[]
        {
            new Ring(0, 0.04, 0), new Ring(0.22, 0.14, 0), new Ring(0.42, 0.26, 0), new Ring(0.55, 0.36, 0),
            new Ring(0.55, 0.48, 0), new Ring(0.47, 0.56, 0), new Ring(0.38, 0.62, 0), new Ring(0.29, 0.66, 0)
        }, 8, Math.PI / 8, true, 1.0, 0.74),
        // sapphire: hexagon brilliant
        Faceted(Brilliant(0.52), 6, 0, true),
        // topaz: oval brilliant
        Faceted(Brilliant(0.52), 10, 0, true, 1.12, 0.82),
        // amethyst: crystal point
        Faceted(new[] { new Ring(0, 0, 0), new Ring(0.33, 0.20, 0), new Ring(0.33, 0.60, 0), new Ring(0, 0.94, 0) }, 6, Math.PI / 6, false),
        // diamond: princess (square) brilliant
        Faceted(Brilliant(0.62), 4, Math.PI / 4, true),
        // citrine: pentagon brilliant
        Faceted(Brilliant(0.55), 5, -Math.PI / 2, true),
    };

    public static MeshGeometry3D GemMesh(int type) => _gemMeshes[type];

    private static Color Scale(Color c, double f) =>
        Color.FromRgb((byte)Math.Min(255, c.R * f), (byte)Math.Min(255, c.G * f), (byte)Math.Min(255, c.B * f));

    private static Color Lerp(Color a, Color b, double t) =>
        Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    /// <summary>Horizontal gradient: dark facets on the left, colour in the middle, bright flashes on the right.</summary>
    private static Brush FacetGradient(Color c, double f)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
        b.GradientStops.Add(new GradientStop(Scale(c, 0.10 * f), 0.00));
        b.GradientStops.Add(new GradientStop(Scale(c, 0.45 * f), 0.30));
        b.GradientStops.Add(new GradientStop(Scale(c, 1.00 * f), 0.55));
        b.GradientStops.Add(new GradientStop(Scale(Lerp(c, Colors.White, 0.25), f), 0.78));
        b.GradientStops.Add(new GradientStop(Scale(Lerp(c, Colors.White, 0.70), f), 1.00));
        b.Freeze();
        return b;
    }

    private static Material Shiny(Color diffuse, Color emissive, double specPower, Color? spec = null)
    {
        var g = new MaterialGroup();
        g.Children.Add(new DiffuseMaterial(new SolidColorBrush(diffuse)));
        g.Children.Add(new SpecularMaterial(new SolidColorBrush(spec ?? Colors.White), specPower));
        g.Children.Add(new EmissiveMaterial(new SolidColorBrush(emissive)));
        g.Freeze();
        return g;
    }

    private static readonly Material[] _gemMaterials = BuildGemMaterials();
    private static Material[] BuildGemMaterials()
    {
        var m = new Material[GemTypes];
        for (int i = 0; i < GemTypes; i++)
        {
            var g = new MaterialGroup();
            // Yellow has two bright channels and clips to cream under the lights, so topaz is rendered darker.
            bool yellow = i == 3;
            g.Children.Add(new DiffuseMaterial(FacetGradient(GemColors[i], yellow ? 0.80 : 0.75)));
            g.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(yellow ? (byte)55 : (byte)75, yellow ? (byte)55 : (byte)75, yellow ? (byte)55 : (byte)75)), 120));
            g.Children.Add(new EmissiveMaterial(FacetGradient(GemColors[i], yellow ? 0.16 : 0.22)));   // self-lit so facets glow
            g.Freeze();
            m[i] = g;
        }
        return m;
    }
    public static Material GemMaterial(int type) => _gemMaterials[type];

    // ---- sparkles (particles) and glints --------------------------------------------------------
    public static readonly MeshGeometry3D Spark = Faceted(new[] { new Ring(0, -0.12, 0), new Ring(0.12, 0, 0), new Ring(0, 0.12, 0) }, 4, 0, false);

    /// <summary>Flat four-point star lying in the XZ plane, used for glints on gems.</summary>
    public static readonly MeshGeometry3D Star = BuildStar();
    private static MeshGeometry3D BuildStar()
    {
        var mb = new MeshBuilder(new Point3D(0, -1, 0));
        const double L = 0.5, w = 0.07;
        mb.Quad(new Point3D(-L, 0, 0), new Point3D(0, 0, -w), new Point3D(L, 0, 0), new Point3D(0, 0, w));
        mb.Quad(new Point3D(0, 0, -L), new Point3D(-w, 0, 0), new Point3D(0, 0, L), new Point3D(w, 0, 0));
        return mb.Build();
    }
    public static readonly Material GlintMaterial = MakeGlint();
    private static Material MakeGlint()
    {
        var g = new MaterialGroup();
        g.Children.Add(new DiffuseMaterial(Brushes.White));
        g.Children.Add(new EmissiveMaterial(Brushes.White));
        g.Freeze();
        return g;
    }

    private static readonly Material[] _sparkMaterials = BuildSparkMaterials();
    private static Material[] BuildSparkMaterials()
    {
        var m = new Material[GemTypes + 1];
        for (int i = 0; i < GemTypes; i++)
        {
            var g = new MaterialGroup();
            g.Children.Add(new DiffuseMaterial(new SolidColorBrush(GemColors[i])));
            g.Children.Add(new EmissiveMaterial(new SolidColorBrush(Scale(GemColors[i], 0.9))));
            g.Freeze();
            m[i] = g;
        }
        var gold = new MaterialGroup();
        gold.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(255, 215, 80))));
        gold.Children.Add(new EmissiveMaterial(new SolidColorBrush(Color.FromRgb(255, 200, 60))));
        gold.Freeze();
        m[GemTypes] = gold;
        return m;
    }
    public static Material SparkMaterial(int idx) => _sparkMaterials[idx];
    public const int GoldSpark = GemTypes;

    // ---- board pieces --------------------------------------------------------------------------
    public static readonly MeshGeometry3D Tile = Box(0.94, 0.14, 0.94);
    public static readonly MeshGeometry3D Slab = Box(8.5, 0.3, 8.5);
    public static readonly MeshGeometry3D BarH = Box(9.0, 0.4, 0.28);
    public static readonly MeshGeometry3D BarV = Box(0.28, 0.4, 8.5);

    public static readonly Material SlabMaterial = Shiny(Color.FromRgb(22, 16, 44), Color.FromRgb(4, 2, 10), 20);
    public static readonly Material FrameMaterial = Shiny(Color.FromRgb(150, 100, 30), Color.FromRgb(30, 20, 4), 60, Color.FromRgb(255, 225, 150));

    private static readonly Material _stone = Shiny(Color.FromRgb(22, 25, 42), Color.FromRgb(2, 3, 7), 40, Color.FromRgb(50, 56, 84));
    private static readonly Material _iron = Shiny(Color.FromRgb(58, 36, 98), Color.FromRgb(14, 7, 28), 40, Color.FromRgb(90, 76, 130));
    private static readonly Material _gold = Shiny(Color.FromRgb(240, 190, 50), Color.FromRgb(95, 66, 8), 45, Color.FromRgb(255, 240, 170));

    /// <summary>Tile look by remaining hits: 0 = gold, 1 = stone, 2 = reinforced (needs two matches).</summary>
    public static Material TileMaterial(int hits) => hits <= 0 ? _gold : hits == 1 ? _stone : _iron;
}
