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
            // fill, rim (also the burst colour), symbol ink
            C("#f7efc8", "#b9a35a", "#6a5420"), // white mana
            C("#a6d3f0", "#3f86b8", "#0a3a66"), // blue mana
            C("#9d919b", "#3e3340", "#150f17"), // black mana
            C("#f4a283", "#c0502c", "#5a1306"), // red mana
            C("#9ed3a2", "#3f8a4c", "#0e4a1d"), // green mana
            C("#d3d6db", "#7c818c", "#383b44"), // colorless
            C("#cdeeff", "#5aa6cc", "#1f6286"), // snow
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
            // flat tokens: every mana type is the same quad, told apart by its texture
            for (int t = 0; t < Gems.Length; t++) Gems[t] = Quad;
        }

        // ---------- mana tokens: drawn per pixel from signed distance fields ----------
        // Glyph space is -1..1 with y up; negative distance is inside the shape.

        private static float Circle(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
        private static float Box(float x, float y, float cx, float cy, float hx, float hy)
        {
            float dx = Mathf.Abs(x - cx) - hx, dy = Mathf.Abs(y - cy) - hy;
            return Mathf.Sqrt(Mathf.Max(dx, 0) * Mathf.Max(dx, 0) + Mathf.Max(dy, 0) * Mathf.Max(dy, 0)) + Mathf.Min(Mathf.Max(dx, dy), 0);
        }
        private static float Capsule(float x, float y, float ax, float ay, float bx, float by, float r)
        {
            float px = x - ax, py = y - ay, bxa = bx - ax, bya = by - ay;
            float h = Mathf.Clamp01((px * bxa + py * bya) / (bxa * bxa + bya * bya));
            float dx = px - bxa * h, dy = py - bya * h;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }
        private static float Poly(float x, float y, Vector2[] v)
        {
            float d = float.MaxValue, s = 1;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                var e = v[j] - v[i]; var w = new Vector2(x, y) - v[i];
                var b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, Vector2.Dot(b, b));
                bool c1 = y >= v[i].y, c2 = y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * Mathf.Sqrt(d);
        }
        // 100x100 icon-box coordinates (y down) to glyph space
        private static Vector2 G(float x, float y) => new Vector2((x - 50f) / 46f, (49f - y) / 46f);
        private static void Bez(List<Vector2> o, Vector2 p0, Vector2 c1, Vector2 c2, Vector2 p1)
        {
            for (int i = 1; i <= 12; i++)
            {
                float t = i / 12f, u = 1 - t;
                o.Add(u * u * u * p0 + 3 * u * u * t * c1 + 3 * u * t * t * c2 + t * t * t * p1);
            }
        }

        private static Func<float, float, float> Glyph(int t)
        {
            switch (t)
            {
                case 0: // sun
                    return (x, y) =>
                    {
                        float d = Circle(x, y, 0, 0, .34f);
                        for (int k = 0; k < 8; k++)
                        {
                            float a = k * Mathf.PI / 4, c = Mathf.Cos(a), s = Mathf.Sin(a);
                            d = Mathf.Min(d, Capsule(x, y, c * .56f, s * .56f, c * .86f, s * .86f, .095f));
                        }
                        return d;
                    };
                case 1: // droplet
                {
                    var pts = new List<Vector2> { new Vector2(0, .92f) };
                    for (int i = 0; i <= 24; i++) { float a = (150f + i * 10f) * Mathf.Deg2Rad; pts.Add(new Vector2(.58f * Mathf.Cos(a), -.2f + .58f * Mathf.Sin(a))); }
                    var poly = pts.ToArray();
                    return (x, y) => Poly(x, y, poly);
                }
                case 2: // skull
                    return (x, y) =>
                    {
                        float body = Mathf.Min(Circle(x, y, 0, .16f, .70f), Box(x, y, 0, -.44f, .40f, .30f));
                        float holes = Mathf.Min(Circle(x, y, -.28f, .06f, .21f), Circle(x, y, .28f, .06f, .21f));
                        holes = Mathf.Min(holes, Circle(x, y, 0, -.2f, .09f));
                        holes = Mathf.Min(holes, Mathf.Min(Capsule(x, y, -.14f, -.5f, -.14f, -.8f, .035f), Capsule(x, y, .14f, -.5f, .14f, -.8f, .035f)));
                        return Mathf.Max(body, -holes);
                    };
                case 3: // flame
                {
                    var p = new List<Vector2> { G(53, 6) };
                    Bez(p, G(53, 6), G(57, 28), G(78, 40), G(78, 62));
                    Bez(p, G(78, 62), G(78, 80), G(66, 92), G(50, 92));
                    Bez(p, G(50, 92), G(34, 92), G(22, 80), G(22, 62));
                    Bez(p, G(22, 62), G(22, 49), G(31, 41), G(36, 29));
                    Bez(p, G(36, 29), G(38, 38), G(42, 42), G(46, 43));
                    Bez(p, G(46, 43), G(45, 30), G(48, 17), G(53, 6));
                    var poly = p.ToArray();
                    return (x, y) => Poly(x, y, poly);
                }
                case 4: // pine tree
                {
                    var poly = new[] { G(50, 6), G(70, 34), G(60, 34), G(78, 60), G(57, 60), G(57, 92), G(43, 92), G(43, 60), G(22, 60), G(40, 34), G(30, 34) };
                    return (x, y) => Poly(x, y, poly);
                }
                case 5: // colorless diamond
                {
                    var poly = new[] { new Vector2(0, .92f), new Vector2(.66f, 0), new Vector2(0, -.92f), new Vector2(-.66f, 0) };
                    return (x, y) => Poly(x, y, poly);
                }
                default: // snowflake
                    return (x, y) =>
                    {
                        float d = 9;
                        for (int k = 0; k < 6; k++)
                        {
                            float a = Mathf.PI / 2 + k * Mathf.PI / 3;
                            var u = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                            d = Mathf.Min(d, Capsule(x, y, 0, 0, u.x * .88f, u.y * .88f, .075f));
                            for (int s = -1; s <= 1; s += 2)
                            {
                                float b = a + s * 0.95f;
                                var bs = u * .52f; var be = bs + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * .30f;
                                d = Mathf.Min(d, Capsule(x, y, bs.x, bs.y, be.x, be.y, .065f));
                            }
                        }
                        return d;
                    };
            }
        }

        /// <summary>A round token texture: shaded disc, dark rim, the mana symbol in ink, and a soft highlight.</summary>
        public static Texture2D MakeToken(int t, int size = 256)
        {
            const float R = .93f;                 // disc radius (texture spans -1..1)
            const float gs = .62f * R;            // symbol half-size
            var fill = Pal[t][0]; var edge = Pal[t][1]; var ink = Pal[t][2];
            var glyph = Glyph(t);
            float px = 2f / size;
            var pix = new Color32[size * size];
            Func<float, float> cov = d => Mathf.Clamp01(.5f - d / px);
            var hl = new Vector2(-.35f * R, .4f * R);
            const float cr = .9553f, sr = .2955f; // cos / sin of 0.3 rad... (highlight tilt, 0.35 rad)
            float ca = Mathf.Cos(.35f), sa = Mathf.Sin(.35f);
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float x = (i + .5f) / size * 2 - 1, y = (j + .5f) / size * 2 - 1; // y up (texture row 0 is the bottom)
                    float rho = Mathf.Sqrt(x * x + y * y);
                    float alpha = cov(rho - R * 1.045f);
                    Color col = new Color(ink.r, ink.g, ink.b, 0);
                    if (alpha > 0)
                    {
                        float tt = Mathf.Clamp01(Mathf.Sqrt((x - hl.x) * (x - hl.x) + (y - hl.y) * (y - hl.y)) / (1.3f * R));
                        Color c = tt < .25f ? Color.Lerp(Color.white, fill, tt / .25f) : Color.Lerp(fill, edge, (tt - .25f) / .75f);
                        float inner = cov(rho - R * .955f);                    // 1 inside the rim, 0 on it
                        c = Color.Lerp(c, ink, (1 - inner) * .85f);
                        if (Mathf.Abs(x) < gs + .1f && Mathf.Abs(y) < gs + .1f)
                            c = Color.Lerp(c, ink, cov(glyph(x / gs, y / gs) * gs));
                        float dx = x - (-.2f * R), dy = y - .52f * R;
                        float qx = dx * ca + dy * sa, qy = -dx * sa + dy * ca;
                        float e = (qx / (.5f * R)) * (qx / (.5f * R)) + (qy / (.2f * R)) * (qy / (.2f * R)) - 1;
                        c = Color.Lerp(c, Color.white, Mathf.Clamp01(-e / .12f) * .33f * inner);
                        col = new Color(c.r, c.g, c.b, alpha);
                    }
                    pix[j * size + i] = col;
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, name = "token" + t };
            tex.SetPixels32(pix);
            tex.Apply(true);
            return tex;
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
