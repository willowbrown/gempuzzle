#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GemPuzzle
{
    /// <summary>Procedural geometry: cut gems (pavilion / girdle / crown / table), tile slabs, frame.</summary>
    public static class GemMeshes
    {
        // light, mid (absorption colour), dark
        public static readonly Color[][] Pal =
        {
            C("#e8506a", "#a80c2c", "#3a0410"), // garnet
            C("#5fe0d6", "#078f8c", "#033a3a"), // teal tourmaline
            C("#7a8cff", "#2438b8", "#0a1252"), // indigo tanzanite
            C("#e8a060", "#b4500a", "#4a2204"), // bronze topaz
            C("#c08cff", "#6a22b8", "#2a0a52"), // violet amethyst
            C("#c5cbd8", "#5c6478", "#1e2230"), // smoky quartz
            C("#c8f060", "#6fa80a", "#2c4404"), // peridot
        };
        private static Color[] C(params string[] s) => s.Select(h => { ColorUtility.TryParseHtmlString(h, out var c); return c; }).ToArray();

        private sealed class MB
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<int> T = new List<int>();

            public void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                var n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-12f) return;
                n.Normalize();
                int i = V.Count;
                V.Add(a); V.Add(b); V.Add(c); N.Add(n); N.Add(n); N.Add(n);
                T.Add(i); T.Add(i + 1); T.Add(i + 2);
            }
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
            {
                int i = V.Count;
                V.Add(a); V.Add(b); V.Add(c); V.Add(d); N.Add(n); N.Add(n); N.Add(n); N.Add(n);
                T.Add(i); T.Add(i + 1); T.Add(i + 2); T.Add(i); T.Add(i + 2); T.Add(i + 3);
            }
            public void Box(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                Quad(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(0, 0, 1));
                Quad(new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), new Vector3(x0, y0, z0), new Vector3(0, 0, -1));
                Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), new Vector3(1, 0, 0));
                Quad(new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(-1, 0, 0));
                Quad(new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(0, 1, 0));
                Quad(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x0, y0, z1), new Vector3(0, -1, 0));
            }

            /// <summary>Models are built "up = +z"; the camera is on the -z side, so rotate 180 degrees about x.</summary>
            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(V.Select(v => new Vector3(v.x, -v.y, -v.z)).ToList());
                m.SetNormals(N.Select(n => new Vector3(n.x, -n.y, -n.z)).ToList());
                m.SetTriangles(T, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        /// <summary>Solid of revolution with n facets. Profile bottom to top; radius 0 = apex or flat table.</summary>
        private static void Stretch(Mesh m, float sx, float sy)
        {
            var v = m.vertices; for (int i = 0; i < v.Length; i++) { v[i].x *= sx; v[i].y *= sy; }
            m.vertices = v; m.RecalculateNormals(); m.RecalculateBounds();
        }

        private static Mesh Lathe(string name, int sides, float rot, (float r, float z)[] prof)
        {
            var mb = new MB();
            Vector3 P(int ring, int k)
            {
                float a = rot + k * 2f * Mathf.PI / sides;
                return new Vector3(prof[ring].r * Mathf.Cos(a), prof[ring].r * Mathf.Sin(a), prof[ring].z);
            }
            for (int i = 0; i + 1 < prof.Length; i++)
                for (int k = 0; k < sides; k++)
                {
                    var a = P(i, k); var b = P(i, k + 1); var c = P(i + 1, k + 1); var d = P(i + 1, k);
                    mb.Tri(a, b, c); mb.Tri(a, c, d);
                }
            return mb.ToMesh(name);
        }

        public static readonly Mesh[] Gems = new Mesh[7];
        public static Mesh SlabPlain = null!, SlabDark = null!, SlabGold = null!, Frame2 = null!, BoardBase = null!, BoardFrame = null!, Quad = null!;

        public static void Build()
        {
            const float pi = Mathf.PI;
            Gems[0] = Lathe("ruby", 4, 0, new[] { (0f, -.58f), (.62f, -.02f), (.62f, .05f), (.46f, .21f), (.27f, .31f), (0f, .31f) });
            Gems[1] = Lathe("emerald", 6, 0, new[] { (0f, -.42f), (.54f, -.03f), (.54f, .10f), (.42f, .24f), (.29f, .31f), (0f, .31f) });
            Gems[2] = Lathe("sapphire", 32, 0, new[] { (0f, -.52f), (.52f, .02f), (.52f, .09f), (.40f, .22f), (.23f, .31f), (0f, .31f) });
            Gems[3] = Lathe("amber", 4, pi / 4, new[] { (0f, -.34f), (.62f, -.12f), (.62f, .12f), (.49f, .27f), (.32f, .33f), (0f, .33f) });
            Gems[4] = Lathe("amethyst", 3, pi / 2, new[] { (0f, -.52f), (.68f, -.02f), (.68f, .06f), (.50f, .22f), (.29f, .30f), (0f, .30f) });
            Gems[5] = Lathe("diamond", 4, pi / 4, new[] { (0f, -.57f), (.56f, .02f), (.56f, .09f), (.43f, .23f), (.26f, .32f), (0f, .32f) });
            Gems[6] = Lathe("rose", 5, -pi / 2, new[] { (0f, -.52f), (.62f, -.02f), (.62f, .07f), (.47f, .23f), (.28f, .31f), (0f, .31f) });
            Stretch(Gems[0], .72f, 1.32f); Stretch(Gems[5], 1.38f, .70f);

            var mb = new MB(); mb.Box(-.47f, .47f, -.47f, .47f, -.30f, -.22f); SlabPlain = mb.ToMesh("slabPlain");
            mb = new MB(); mb.Box(-.47f, .47f, -.47f, .47f, -.30f, -.04f); SlabDark = mb.ToMesh("slabDark");
            mb = new MB(); mb.Box(-.47f, .47f, -.47f, .47f, -.30f, .03f); SlabGold = mb.ToMesh("slabGold");
            mb = new MB();
            float half = .40f, th = .075f, o = half + th / 2, i2 = half - th / 2, z0 = -.04f, h = .07f;
            mb.Box(-o, o, i2, o, z0, z0 + h); mb.Box(-o, o, -o, -i2, z0, z0 + h);
            mb.Box(-o, -i2, -i2, i2, z0, z0 + h); mb.Box(i2, o, -i2, i2, z0, z0 + h);
            Frame2 = mb.ToMesh("frame2");
            mb = new MB(); mb.Box(-.62f, 7.62f, -7.62f, .62f, -.62f, -.30f); BoardBase = mb.ToMesh("base");
            mb = new MB();
            mb.Box(-.88f, 7.88f, -7.88f, -7.62f, -.62f, .16f); mb.Box(-.88f, 7.88f, .62f, .88f, -.62f, .16f);
            mb.Box(-.88f, -.62f, -7.62f, .62f, -.62f, .16f); mb.Box(7.62f, 7.88f, -7.62f, .62f, -.62f, .16f);
            BoardFrame = mb.ToMesh("frame");

            Quad = new Mesh { name = "quad" };
            Quad.SetVertices(new List<Vector3> { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0) });
            Quad.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            Quad.SetTriangles(new List<int> { 0, 2, 1, 0, 3, 2 }, 0);
            Quad.RecalculateBounds();
        }

        // ---------- procedural textures ----------

        /// <summary>A studio-style HDR environment: dark gradient room with bright softboxes and small hot spots.</summary>
        public static Cubemap MakeEnvironment(int size = 128)
        {
            var cm = new Cubemap(size, TextureFormat.RGBAHalf, true);
            // light direction, size (cosine threshold), intensity, colour
            var boxes = new List<(Vector3 d, float edge, float inten, Color c)>
            {
                (new Vector3(-.5f, .8f, -.6f).normalized, .90f, 5.5f, new Color(1f, .97f, .9f)),   // key softbox, upper left, camera side
                (new Vector3(.8f, .5f, -.5f).normalized, .93f, 4.0f, new Color(.85f, .92f, 1f)),    // cool strip, right
                (new Vector3(0f, -.2f, -1f).normalized, .965f, 3.0f, new Color(1f, 1f, 1f)),        // front fill
                (new Vector3(-.9f, -.2f, .2f).normalized, .95f, 2.2f, new Color(1f, .85f, .7f)),    // warm side
                (new Vector3(.2f, 1f, .3f).normalized, .90f, 3.2f, new Color(1f, 1f, 1f)),          // overhead
            };
            var rng = new System.Random(7);
            var spots = new List<Vector3>();
            for (int i = 0; i < 70; i++)
            {
                var v = new Vector3((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 2 - 1);
                if (v.sqrMagnitude > .05f) spots.Add(v.normalized);
            }
            var px = new Color[size * size];
            for (int f = 0; f < 6; f++)
            {
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float sc = 2f * (x + .5f) / size - 1f, tc = 2f * (y + .5f) / size - 1f;
                        Vector3 d;
                        switch ((CubemapFace)f)
                        {
                            case CubemapFace.PositiveX: d = new Vector3(1, -tc, -sc); break;
                            case CubemapFace.NegativeX: d = new Vector3(-1, -tc, sc); break;
                            case CubemapFace.PositiveY: d = new Vector3(sc, 1, tc); break;
                            case CubemapFace.NegativeY: d = new Vector3(sc, -1, -tc); break;
                            case CubemapFace.PositiveZ: d = new Vector3(sc, -tc, 1); break;
                            default: d = new Vector3(-sc, -tc, -1); break;
                        }
                        d.Normalize();
                        float up = d.y * .5f + .5f;
                        var col = Color.Lerp(new Color(.03f, .025f, .07f), new Color(.30f, .27f, .42f), Mathf.SmoothStep(0, 1, up));
                        col += new Color(.10f, .06f, .02f) * Mathf.Pow(Mathf.Clamp01(1 - Mathf.Abs(d.y)), 6f);  // warm horizon glow
                        foreach (var b in boxes)
                        {
                            float k = Vector3.Dot(d, b.d);
                            if (k > b.edge) col += b.c * b.inten * Mathf.SmoothStep(0, 1, (k - b.edge) / (1 - b.edge) * 6f);
                        }
                        foreach (var s in spots)
                            if (Vector3.Dot(d, s) > .9985f) col += Color.white * 3.5f;
                        col.a = 1;
                        px[y * size + x] = col;
                    }
                cm.SetPixels(px, (CubemapFace)f);
            }
            cm.Apply(true, false);
            return cm;
        }

        public static Texture2D StarTexture(int s = 96)
        {
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + .5f) / s * 2 - 1, dy = (y + .5f) / s * 2 - 1;
                    float core = Mathf.Exp(-(dx * dx + dy * dy) * 28f);
                    float ray1 = Mathf.Exp(-Mathf.Abs(dy) * 42f) * Mathf.Exp(-Mathf.Abs(dx) * 3.2f);
                    float ray2 = Mathf.Exp(-Mathf.Abs(dx) * 42f) * Mathf.Exp(-Mathf.Abs(dy) * 3.2f);
                    float diag = Mathf.Exp(-Mathf.Abs(dx - dy) * 30f) * Mathf.Exp(-Mathf.Abs(dx + dy) * 4.5f)
                               + Mathf.Exp(-Mathf.Abs(dx + dy) * 30f) * Mathf.Exp(-Mathf.Abs(dx - dy) * 4.5f);
                    float v = Mathf.Clamp01(core * 1.2f + ray1 + ray2 + diag * .35f);
                    t.SetPixel(x, y, new Color(v, v, v, 1));
                }
            t.Apply(); return t;
        }

        public static Texture2D DotTexture(int s = 32)
        {
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + .5f) / s * 2 - 1, dy = (y + .5f) / s * 2 - 1;
                    float v = Mathf.Clamp01(1 - (dx * dx + dy * dy));
                    v *= v;
                    t.SetPixel(x, y, new Color(v, v, v, 1));
                }
            t.Apply(); return t;
        }
    }
}
