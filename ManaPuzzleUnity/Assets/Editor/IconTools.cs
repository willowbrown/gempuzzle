#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace GemPuzzle
{
    /// <summary>
    /// Draws the Mana Puzzle app icon in code (five mana tokens on a gold ring, on a rounded dark-purple square),
    /// saves it as Assets/Icons/ManaPuzzle.png, sets it as the project's default icon (Windows exe, Android launcher, macOS app)
    /// and writes installer/ManaPuzzle.ico for the Windows installer.
    /// </summary>
    public static class IconTools
    {
        private const string PngPath = "Assets/Icons/ManaPuzzle.png";
        private const string IcoPath = "installer/ManaPuzzle.ico";
        private static Texture2D[]? _tokens;

        [MenuItem("Mana Puzzle/Generate icon")]
        public static void Generate()
        {
            Directory.CreateDirectory("Assets/Icons");
            File.WriteAllBytes(PngPath, Render(512).EncodeToPNG());
            // a 64px copy for the browser version's tab icon
            File.WriteAllBytes("Assets/Icons/favicon-64.png", Render(64).EncodeToPNG());
            WriteIco(IcoPath, new[] { 16, 24, 32, 48, 64, 128, 256 });
            AssetDatabase.ImportAsset(PngPath, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(PngPath);
            imp.textureType = TextureImporterType.Default;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            Apply();
            Debug.Log("ICON: wrote " + PngPath + " and " + IcoPath);
        }

        /// <summary>Make sure the icon exists and is the project's default icon; called before every player build.</summary>
        public static void Apply()
        {
            if (!File.Exists(PngPath)) { Generate(); return; }
            AssetDatabase.ImportAsset(PngPath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(PngPath);
            if (tex == null) throw new Exception("icon not found: " + PngPath);
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { tex }, IconKind.Any);
        }

        // ---------- drawing ----------

        private static Texture2D Render(int s)
        {
            _tokens ??= new Texture2D[5];
            for (int t = 0; t < 5; t++) _tokens[t] ??= GemMeshes.MakeToken(t, 256);

            var px = new Color[s * s];
            float inv = 1f / s;
            float tokenR = .175f, ringR = .315f;
            // white, blue, black, red, green: clockwise from the top
            var centres = new Vector2[5];
            for (int k = 0; k < 5; k++)
            {
                float a = Mathf.PI / 2 - k * 2 * Mathf.PI / 5;
                centres[k] = new Vector2(.5f + ringR * Mathf.Cos(a), .5f + ringR * Mathf.Sin(a));
            }
            float aa = 1.2f * inv;
            Func<float, float> cov = d => Mathf.Clamp01(.5f - d / aa);
            var gold = new Color(.96f, .75f, .29f);

            for (int j = 0; j < s; j++)
                for (int i = 0; i < s; i++)
                {
                    float x = (i + .5f) * inv, y = (j + .5f) * inv;
                    // rounded square background
                    float qx = Mathf.Abs(x - .5f) - (.5f - .2f), qy = Mathf.Abs(y - .5f) - (.5f - .2f);
                    float dBox = Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0)) + Mathf.Min(Mathf.Max(qx, qy), 0) - .2f;
                    float a = cov(dBox);
                    Color col = Color.Lerp(new Color(.30f, .24f, .56f), new Color(.08f, .06f, .18f), Mathf.Clamp01((1 - y) * .9f + (Mathf.Abs(x - .5f)) * .4f));
                    // soft glow in the middle
                    float rc = Mathf.Sqrt((x - .5f) * (x - .5f) + (y - .5f) * (y - .5f));
                    col = Color.Lerp(col, new Color(.45f, .36f, .75f), Mathf.Clamp01(1 - rc / .5f) * .35f);
                    // thin gold border
                    col = Color.Lerp(col, gold, cov(Mathf.Abs(dBox + .022f) - .007f));
                    // gold ring linking the tokens
                    col = Color.Lerp(col, gold, cov(Mathf.Abs(rc - ringR) - .011f));

                    var c4 = new Color(col.r, col.g, col.b, a);
                    for (int k = 0; k < 5; k++)
                    {
                        float u = (x - centres[k].x) / (2 * tokenR) + .5f, v = (y - centres[k].y) / (2 * tokenR) + .5f;
                        if (u < 0 || u > 1 || v < 0 || v > 1) continue;
                        var tc = _tokens[k]!.GetPixelBilinear(u, v);
                        float oa = tc.a + c4.a * (1 - tc.a);
                        if (oa > 0)
                            c4 = new Color((tc.r * tc.a + c4.r * c4.a * (1 - tc.a)) / oa, (tc.g * tc.a + c4.g * c4.a * (1 - tc.a)) / oa, (tc.b * tc.a + c4.b * c4.a * (1 - tc.a)) / oa, oa);
                    }
                    px[j * s + i] = c4;
                }
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Writes a Windows .ico with PNG-compressed images at the given sizes.</summary>
        private static void WriteIco(string path, int[] sizes)
        {
            var pngs = new List<byte[]>();
            foreach (var sz in sizes) pngs.Add(Render(sz).EncodeToPNG());
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var fs = new FileStream(path, FileMode.Create);
            using var w = new BinaryWriter(fs);
            w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                w.Write((byte)0); w.Write((byte)0); w.Write((ushort)1); w.Write((ushort)32);
                w.Write((uint)pngs[i].Length); w.Write((uint)offset);
                offset += pngs[i].Length;
            }
            foreach (var p in pngs) w.Write(p);
        }
    }
}
