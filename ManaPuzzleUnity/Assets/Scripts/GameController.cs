#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace GemPuzzle
{
    /// <summary>Mana Puzzle in Unity: flat mana tokens, big board, same rules / save files as the other versions.</summary>
    public partial class GameController : MonoBehaviour
    {
        public Shader? glassShader, glintShader, boardShader;

        private const int N = Board.N;

        private sealed class GemView
        {
            public GameObject Go = null!;
            public Transform Tr = null!;
            public MeshFilter Mf = null!;
            public GameObject Star = null!;
            public Renderer StarR = null!;
            public MaterialPropertyBlock Pb = new MaterialPropertyBlock();
            public float Phase;
            public int ShownType = -1;
        }
        private sealed class TileView
        {
            public Transform Tr = null!;
            public MeshFilter Mf = null!;
            public MeshRenderer Mr = null!;
            public GameObject Frame = null!;
            public int Shown = -1;
        }
        private sealed class Spark
        {
            public Vector3 P, V; public float Life, D, Size; public Color Col;
            public Transform? Tr; public Renderer? R; public MaterialPropertyBlock Pb = new MaterialPropertyBlock();
        }
        private sealed class FloatText { public string Txt = ""; public double T0, Dur = 1100; public float Sz; public Vector3? World; public Vector2 Frac; public Color Col; }

        private readonly Board _b = new Board();
        private readonly Dictionary<Gem, GemView> _gv = new Dictionary<Gem, GemView>();
        private readonly TileView[,] _tv = new TileView[N, N];
        private readonly double[,] _flash = new double[N, N];
        private readonly List<Spark> _sparks = new List<Spark>();
        private readonly List<Spark> _sparkPool = new List<Spark>();
        private readonly List<FloatText> _floats = new List<FloatText>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly System.Random _rng = new System.Random();

        private Camera _cam = null!;
        private Material[] _gemMats = new Material[7];
        private Material _glintMat = null!;
        private Material _matPlain = null!, _matDark = null!, _matDark2 = null!, _matGold = null!, _matFrameBlue = null!, _matBase = null!, _matBoardFrame = null!;
        private Texture2D _starTex = null!, _dotTex = null!;
        private Cubemap _env = null!;
        private AudioSource _audio = null!;

        private int _level = 1, _score, _levelStartScore, _best, _unlocked = 1;
        private bool _busy = true;
        private (int r, int c)? _sel, _downCell;
        private ((int r, int c) a, (int r, int c) b)? _hint;
        private Vector2 _downPos;
        private double _lastAct, _hintAt;
        private double Now => _clock.Elapsed.TotalMilliseconds;

        // overlay state (drawn with IMGUI)
        private bool _ovShow = true, _selShow;
        private float _levelSecs; private bool _timing;
        private string _ovTitle = "Mana Puzzle", _ovText = "", _ovB1 = "Play";
        private string? _ovB2;
        private Action _ov1 = () => { }, _ov2 = () => { };
        private int _selPage;
        private const int PerPage = 20;
        private bool _muted;
        private bool _autoHint = true;
        private bool _testHintDone, _testHintShot;
        private Transform[]? _halo; private MaterialPropertyBlock _haloPb = new MaterialPropertyBlock();

        // test hooks (-gptest <outdir>): the game plays itself, saves screenshots and a log, then quits
        private string? _testDir;
        private int _testMoves, _testLevel = 1;
        private double _testNextShot = 3500;
        private int _testShots;
        private bool _testShowPlayers, _testPlayersMade, _testPlayersShot;


        // ================= startup =================

        private void Awake()
        {
            Application.logMessageReceived += (cond, stack, type) =>
            {
                if (type == LogType.Exception || type == LogType.Error)
                    _logErr = cond.Length > 300 ? cond.Substring(0, 300) : cond;
            };
            // Android has no %AppData%; the app's own private storage folder is the place for players, stats and saves.
            if (Application.platform == RuntimePlatform.Android) _root = Path.Combine(Application.persistentDataPath, "ManaPuzzle");
            var args = Environment.GetCommandLineArgs();
            int ti = Array.IndexOf(args, "-gptest");
            if (ti >= 0 && ti + 1 < args.Length) { _testDir = args[ti + 1]; Directory.CreateDirectory(_testDir); _root = Path.Combine(_testDir, "appdata"); }
            _testShowPlayers = Array.IndexOf(args, "-gpshowplayers") >= 0;
            int tl = Array.IndexOf(args, "-gplevel"); if (tl >= 0 && tl + 1 < args.Length) int.TryParse(args[tl + 1], out _testLevel);
            Application.targetFrameRate = 120;
            QualitySettings.antiAliasing = 4;
            QualitySettings.vSyncCount = 1;

            GemMeshes.Build();
            _starTex = GemMeshes.StarTexture();
            _dotTex = GemMeshes.DotTexture();
            _env = GemMeshes.MakeEnvironment();

            var camGo = GameObject.Find("Main Camera") ?? new GameObject("Main Camera");
            _cam = camGo.GetComponent<Camera>() ?? camGo.AddComponent<Camera>();
            _cam.tag = "MainCamera";
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(.055f, .035f, .11f);
            _cam.fieldOfView = 38; _cam.nearClipPlane = .3f; _cam.farClipPlane = 200;
            foreach (var al in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) if (al.gameObject != camGo) Destroy(al);
            if (camGo.GetComponent<AudioListener>() == null) camGo.AddComponent<AudioListener>();
            AudioListener.volume = 1f;
            _audio = gameObject.AddComponent<AudioSource>();

            BuildMaterials();
            BuildScene();
            InitGui();

            LoadSettings();
            _b.LoadLevel(1);
            BeginPlayers();
        }

        private void BuildMaterials()
        {
            for (int t = 0; t < 7; t++)
            {
                var m = new Material(glassShader!);
                m.SetTexture("_MainTex", GemMeshes.MakeToken(t));
                _gemMats[t] = m;
            }
            Shader.SetGlobalVector("_GemL0", new Vector4(-.45f, .75f, -.55f, 0));
            Shader.SetGlobalVector("_GemL1", new Vector4(.8f, .35f, -.5f, 0));

            Material Std(Color c, float refl, float rough, Color? emit = null, Color? tint = null)
            {
                var m = new Material(boardShader!);
                m.SetColor("_Color", c); m.SetFloat("_Refl", refl); m.SetFloat("_Rough", rough);
                m.SetColor("_Emit", emit ?? Color.black); m.SetColor("_Tint", tint ?? Color.white);
                m.SetTexture("_Cube", _env);
                return m;
            }
            var goldTint = new Color(1f, .82f, .42f);
            _matPlain = Std(new Color(.13f, .11f, .22f), .05f, .7f);
            _matDark = Std(new Color(.30f, .27f, .42f), .14f, .45f);
            _matDark2 = Std(new Color(.14f, .16f, .46f), .2f, .35f);
            _matFrameBlue = Std(new Color(.45f, .55f, 1f), .35f, .3f, new Color(.10f, .13f, .35f));
            _matGold = Std(new Color(.95f, .66f, .14f), .9f, .22f, new Color(.30f, .19f, .02f), goldTint);
            _matBase = Std(new Color(.08f, .055f, .15f), .06f, .6f);
            _matBoardFrame = Std(new Color(.72f, .5f, .1f), .8f, .28f, new Color(.16f, .10f, .01f), goldTint);


            _glintMat = new Material(glintShader!);
            _glintMat.SetTexture("_MainTex", _starTex);
        }

        private void BuildScene()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.36f, .33f, .48f);
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = _env;

            var key = new GameObject("Key").AddComponent<Light>();
            key.type = LightType.Directional; key.color = new Color(1f, .96f, .88f); key.intensity = 1.25f;
            key.transform.rotation = Quaternion.LookRotation(new Vector3(.4f, -.5f, .85f));
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional; fill.color = new Color(.45f, .55f, 1f); fill.intensity = .55f;
            fill.transform.rotation = Quaternion.LookRotation(new Vector3(-.7f, .4f, .6f));

            Obj("Base", GemMeshes.BoardBase, _matBase, Vector3.zero);
            Obj("Frame", GemMeshes.BoardFrame, _matBoardFrame, Vector3.zero);

            for (int r = 0; r < N; r++)
                for (int c = 0; c < N; c++)
                {
                    var go = new GameObject($"Tile {r},{c}");
                    var tv = new TileView { Tr = go.transform, Mf = go.AddComponent<MeshFilter>(), Mr = go.AddComponent<MeshRenderer>() };
                    tv.Tr.position = new Vector3(c, N - 1 - r, 0);
                    var fr = new GameObject("frame"); fr.transform.SetParent(go.transform, false);
                    fr.AddComponent<MeshFilter>().sharedMesh = GemMeshes.Frame2;
                    fr.AddComponent<MeshRenderer>().sharedMaterial = _matFrameBlue;
                    fr.SetActive(false); tv.Frame = fr;
                    _tv[r, c] = tv;
                }
        }

        private void Obj(string name, Mesh m, Material mat, Vector3 pos)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.transform.position = pos;
        }

        // ================= camera: make the board as large as the window allows =================

        private float _uiScale = 1, _topPx, _botPx;
        private const float TopUnits = 112, BottomUnits = 66;

        private void FitCamera(float t)
        {
            _uiScale = Mathf.Clamp(Screen.height / 900f, .7f, 2.2f);
            _topPx = TopUnits * _uiScale; _botPx = BottomUnits * _uiScale;
            var prect = new Rect(0, _botPx, Screen.width, Mathf.Max(100, Screen.height - _topPx - _botPx));
            _cam.pixelRect = prect; _cam.aspect = prect.width / prect.height;
            var target = new Vector3(3.5f, 3.5f, 0);
            float tilt = 24f + Mathf.Sin(t * .27f) * 1.6f, yaw = Mathf.Sin(t * .35f) * 3.5f;
            var dir = Quaternion.Euler(0, yaw, 0) * new Vector3(0, -Mathf.Sin(tilt * Mathf.Deg2Rad), -Mathf.Cos(tilt * Mathf.Deg2Rad));
            var pts = new[]
            {
                new Vector3(-.9f, -.9f, 0), new Vector3(7.9f, -.9f, 0), new Vector3(-.9f, 7.9f, 0), new Vector3(7.9f, 7.9f, 0),
                new Vector3(-.6f, -.6f, -.8f), new Vector3(7.6f, -.6f, -.8f), new Vector3(-.6f, 7.6f, -.8f), new Vector3(7.6f, 7.6f, -.8f),
            };
            float lo = 6, hi = 80;
            for (int it = 0; it < 22; it++)
            {
                float d = (lo + hi) / 2;
                _cam.transform.position = target + dir * d;
                _cam.transform.LookAt(target, Vector3.up);
                bool fits = true;
                foreach (var p in pts)
                {
                    var v = _cam.WorldToViewportPoint(p);
                    if (v.z <= 0 || v.x < .015f || v.x > .985f || v.y < .015f || v.y > .985f) { fits = false; break; }
                }
                if (fits) hi = d; else lo = d;
            }
            _cam.transform.position = target + dir * hi;
            _cam.transform.LookAt(target, Vector3.up);
        }

        // ================= per-frame =================

        private void Update()
        {
            float t = (float)(Now / 1000);
            FitCamera(t);
            UpdateTiles();
            UpdateGems(t);
            UpdateSparks(Time.deltaTime);
            UpdateHalo(t);
            if (_st != null && !_ovShow && !_selShow && !_playersShow && !_playersShow) _st.playSeconds += Time.unscaledDeltaTime;
            if (_timing && !_ovShow && !_selShow && !_playersShow) _levelSecs += Time.unscaledDeltaTime;
            HandleInput();
            if (!_busy && !_ovShow && !_selShow && !_playersShow && _hint == null && _autoHint && Now - _lastAct > 9000) ShowHint();
            if (_testDir != null) TestStep();
        }

        private void UpdateTiles()
        {
            double now = Now;
            for (int r = 0; r < N; r++)
                for (int c = 0; c < N; c++)
                {
                    var tv = _tv[r, c];
                    int L = _b.Tiles[r, c], R = _b.Req[r, c];
                    int state = R == 0 ? 0 : L == 0 ? 3 : L == 1 ? 1 : 2;
                    if (tv.Shown != state)
                    {
                        tv.Shown = state;
                        switch (state)
                        {
                            case 0: tv.Mf.sharedMesh = GemMeshes.SlabPlain; tv.Mr.sharedMaterial = _matPlain; break;
                            case 1: tv.Mf.sharedMesh = GemMeshes.SlabDark; tv.Mr.sharedMaterial = _matDark; break;
                            case 2: tv.Mf.sharedMesh = GemMeshes.SlabDark; tv.Mr.sharedMaterial = _matDark2; break;
                            default: tv.Mf.sharedMesh = GemMeshes.SlabGold; tv.Mr.sharedMaterial = _matGold; break;
                        }
                        tv.Frame.SetActive(state == 2);
                    }
                    double fa = now - _flash[r, c]; float s = 1, z = 0;
                    if (fa < 500) { float p = (float)(fa / 500); s = 1 + .12f * Mathf.Sin(Mathf.PI * p); z = -.35f * Mathf.Sin(Mathf.PI * p); }
                    tv.Tr.localScale = new Vector3(s, s, 1);
                    tv.Tr.position = new Vector3(c, N - 1 - r, z);
                }
        }

        private GemView MakeView(Gem g)
        {
            var go = new GameObject("Gem");
            var mf = go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            var star = new GameObject("Glint");
            star.AddComponent<MeshFilter>().sharedMesh = GemMeshes.Quad;
            var sr = star.AddComponent<MeshRenderer>(); sr.sharedMaterial = _glintMat;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; sr.receiveShadows = false;
            var gv = new GemView { Go = go, Tr = go.transform, Mf = mf, Star = star, StarR = sr, Phase = (float)(_rng.NextDouble() * 6.28) };
            _gv[g] = gv;
            return gv;
        }

        private void UpdateGems(float t)
        {
            var live = new HashSet<Gem>();
            for (int r = 0; r < N; r++)
                for (int c = 0; c < N; c++)
                {
                    var g = _b.G[r, c]; if (g == null) continue;
                    live.Add(g);
                    if (!_gv.TryGetValue(g, out var gv)) gv = MakeView(g);
                    if (gv.ShownType != g.T)
                    {
                        gv.ShownType = g.T;
                        gv.Mf.sharedMesh = GemMeshes.Gems[g.T];
                        gv.Go.GetComponent<MeshRenderer>().sharedMaterial = _gemMats[g.T];
                    }
                    float edge = g.Y < 0 ? Mathf.Max(0, 1 + (float)g.Y) : 1;
                    float s = (float)g.S * edge;
                    bool isHint = _hint is { } h && (h.a == (r, c) || h.b == (r, c));
                    float hp = isHint ? Mathf.Abs(Mathf.Sin(t * 5f)) : 0f;
                    s *= 1 + .30f * hp;
                    bool isSel = _sel is { } sl && sl == (r, c);
                    if (isSel) s *= 1.15f;
                    gv.Tr.localScale = Vector3.one * Mathf.Max(.001f, s * 0.84f);
                    if (isSel) s *= 1 + .06f * Mathf.Sin(t * 10f); // flat tokens: a gentle bounce instead of a spin
                    gv.Tr.localScale = Vector3.one * Mathf.Max(.001f, s * 0.84f);
                    gv.Tr.rotation = Quaternion.identity;
                    gv.Tr.position = new Vector3((float)g.X, N - 1 - (float)g.Y, -(.12f + (isSel ? .25f : 0) + .45f * hp));

                    // glint: short, bright flashes on each gem's own rhythm
                    float a = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 2.1f + gv.Phase * 4.1f)), 9f);
                    bool show = false; // no glint flashes on flat tokens
                    gv.Star.SetActive(show);
                    if (show)
                    {
                        var p = gv.Tr.position + new Vector3(-.16f + .05f * Mathf.Sin(t + gv.Phase), .17f, -.45f);
                        gv.Star.transform.position = p;
                        gv.Star.transform.rotation = _cam.transform.rotation;
                        gv.Star.transform.localScale = Vector3.one * (.45f + .75f * a) * .95f;
                        gv.Pb.SetColor("_Color", new Color(a, a, a, 1));
                        gv.StarR.SetPropertyBlock(gv.Pb);
                    }
                }
            if (_gv.Count != live.Count)
                foreach (var g in _gv.Keys.Where(k => !live.Contains(k)).ToList())
                {
                    Destroy(_gv[g].Go); Destroy(_gv[g].Star); _gv.Remove(g);
                }
        }

        private void UpdateHalo(float t)
        {
            if (_halo == null)
            {
                _halo = new Transform[2];
                for (int i = 0; i < 2; i++)
                {
                    var go = new GameObject("halo"); go.AddComponent<MeshFilter>().sharedMesh = GemMeshes.Quad;
                    var rr = go.AddComponent<MeshRenderer>(); var m = new Material(glintShader!); m.SetTexture("_MainTex", _dotTex); rr.sharedMaterial = m;
                    rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; go.SetActive(false); _halo[i] = go.transform;
                }
            }
            bool on = _hint != null && !_ovShow && !_selShow && !_playersShow;
            for (int i = 0; i < 2; i++)
            {
                var tr = _halo[i]; tr.gameObject.SetActive(on);
                if (!on) continue;
                var cell = i == 0 ? _hint!.Value.a : _hint!.Value.b;
                float p = .5f + .5f * Mathf.Sin(t * 5f);
                tr.position = new Vector3(cell.c, N - 1 - cell.r, -.02f);
                tr.rotation = _cam.transform.rotation;
                tr.localScale = Vector3.one * (2.1f + .5f * p);
                var rr = tr.GetComponent<Renderer>(); _haloPb.SetColor("_Color", new Color(1f, .85f, .35f) * (.55f + .5f * p)); rr.SetPropertyBlock(_haloPb);
            }
        }

        // ---------- sparks ----------
        private void Burst(int r, int c, Color col, int n, bool gold)
        {
            for (int i = 0; i < n; i++)
            {
                float a = (float)(_rng.NextDouble() * Math.PI * 2), s = 1.2f + (float)_rng.NextDouble() * 2.8f;
                _sparks.Add(new Spark
                {
                    P = new Vector3(c, N - 1 - r, -.4f),
                    V = new Vector3(Mathf.Cos(a) * s, Mathf.Sin(a) * s + 1, -(1.5f + (float)_rng.NextDouble() * 3)),
                    Life = 1, D = .8f + (float)_rng.NextDouble() * .6f, Col = col, Size = (gold ? .16f : .12f) + (float)_rng.NextDouble() * .12f,
                });
            }
        }

        private void UpdateSparks(float dt)
        {
            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                var p = _sparks[i];
                p.P += p.V * dt; p.V.y -= 5 * dt; p.V.z += 6 * dt; p.Life -= dt / p.D;
                if (p.Life <= 0 || p.P.z > .3f)
                {
                    if (p.Tr != null) { p.Tr.gameObject.SetActive(false); _sparkPool.Add(p); }
                    _sparks.RemoveAt(i); continue;
                }
                if (p.Tr == null)
                {
                    Spark? pooled = null;
                    if (_sparkPool.Count > 0) { pooled = _sparkPool[_sparkPool.Count - 1]; _sparkPool.RemoveAt(_sparkPool.Count - 1); }
                    if (pooled != null) { p.Tr = pooled.Tr; p.R = pooled.R; p.Pb = pooled.Pb; p.Tr!.gameObject.SetActive(true); }
                    else
                    {
                        var go = new GameObject("spark");
                        go.AddComponent<MeshFilter>().sharedMesh = GemMeshes.Quad;
                        var rr = go.AddComponent<MeshRenderer>();
                        var m = new Material(glintShader!); m.SetTexture("_MainTex", _dotTex); rr.sharedMaterial = m;
                        rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        p.Tr = go.transform; p.R = rr;
                    }
                }
                p.Tr!.position = p.P; p.Tr.rotation = _cam.transform.rotation; p.Tr.localScale = Vector3.one * p.Size;
                var cc = p.Col * Mathf.Clamp01(p.Life) * 1.4f; cc.a = 1;
                p.Pb.SetColor("_Color", cc); p.R!.SetPropertyBlock(p.Pb);
            }
        }

        private void Float(string txt, float fx, float fy, float sz, Color col, Vector3? world = null) =>
            _floats.Add(new FloatText { Txt = txt, Frac = new Vector2(fx, fy), Sz = sz, Col = col, World = world, T0 = Now });

        // ================= input =================

        private (int r, int c)? CellAt(Vector2 screen)
        {
            if (!_cam.pixelRect.Contains(screen)) return null;
            var ray = _cam.ScreenPointToRay(screen);
            var plane = new Plane(new Vector3(0, 0, -1), Vector3.zero);
            if (!plane.Raycast(ray, out float d)) return null;
            var hit = ray.GetPoint(d);
            int c = Mathf.FloorToInt(hit.x + .5f), r = Mathf.FloorToInt(N - 1 - hit.y + .5f);
            return r >= 0 && r < N && c >= 0 && c < N ? ((int, int)?)(r, c) : null;
        }

        private static bool Adj((int r, int c) a, (int r, int c) b) => Math.Abs(a.r - b.r) + Math.Abs(a.c - b.c) == 1;

        private void HandleInput()
        {
            if (_busy || _ovShow || _selShow || _playersShow) { if (Input.GetMouseButtonUp(0)) { EndDrag(false); _downCell = null; } return; }
            Vector2 m = Input.mousePosition;
            if (Input.GetMouseButtonDown(0))
            {
                var cl = CellAt(m);
                if (cl == null) return;
                _lastAct = Now; _hint = null;
                if (_sel is { } sl && Adj(sl, cl.Value)) { _sel = null; _downCell = null; var from = sl; var to = cl.Value; _ = RunSafe(() => Attempt(from, to)); return; }
                if (_sel == cl) { _sel = null; _downCell = null; return; }
                _sel = cl; _downCell = cl; _downPos = m;
            }
            else if (Input.GetMouseButton(0) && _downCell != null)
            {
                // The gem follows the finger along one axis (up to one cell) and its neighbour slides the other way.
                Vector2 d = m - _downPos;
                float cellPx = Mathf.Abs(_cam.WorldToScreenPoint(new Vector3(1, 3, 0)).x - _cam.WorldToScreenPoint(new Vector3(0, 3, 0)).x);
                float along = Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)) / cellPx;
                if (_dragFrom == null && along < .12f) return;          // small dead zone so a tap is still a tap
                var (r, c) = _downCell.Value;
                var tgt = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? (r, c + (d.x > 0 ? 1 : -1)) : (r + (d.y > 0 ? -1 : 1), c); // screen y is up
                if (tgt.Item1 < 0 || tgt.Item1 >= N || tgt.Item2 < 0 || tgt.Item2 >= N) { EndDrag(false); return; }
                if (_dragTo != tgt) { SetDragPose(0); _dragTo = tgt; }   // finger changed direction: put the old neighbour back
                _dragFrom = (r, c); _sel = null;
                _dragT = Mathf.Clamp01(along);
                SetDragPose(_dragT);
                if (_dragT >= .75f) EndDrag(true);                       // dragged most of the way: finish the swap now
            }
            if (Input.GetMouseButtonUp(0)) { EndDrag(_dragT >= .35f); _downCell = null; }
        }

        private (int r, int c)? _dragFrom, _dragTo;
        private float _dragT;

        private void SetDragPose(float t)
        {
            if (_dragFrom is not { } a || _dragTo is not { } b) return;
            var ga = _b.G[a.r, a.c]; var gb = _b.G[b.r, b.c];
            if (ga == null || gb == null) return;
            ga.X = a.c + (b.c - a.c) * t; ga.Y = a.r + (b.r - a.r) * t;
            gb.X = b.c + (a.c - b.c) * t; gb.Y = b.r + (a.r - b.r) * t;
        }

        /// <summary>Ends a finger drag: either finish the swap or spring both gems back.</summary>
        private void EndDrag(bool commit)
        {
            if (_dragFrom is not { } a || _dragTo is not { } b) { _dragFrom = _dragTo = null; _dragT = 0; return; }
            _dragFrom = _dragTo = null; _dragT = 0; _downCell = null; _sel = null;
            if (commit) { _ = RunSafe(() => Attempt(a, b)); return; }
            var ga = _b.G[a.r, a.c]; var gb = _b.G[b.r, b.c];
            if (ga == null || gb == null) return;
            _busy = true;
            double ax = ga.X, ay = ga.Y, bx = gb.X, by = gb.Y;
            _ = RunSafe(async () =>
            {
                await Tween(110, p =>
                {
                    ga.X = ax + (a.c - ax) * p; ga.Y = ay + (a.r - ay) * p;
                    gb.X = bx + (b.c - bx) * p; gb.Y = by + (b.r - by) * p;
                });
                _busy = false; _lastAct = Now;
            });
        }

        // ================= game flow =================

        private static async Task Tween(int ms, Action<float> step, Func<float, float>? ease = null)
        {
            ease ??= p => 1 - (1 - p) * (1 - p);
            var sw = Stopwatch.StartNew();
            while (true)
            {
                float p = Mathf.Min(1f, sw.ElapsedMilliseconds / (float)ms);
                step(ease(p));
                if (p >= 1f) break;
                await Task.Yield();
            }
        }
        private static float Lin(float p) => p;
        private static float InQ(float p) => p * p;
        private static float InOut(float p) => p < .5f ? 2 * p * p : 1 - Mathf.Pow(-2 * p + 2, 2) / 2;

        private async Task RunSafe(Func<Task> f)
        {
            try { await f(); }
            catch (Exception ex) { Debug.LogException(ex); TestLog("EXCEPTION " + ex); }
        }

        private void StartLevel(int n)
        {
            Stat(x => x.levelsPlayed++);
            _level = n; _levelStartScore = _score; Unlock(n);
            _b.LoadLevel(n);
            Array.Clear(_flash, 0, _flash.Length);
            ClearFx();
            _sel = null; _hint = null; _busy = true;
            _levelSecs = 0; _timing = false;
            for (int r = 0; r < N; r++) for (int c = 0; c < N; c++) _b.G[r, c]!.Y = r - N - 2;
            Float("Level " + n, .5f, .5f, 1.0f, new Color(1f, .9f, .54f));
            _ = RunSafe(async () =>
            {
                await Tween(650, p => { for (int r = 0; r < N; r++) for (int c = 0; c < N; c++) _b.G[r, c]!.Y = (r - N - 2) + (N + 2) * p; });
                for (int r = 0; r < N; r++) for (int c = 0; c < N; c++) _b.G[r, c]!.Y = r;
                _busy = false; _lastAct = Now; SaveGame();
                _timing = true;
            });
        }

        private void ClearFx()
        {
            foreach (var s in _sparks) if (s.Tr != null) { s.Tr.gameObject.SetActive(false); _sparkPool.Add(s); }
            _sparks.Clear(); _floats.Clear();
        }

        /// <summary>Slides both gems from wherever they are now (possibly part-dragged) to the given cells.</summary>
        private async Task Slide(Gem g1, Gem g2, (int r, int c) t1, (int r, int c) t2)
        {
            double ax = g1.X, ay = g1.Y, bx = g2.X, by = g2.Y;
            double ex = t1.c, ey = t1.r, fx = t2.c, fy = t2.r;
            await Tween(170, p =>
            {
                g1.X = ax + (ex - ax) * p; g1.Y = ay + (ey - ay) * p;
                g2.X = bx + (fx - bx) * p; g2.Y = by + (fy - by) * p;
            }, InOut);
        }

        private async Task Attempt((int r, int c) a, (int r, int c) b)
        {
            if (_busy) return;
            _busy = true; _sel = null; _hint = null; _lastAct = Now;
            var ga = _b.G[a.r, a.c]!; var gb = _b.G[b.r, b.c]!;
            await Slide(ga, gb, b, a); _b.Swap(a, b);
            if (!_b.HasMatch())
            {
                Tone((180, .14, 0, .5), (150, .16, .08, .5));
                await Slide(ga, gb, a, b); _b.Swap(a, b);
                _busy = false; return;
            }
            Stat(x => x.moves++);
            Tone((330, .08, 0, .5));
            await Resolve();
            await AfterTurn();
        }

        private static readonly double[] ScaleHz = { 523, 587, 659, 784, 880, 988, 1047, 1175, 1319, 1568 };

        private async Task Resolve()
        {
            int combo = 0;
            while (true)
            {
                var (list, groups) = _b.FindMatches();
                if (list.Count == 0) break;
                combo++;
                Stat(x => { x.matches += groups.Count; x.gems += list.Count; x.biggestCombo = Math.Max(x.biggestCombo, combo); x.longestMatch = Math.Max(x.longestMatch, groups.Max()); });
                int pts = 0;
                foreach (var l in groups) pts += l == 3 ? 30 : l == 4 ? 60 : 120;
                pts *= combo;
                int goldNew = 0;
                foreach (var (r, c) in list)
                {
                    if (_b.Tiles[r, c] > 0)
                    {
                        _b.Tiles[r, c]--; _flash[r, c] = Now;
                        if (_b.Tiles[r, c] == 0) { goldNew++; Burst(r, c, new Color(1f, .83f, .35f), 12, true); }
                        else Burst(r, c, new Color(.6f, .65f, 1f), 5, true);
                    }
                    Burst(r, c, GemMeshes.Pal[_b.G[r, c]!.T][0], 7, false);
                }
                pts += goldNew * 50;
                Stat(x => x.goldTiles += goldNew);
                var mid = list[list.Count / 2];
                AddScore(pts, mid.r, mid.c);
                double f = ScaleHz[Math.Min(combo - 1, ScaleHz.Length - 1)];
                Tone((f, .18, 0, .6), (f * 1.5, .14, .04, .3));
                if (goldNew > 0) Tone((1319, .25, .05, .4), (1760, .3, .11, .3));
                int biggest = groups.Max();
                if (combo > 1) Float($"Combo x{combo}!", .5f, .12f + combo * .05f, .8f, new Color(1f, .83f, .35f));
                else if (biggest >= 4) Float(biggest >= 5 ? "Superb!" : "Great!", .5f, .12f, .8f, new Color(.6f, .91f, 1f));

                await Tween(260, p =>
                {
                    foreach (var (r, c) in list)
                    {
                        var g = _b.G[r, c]!;
                        g.S = p < .3f ? 1 + p * .9 : Math.Max(0, 1.27 * (1 - (p - .3) / .7));
                    }
                }, Lin);
                foreach (var (r, c) in list) _b.G[r, c] = null;
                await Gravity();
            }
        }

        private async Task Gravity()
        {
            var anims = new List<(Gem g, double y0, int y1)>();
            double maxd = 0;
            for (int c = 0; c < N; c++)
            {
                int w = N - 1;
                for (int r = N - 1; r >= 0; r--)
                {
                    var g = _b.G[r, c];
                    if (g == null) continue;
                    if (w != r) { _b.G[w, c] = g; _b.G[r, c] = null; }
                    anims.Add((g, g.Y, w)); maxd = Math.Max(maxd, w - g.Y); w--;
                }
                int k = 0;
                for (int r = w; r >= 0; r--)
                {
                    var g = _b.NewGem(_b.RandType(), r, c); g.Y = -(++k);
                    _b.G[r, c] = g; anims.Add((g, g.Y, r)); maxd = Math.Max(maxd, r - g.Y);
                }
            }
            var moving = anims.Where(a => a.y0 != a.y1).ToList();
            if (moving.Count == 0) return;
            await Tween((int)Math.Min(650, 150 + 75 * maxd), p => { foreach (var (g, y0, y1) in moving) g.Y = y0 + (y1 - y0) * p; }, InQ);
            foreach (var (g, _, y1) in moving) g.Y = y1;
        }

        private async Task AfterTurn()
        {
            if (_b.Remaining().cells == 0) { await LevelComplete(); return; }
            if (_b.FindMoves().Count == 0) await Shuffle();
            _busy = false; _lastAct = Now; SaveGame();
        }

        private async Task Shuffle()
        {
            Float("No moves - shuffling!", .5f, .5f, .8f, Color.white);
            Tone((400, .1, 0, .3), (500, .1, .06, .3), (600, .1, .12, .3));
            await Tween(250, p => { foreach (var g in _b.G) g!.S = 1 - p; });
            _b.Reshuffle();
            await Tween(250, p => { foreach (var g in _b.G) g!.S = p; });
            foreach (var g in _b.G) g!.S = 1;
        }

        private async Task LevelComplete()
        {
            _busy = true; _timing = false;
            float levelTime = _levelSecs;
            Stat(x => x.levelsCompleted++);
            Tone((523, .35, 0, .5), (659, .35, .11, .5), (784, .35, .22, .5), (1047, .35, .33, .5), (1319, .5, .44, .5));
            Float("Level complete!", .5f, .5f, 1.1f, new Color(1f, .9f, .54f));
            for (int r = 0; r < N; r++) for (int c = 0; c < N; c++) Burst(r, c, new Color(1f, .83f, .35f), 2, true);
            int bonus = 0;
            foreach (var g in _b.G.Cast<Gem?>().Where(g => g != null).Select(g => g!).ToList())
            {
                var gem = g;
                _ = Tween(300, p => { gem.S = (1 + p * .3) * (1 - p); }, Lin);
                bonus += 20;
                await Task.Delay(18);
            }
            bonus += 500 + _level * 50;
            AddScore(bonus, null, null);
            await Task.Delay(400);
            int lvl = _level;
            // compare with this player's earlier clears of the same level, then record this one
            float prevBest = -1;
            if (_st != null)
            {
                foreach (var c in _st.clears) if (c.level == lvl && (prevBest < 0 || c.seconds < prevBest)) prevBest = c.seconds;
                _st.clears.Add(new LevelClear { level = lvl, seconds = levelTime, score = _score, when = DateTime.Now.ToString("yyyy-MM-dd HH:mm") });
            }
            string timeLine = "Time: " + FmtClock(levelTime);
            if (prevBest < 0) timeLine += "  (first clear)";
            else if (levelTime < prevBest) timeLine += "  - new best!";
            else timeLine += "  (best " + FmtClock(prevBest) + ")";
            Unlock(_level + 1); SaveGame(true);
            ShowOverlay($"Level {lvl} complete!", $"{timeLine}\nBonus +{bonus}\nScore: {_score}", "Next level", () => StartLevel(lvl + 1));
        }

        private void AddScore(int n, int? r, int? c)
        {
            _score += n;
            Stat(x => x.totalScore += n);
            if (_score > _best)
            {
                _best = _score;
                _st!.bestScore = _best;
            }
            if (r != null && c != null) Float("+" + n, 0, 0, .5f, Color.white, new Vector3(c.Value, N - 1 - r.Value, -.5f));
        }

        private void ShowHint()
        {
            if (_busy) return;
            var mv = _b.FindMoves();
            if (mv.Count == 0) return;
            _hint = mv[_rng.Next(mv.Count)];
            _hintAt = Now;
            var hh = _hint.Value;
            Burst(hh.a.r, hh.a.c, new Color(1f, .9f, .5f), 10, true); Burst(hh.b.r, hh.b.c, new Color(1f, .9f, .5f), 10, true);
            Float("Swap these two!", .5f, .1f, .7f, new Color(1f, .9f, .54f));
            Tone((880, .12, 0, .4), (1175, .15, .08, .4));
        }

        private void RestartLevel()
        {
            if (_busy || _ovShow || _playersShow) return;
            _score = _levelStartScore;
            StartLevel(_level);
        }

        // ================= overlays / level select =================

        private void ShowOverlay(string title, string text, string b1, Action a1, string? b2 = null, Action? a2 = null)
        {
            _ovTitle = title.ToUpperInvariant(); _ovText = text; _ovB1 = b1; _ovB2 = b2;
            _ov1 = () => { _ovShow = false; a1(); };
            _ov2 = () => { _ovShow = false; a2?.Invoke(); };
            _ovShow = true;
        }

        private int MaxPage => _unlocked / PerPage;
        private void OpenSelect() { _selPage = Math.Min((_level - 1) / PerPage, MaxPage); _selShow = true; }

        private void Unlock(int level)
        {
            if (level <= _unlocked) return;
            _unlocked = level;
            if (_player != null) try { Directory.CreateDirectory(Path.Combine(PlayersDir, _player)); File.WriteAllText(P("progress.txt"), _unlocked.ToString()); } catch { }
        }

        // ================= settings / save / continue (same files as the other versions) =================

        private void LoadSettings()
        {
            try { if (File.Exists(F("sound.txt"))) _muted = File.ReadAllText(F("sound.txt")).Trim() == "off"; } catch { }
            try { if (File.Exists(F("autohint.txt"))) _autoHint = File.ReadAllText(F("autohint.txt")).Trim() != "off"; } catch { }
        }

        private void SaveGame(bool fresh = false)
        {
            if (_player == null) return;
            SaveStats();
            try
            {
                Directory.CreateDirectory(Path.Combine(PlayersDir, _player));
                var types = new List<int>(); var tiles = new List<int>();
                if (!fresh)
                    for (int r = 0; r < N; r++) for (int c = 0; c < N; c++) { types.Add(_b.G[r, c]!.T); tiles.Add(_b.Tiles[r, c]); }
                File.WriteAllText(P("save.txt"),
                    $"{(fresh ? _level + 1 : _level)} {_score} {(fresh ? _score : _levelStartScore)} {(fresh ? 1 : 0)} {(fresh ? 0 : (int)(_levelSecs * 10))}\n{string.Join(" ", types)}\n{string.Join(" ", tiles)}\n");
            }
            catch { }
        }

        private void TryOfferContinue()
        {
            try
            {
                if (!File.Exists(P("save.txt"))) return;
                var lines = File.ReadAllLines(P("save.txt"));
                var h = lines[0].Split(' ').Select(int.Parse).ToArray();
                int level = h[0], score = h[1], startScore = h[2]; bool fresh = h[3] == 1;
                float savedSecs = h.Length > 4 ? h[4] / 10f : 0f;   // older saves have no time
                if (level < 1) return;
                Unlock(level);
                int[] types = fresh ? new int[0] : lines[1].Split(' ').Select(int.Parse).ToArray();
                int[] tiles = fresh ? new int[0] : lines[2].Split(' ').Select(int.Parse).ToArray();
                if (!fresh && !_b.Restore(level, types, tiles)) { try { File.Delete(P("save.txt")); } catch { } _b.LoadLevel(1); return; }

                ShowOverlay("Welcome back",
                    $"Level {level}  -  Score {score}\n" + (fresh ? "Ready for the next level." : "Your game was saved where you left off."),
                    "Continue", () =>
                    {
                        _score = score;
                        if (fresh) { StartLevel(level); return; }
                        _level = level; _levelStartScore = startScore;
                        Array.Clear(_flash, 0, _flash.Length); _sel = null; _hint = null; _lastAct = Now;
                        Float("Level " + level, .5f, .5f, 1.0f, new Color(1f, .9f, .54f));
                        _busy = false; _levelSecs = savedSecs; _timing = true;
                    },
                    "New game", () => { try { File.Delete(P("save.txt")); } catch { } _score = 0; StartLevel(1); });
            }
            catch { try { File.Delete(P("save.txt")); } catch { } }
        }

        /// <summary>Quit mid-animation: finish the move instantly so the save holds a settled board.</summary>
        private void OnApplicationQuit()
        {
            if (_ovShow || _player == null) { SaveStats(); return; }
            if (_busy)
            {
                for (int guard = 0; guard < 50; guard++)
                {
                    for (int c = 0; c < N; c++)
                    {
                        int w = N - 1;
                        for (int r = N - 1; r >= 0; r--) if (_b.G[r, c] is { } g) { _b.G[r, c] = null; _b.G[w--, c] = g; }
                        for (int r = w; r >= 0; r--) _b.G[r, c] = _b.NewGem(_b.RandType(), r, c);
                    }
                    var (list, _) = _b.FindMatches();
                    if (list.Count == 0) break;
                    foreach (var (r, c) in list) { if (_b.Tiles[r, c] > 0) _b.Tiles[r, c]--; _b.G[r, c] = null; _score += 10; }
                }
                if (_b.Remaining().cells == 0) { Unlock(_level + 1); SaveGame(true); return; }
                if (_b.FindMoves().Count == 0) _b.Reshuffle();
            }
            SaveGame();
        }

        // ================= sound =================

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();

        private void Tone(params (double f, double d, double delay, double vol)[] notes)
        {
            if (_muted || _audio == null) return;
            string key = string.Join("|", notes.Select(n => $"{n.f}:{n.d}:{n.delay}:{n.vol}"));
            if (!_clips.TryGetValue(key, out var clip))
            {
                const int rate = 22050;
                double total = notes.Max(n => n.delay + n.d) + .02;
                var data = new float[(int)(total * rate)];
                foreach (var (f, d, delay, vol) in notes)
                {
                    int start = (int)(delay * rate), len = (int)(d * rate);
                    for (int i = 0; i < len && start + i < data.Length; i++)
                        data[start + i] += (float)(Math.Sin(2 * Math.PI * f * i / rate) * Math.Exp(-5.0 * i / len) * vol * .35);
                }
                clip = AudioClip.Create("tone", data.Length, 1, rate, false);
                clip.SetData(data, 0);
                _clips[key] = clip;
            }
            _audio.PlayOneShot(clip);
        }

        // ================= tests (-gptest) =================

        private void TestLog(string s)
        {
            if (_testDir == null) return;
            try { File.AppendAllText(Path.Combine(_testDir, "log.txt"), $"{DateTime.Now:HH:mm:ss.fff} {s}\n"); } catch { }
        }

        private void TestStep()
        {
            double now = Now;
            if (_playersShow) { TestPlayers(); return; }
            if (_ovShow)
            {
                if (_ovTitle.Contains("COMPLETE"))
                {
                    SaveStats(); TestLog($"LEVEL COMPLETE level={_level} moves={_testMoves} score={_score}"); try { TestLog("stats.json: " + File.ReadAllText(P("stats.json")).Replace("\n", " ")); } catch { }
                    ScreenCapture.CaptureScreenshot(Path.Combine(_testDir!, "complete.png"));
                    StartCoroutine(QuitSoon());
                    _ovShow = false; _busy = true;
                    return;
                }
                if (now > 1200) { TestLog("pressing Play"); _ov1(); }
                return;
            }
            if (now > _testNextShot && _testShots < 3)
            {
                _testShots++; _testNextShot = now + 6000;
                ScreenCapture.CaptureScreenshot(Path.Combine(_testDir!, $"shot{_testShots}.png"));
                TestLog($"screenshot {_testShots} (moves {_testMoves}, tiles left {_b.Remaining().cells})");
            }
            if (now > 280000) { TestLog("FAIL: timed out"); Application.Quit(); return; }
            if (_busy) return;
            if (!_testHintDone && now > 2500) { _testHintDone = true; ShowHint(); TestLog("hint shown: " + (_hint != null)); return; }
            if (_hint != null && now - _hintAt < 1400)
            {
                if (now - _hintAt > 500 && !_testHintShot) { _testHintShot = true; ScreenCapture.CaptureScreenshot(Path.Combine(_testDir!, "hint.png")); TestLog("hint screenshot"); }
                return;
            }
            var moves = _b.FindMoves();
            if (moves.Count == 0) return;
            int bestScore = -1; var best = moves[0];
            foreach (var m in moves)
            {
                _b.Swap(m.a, m.b);
                var fm = _b.FindMatches().cells;
                int s = fm.Count(x => _b.Tiles[x.r, x.c] > 0) * 1000 + fm.Sum(x => x.r);
                _b.Swap(m.a, m.b);
                if (s > bestScore) { bestScore = s; best = m; }
            }
            _testMoves++;
            var bb = best;
            _ = RunSafe(() => Attempt(bb.a, bb.b));
            if (_testMoves % 10 == 0) TestLog($"move {_testMoves}: tiles left {_b.Remaining().cells}, score {_score}");
        }

        private System.Collections.IEnumerator QuitSoon() { yield return new WaitForSeconds(1.5f); Application.Quit(); }

        // ================= IMGUI (HUD, buttons, overlays) =================

        private GUIStyle _sLabel = null!, _sBtnGold = null!, _sBtnPurple = null!, _sBtnLocked = null!, _sBox = null!, _sPanel = null!;
        private Texture2D _tGold = null!, _tGoldHi = null!, _tPurple = null!, _tPurpleHi = null!, _tBox = null!, _tPanel = null!, _tLocked = null!, _tBarBg = null!, _tBarFill = null!, _tDim = null!;
        private Font? _font;

        private static Texture2D RoundTex(Color top, Color bottom, int radius = 10, int size = 48)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(radius - x - .5f, x + .5f - (size - radius), 0), dy = Mathf.Max(radius - y - .5f, y + .5f - (size - radius), 0);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius - d + .5f);
                    var c = Color.Lerp(bottom, top, y / (float)(size - 1)); c.a *= a;
                    t.SetPixel(x, y, c);
                }
            t.Apply(); return t;
        }

        private void InitGui()
        {
            // Android has none of the Windows/Mac fonts, so there the OS lookup gives a font with no glyphs (blank buttons).
            if (Application.platform != RuntimePlatform.Android)
                try { _font = Font.CreateDynamicFontFromOSFont(new[] { "Trebuchet MS", "Segoe UI", "Arial" }, 24); } catch { }
            if (_font == null)
                try { _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            _tGold = RoundTex(new Color(1f, .89f, .54f), new Color(.78f, .53f, .1f));
            _tGoldHi = RoundTex(new Color(1f, .94f, .68f), new Color(.88f, .62f, .16f));
            _tPurple = RoundTex(new Color(.29f, .23f, .47f), new Color(.2f, .15f, .35f));
            _tPurpleHi = RoundTex(new Color(.36f, .29f, .56f), new Color(.25f, .19f, .42f));
            _tBox = RoundTex(new Color(.17f, .125f, .31f), new Color(.11f, .08f, .22f));
            _tPanel = RoundTex(new Color(.05f, .03f, .1f, .94f), new Color(.05f, .03f, .1f, .94f), 16);
            _tLocked = RoundTex(new Color(.16f, .13f, .26f), new Color(.1f, .08f, .17f));
            _tBarBg = RoundTex(new Color(.055f, .03f, .125f), new Color(.055f, .03f, .125f), 5, 16);
            _tBarFill = RoundTex(new Color(1f, .9f, .54f), new Color(.78f, .53f, .1f), 5, 16);
            _tDim = new Texture2D(1, 1); _tDim.SetPixel(0, 0, new Color(.03f, .015f, .07f, .93f)); _tDim.Apply();
        }

        private void MakeStyles()
        {
            if (_sLabel != null) return;
            _sLabel = new GUIStyle(GUI.skin.label) { font = _font, alignment = TextAnchor.MiddleCenter, richText = false, wordWrap = true };
            GUIStyle Btn(Texture2D n, Texture2D h, Color tc) => new GUIStyle(GUI.skin.button)
            {
                font = _font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                normal = { background = n, textColor = tc }, hover = { background = h, textColor = tc },
                active = { background = h, textColor = tc }, focused = { background = n, textColor = tc },
                border = new RectOffset(14, 14, 14, 14),
            };
            _sBtnGold = Btn(_tGold, _tGoldHi, new Color(.16f, .1f, .01f));
            _sBtnPurple = Btn(_tPurple, _tPurpleHi, new Color(.92f, .87f, 1f));
            _sBtnLocked = Btn(_tLocked, _tLocked, new Color(.42f, .37f, .55f));
            _sBox = new GUIStyle { normal = { background = _tBox }, border = new RectOffset(14, 14, 14, 14) };
            _sPanel = new GUIStyle { normal = { background = _tPanel }, border = new RectOffset(16, 16, 16, 16) };
        }

        private void Label(Rect r, string t, int size, Color c, FontStyle fs = FontStyle.Bold, bool outline = false)
        {
            _sLabel.fontSize = size; _sLabel.fontStyle = fs;
            if (outline)
            {
                _sLabel.normal.textColor = new Color(.08f, .04f, .16f, c.a);
                for (int ox = -2; ox <= 2; ox += 2) for (int oy = -2; oy <= 2; oy += 2) if (ox != 0 || oy != 0) GUI.Label(new Rect(r.x + ox, r.y + oy, r.width, r.height), t, _sLabel);
            }
            _sLabel.normal.textColor = c;
            GUI.Label(r, t, _sLabel);
        }

        private bool Button(Rect r, string text, bool gold, int size = 20, bool locked = false)
        {
            var st = locked ? _sBtnLocked : gold ? _sBtnGold : _sBtnPurple;
            st.fontSize = size;
            return GUI.Button(r, text, st) && !locked;
        }

        private const string BuildTag = "3.3.0";
        private string _guiErr = "", _logErr = "";
        private GUIStyle? _sDiag;

        private void OnGUI()
        {
            try { DrawGui(); }
            catch (Exception ex)
            {
                var st = (ex.StackTrace ?? "").Split('\n');
                _guiErr = ex.GetType().Name + ": " + ex.Message + "\n" + string.Join("\n", st.Take(3));
            }
            // Diagnostics (build label + red error text) only in development builds, not in releases.
            if (!Debug.isDebugBuild) return;
            // Plain built-in style (no custom font), so this still shows if our own styles are the problem.
            GUI.matrix = Matrix4x4.identity;
            _sDiag ??= new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(14, Screen.height / 55), wordWrap = true };
            _sDiag.normal.textColor = new Color(1f, .6f, .6f);
            string err = _guiErr.Length > 0 ? "GUI error: " + _guiErr : _logErr.Length > 0 ? "Error: " + _logErr : "";
            if (err.Length > 0) GUI.Label(new Rect(8, Screen.height * .12f, Screen.width - 16, Screen.height * .5f), err, _sDiag);
            _sDiag.normal.textColor = new Color(.8f, .8f, .9f);
            GUI.Label(new Rect(8, Screen.height - _sDiag.fontSize * 2.2f, Screen.width / 2f, _sDiag.fontSize * 2f), "build " + BuildTag + (Application.platform == RuntimePlatform.Android ? " | font " + (_font != null ? _font.name : "none") : ""), _sDiag);
        }

        private void DrawGui()
        {
            MakeStyles();
            float s = _uiScale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            float W = Screen.width / s, H = Screen.height / s;
            var gold = new Color(.96f, .75f, .29f);

            // title
            Label(new Rect(0, 4, W, 38), "MANA PUZZLE", 32, new Color(1f, .87f, .45f));
            DrawPlayerTag(W);
            // stats
            var rem = _b.Remaining();
            string[] lab = { "LEVEL", "COMPLETED", "SCORE", "BEST", "TIME", "TILES LEFT" };
            string[] val = { _level.ToString(), Math.Max(0, _unlocked - 1).ToString(), _score.ToString(), _best.ToString(), FmtClock(_levelSecs), rem.cells.ToString() };
            float bw = (W - 28 - 5 * 8) / 6;
            for (int i = 0; i < 6; i++)
            {
                var rc = new Rect(14 + i * (bw + 8), 44, bw, 46);
                GUI.Box(rc, GUIContent.none, _sBox);
                Label(new Rect(rc.x, rc.y + 3, rc.width, 14), lab[i], 11, new Color(.73f, .66f, .88f), FontStyle.Normal);
                Label(new Rect(rc.x, rc.y + 15, rc.width, 30), val[i], 24, gold);
            }
            // progress bar
            var pr = new Rect(14, 96, W - 28, 10);
            GUI.DrawTexture(pr, _tBarBg);
            float frac = rem.totalLayers == 0 ? 0 : 1f - rem.layers / (float)rem.totalLayers;
            if (frac > .01f) GUI.DrawTexture(new Rect(pr.x, pr.y, pr.width * frac, pr.height), _tBarFill);

            // floating texts over the board
            double now = Now;
            for (int i = _floats.Count - 1; i >= 0; i--)
            {
                var f = _floats[i]; float p = (float)((now - f.T0) / f.Dur);
                if (p >= 1) { _floats.RemoveAt(i); continue; }
                Vector2 sp;
                if (f.World is { } w) { var v = _cam.WorldToScreenPoint(w); sp = new Vector2(v.x, Screen.height - v.y); }
                else sp = new Vector2(f.Frac.x * Screen.width, _topPx + f.Frac.y * (Screen.height - _topPx - _botPx));
                int size = Mathf.RoundToInt(f.Sz * 42 * (p < .15f ? .6f + p * 2.6f : 1f));
                var col = f.Col; col.a = p < .7f ? 1 : 1 - (p - .7f) / .3f;
                float y = sp.y / s - p * 40;
                Label(new Rect(sp.x / s - 300, y - 30, 600, 60), f.Txt, size, col, FontStyle.Bold, true);
            }

            // footer
            Label(new Rect(W - 190, H - 40, 176, 22), "by Wil Brown 2027", 15, new Color(.9f, .86f, 1f), FontStyle.Italic);
            float bwid = Mathf.Min(124, (W - 80) / 6), total = bwid * 6 + 50, x0 = (W - total) / 2, by = H - 54;
            int fs = bwid < 112 ? 14 : 16;
            GUI.enabled = !_playersShow;
            if (Button(new Rect(x0, by, bwid, 40), "Hint", false, fs)) { if (!_busy && !_ovShow && !_selShow && !_playersShow) { _lastAct = Now; ShowHint(); Stat(x => x.hints++); } }
            if (Button(new Rect(x0 + (bwid + 10), by, bwid, 40), "Restart", false, fs)) RestartLevel();
            if (Button(new Rect(x0 + (bwid + 10) * 2, by, bwid, 40), "Levels", false, fs)) { if (!_busy || _ovShow) OpenSelect(); }
            if (Button(new Rect(x0 + (bwid + 10) * 3, by, bwid, 40), "Players", false, fs)) OpenPlayers();
            if (Button(new Rect(x0 + (bwid + 10) * 4, by, bwid, 40), _autoHint ? "Auto hint: on" : "Auto hint: off", false, fs - 1))
            {
                _autoHint = !_autoHint; _hint = null; _lastAct = Now;
                try { Directory.CreateDirectory(Dir); File.WriteAllText(F("autohint.txt"), _autoHint ? "on" : "off"); } catch { }
            }
            if (Button(new Rect(x0 + (bwid + 10) * 5, by, bwid, 40), _muted ? "Sound: off" : "Sound: on", false, fs))
            {
                _muted = !_muted;
                try { Directory.CreateDirectory(Dir); File.WriteAllText(F("sound.txt"), _muted ? "off" : "on"); } catch { }
            }
            GUI.enabled = true;

            if (_playersShow) DrawPlayers(W, H);
            else if (_selShow) DrawSelect(W, H);
            else if (_ovShow) DrawOverlay(W, H);
        }

        private Rect ViewRect(float W, float H) => new Rect(14, TopUnits - 6, W - 28, H - TopUnits - BottomUnits + 12);

        private void DrawOverlay(float W, float H)
        {
            var vr = ViewRect(W, H);
            GUI.Box(vr, GUIContent.none, _sPanel);
            float cx = vr.center.x, cy = vr.center.y;
            Label(new Rect(vr.x, cy - 190, vr.width, 60), _ovTitle, 44, new Color(.96f, .75f, .29f));
            Label(new Rect(cx - 280, cy - 120, 560, 210), _ovText, 20, new Color(.89f, .85f, .97f), FontStyle.Normal);
            float bw = _ovB2 != null ? 180 : 210, gap = 14, total = _ovB2 != null ? bw * 2 + gap : bw;
            float bx = cx - total / 2, byy = cy + 110;
            if (Button(new Rect(bx, byy, bw, 52), _ovB1, true, 22)) _ov1();
            else if (_ovB2 != null && Button(new Rect(bx + bw + gap, byy, bw, 52), _ovB2, false, 20)) _ov2();
        }

        private void DrawSelect(float W, float H)
        {
            var vr = ViewRect(W, H);
            GUI.Box(vr, GUIContent.none, _sPanel);
            Label(new Rect(vr.x, vr.y + 14, vr.width, 50), "SELECT LEVEL", 38, new Color(.96f, .75f, .29f));
            float gw = Mathf.Min(vr.width - 60, 640), gh = vr.height - 150;
            float gap = 10, cs = Mathf.Min((gw - gap * 4) / 5, (gh - gap * 3) / 4);
            float gx = vr.center.x - (cs * 5 + gap * 4) / 2, gy = vr.y + 76;
            for (int i = 0; i < PerPage; i++)
            {
                int lvl = _selPage * PerPage + i + 1;
                var rc = new Rect(gx + (i % 5) * (cs + gap), gy + (i / 5) * (cs + gap), cs, cs);
                bool open = lvl <= _unlocked;
                if (Button(rc, lvl.ToString(), true, Mathf.RoundToInt(cs * .38f), !open))
                {
                    _selShow = false; _ovShow = false; _score = 0;
                    StartLevel(lvl);
                }
                if (lvl == _level) GUI.DrawTexture(new Rect(rc.x - 2, rc.y - 2, rc.width + 4, 3), Texture2D.whiteTexture);
            }
            float by = vr.yMax - 62;
            if (_selPage > 0 && Button(new Rect(vr.x + 30, by, 110, 44), "< Prev", false, 18)) _selPage--;
            if (Button(new Rect(vr.center.x - 70, by, 140, 44), "Close", true, 20)) _selShow = false;
            if (_selPage < MaxPage && Button(new Rect(vr.xMax - 140, by, 110, 44), "Next >", false, 18)) _selPage++;
        }
    }
}
