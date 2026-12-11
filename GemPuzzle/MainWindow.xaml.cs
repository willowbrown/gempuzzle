using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace GemPuzzle;

public partial class MainWindow : Window
{
    private sealed class Particle
    {
        public ModelVisual3D V;
        public ScaleTransform3D S;
        public TranslateTransform3D T;
        public Point3D Pos;
        public Vector3D Vel;
        public double Life, Max, Size;
        public bool Glint;
    }

    private readonly Random _rng = new();
    private readonly Tweener _tw = new();
    private readonly Dictionary<ModelVisual3D, object> _pick = new();
    private readonly List<Gem> _gems = new();
    private readonly List<Particle> _particles = new();
    private readonly List<ModelVisual3D> _tileVisuals = new();
    private readonly GeometryModel3D[,] _tileModels = new GeometryModel3D[Board.N, Board.N];
    private readonly TranslateTransform3D[,] _tileMove = new TranslateTransform3D[Board.N, Board.N];
    private readonly List<Gem> _hintGems = new();
    private readonly PerspectiveCamera _cam = new() { FieldOfView = 40, NearPlaneDistance = 1, FarPlaneDistance = 200, UpDirection = new Vector3D(0, 1, 0) };

    private Board _board;
    private Gem _selected, _hovered, _dragFrom;
    private bool _busy, _levelDone, _overlayNext;
    private int _level = 1, _score, _levelStartScore, _toastId;
    private double _clock, _idle, _glintT;

    public MainWindow()
    {
        InitializeComponent();
        Sfx.Init();
        BuildStaticScene();
        View.Camera = _cam;
        Stage.SizeChanged += (_, _) => UpdateCamera();
        Loaded += (_, _) => { UpdateCamera(); CompositionTarget.Rendering += OnFrame; Fire(() => StartLevel(1)); };
        Closed += (_, _) => CompositionTarget.Rendering -= OnFrame;
    }

    private async void Fire(Func<Task> f)
    {
        try { await f(); }
        catch (Exception ex) { MessageBox.Show(ex.ToString(), "Gem Puzzle error"); }
    }

    // ===================================================================== scene
    private void BuildStaticScene()
    {
        var lights = new Model3DGroup();
        lights.Children.Add(new AmbientLight(Color.FromRgb(80, 76, 100)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(210, 204, 192), new Vector3D(-0.5, -1, -0.45)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(60, 75, 135), new Vector3D(0.7, -0.35, 0.8)));
        lights.Children.Add(new PointLight(Color.FromRgb(110, 100, 85), new Point3D(0, 9, 4)) { Range = 40 });
        View.Children.Add(new ModelVisual3D { Content = lights });

        View.Children.Add(Piece(Meshes.Slab, Meshes.SlabMaterial, 0, -0.20, 0));
        View.Children.Add(Piece(Meshes.BarH, Meshes.FrameMaterial, 0, -0.10, -4.36));
        View.Children.Add(Piece(Meshes.BarH, Meshes.FrameMaterial, 0, -0.10, 4.36));
        View.Children.Add(Piece(Meshes.BarV, Meshes.FrameMaterial, -4.36, -0.10, 0));
        View.Children.Add(Piece(Meshes.BarV, Meshes.FrameMaterial, 4.36, -0.10, 0));
    }

    private static ModelVisual3D Piece(MeshGeometry3D mesh, Material mat, double x, double y, double z) =>
        new() { Content = new GeometryModel3D(mesh, mat), Transform = new TranslateTransform3D(x, y, z) };

    private void UpdateCamera()
    {
        double w = Stage.ActualWidth, h = Stage.ActualHeight;
        if (w < 10 || h < 10) return;
        double aspect = w / h;
        double th = Math.Tan(_cam.FieldOfView * Math.PI / 360);          // WPF FOV is horizontal
        double elev = 62 * Math.PI / 180;
        double dW = 5.6 / th;
        double dH = (4.6 * Math.Sin(elev) + 1.6) / (th / aspect);
        double d = Math.Max(dW, dH);
        var target = new Point3D(0, 0.3, 0.5);
        var pos = new Point3D(target.X, target.Y + d * Math.Sin(elev), target.Z + d * Math.Cos(elev));
        _cam.Position = pos;
        _cam.LookDirection = target - pos;
    }

    private void ClearScene()
    {
        foreach (var g in _gems) View.Children.Remove(g.Visual);
        _gems.Clear();
        foreach (var v in _tileVisuals) View.Children.Remove(v);
        _tileVisuals.Clear();
        foreach (var p in _particles) View.Children.Remove(p.V);
        _particles.Clear();
        _pick.Clear();
        _selected = _hovered = _dragFrom = null;
        _hintGems.Clear();
    }

    private void BuildTiles()
    {
        for (int r = 0; r < Board.N; r++)
            for (int c = 0; c < Board.N; c++)
            {
                if (!_board.Valid[r, c]) continue;
                var model = new GeometryModel3D(Meshes.Tile, Meshes.TileMaterial(_board.Hits[r, c]));
                var move = new TranslateTransform3D(Board.WX(c), -1.5, Board.WZ(r));
                var v = new ModelVisual3D { Content = model, Transform = move };
                View.Children.Add(v);
                _tileVisuals.Add(v);
                _tileModels[r, c] = model;
                _tileMove[r, c] = move;
                _pick[v] = (r, c);
            }
    }

    private void AttachGem(Gem g)
    {
        _gems.Add(g);
        View.Children.Add(g.Visual);
        _pick[g.Visual] = g;
        g.Update(_clock);
    }

    private void DetachGem(Gem g)
    {
        View.Children.Remove(g.Visual);
        _gems.Remove(g);
        _pick.Remove(g.Visual);
    }

    // ===================================================================== frame loop
    private void OnFrame(object sender, EventArgs e)
    {
        double t = ((RenderingEventArgs)e).RenderingTime.TotalSeconds;
        double dt = t - _clock;
        if (dt <= 0) return;
        _clock = t;
        if (dt > 0.05) dt = 0.05;

        _tw.Update(dt);

        double k = Math.Min(1, dt * 12);
        foreach (var g in _gems)
        {
            g.SelT += ((g == _selected ? 1 : 0) - g.SelT) * k;
            g.HoverT += ((g == _hovered && !_busy ? 1 : 0) - g.HoverT) * k;
            g.Spin += g.SpinSpeed * (1 + g.SelT * 4) * dt;
            g.Update(t);
        }

        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Life -= dt;
            if (p.Life <= 0) { View.Children.Remove(p.V); _particles.RemoveAt(i); continue; }
            if (!p.Glint) p.Vel += new Vector3D(0, -7 * dt, 0);
            p.Pos += p.Vel * dt;
            if (p.Pos.Y < 0.1 && p.Vel.Y < 0) p.Vel = new Vector3D(p.Vel.X * 0.6, -p.Vel.Y * 0.4, p.Vel.Z * 0.6);
            double life01 = p.Life / p.Max;
            double s = Math.Max(0.001, p.Glint ? p.Size * Math.Sin(Math.PI * (1 - life01)) : p.Size * life01);
            p.S.ScaleX = p.S.ScaleY = p.S.ScaleZ = s;
            p.T.OffsetX = p.Pos.X; p.T.OffsetY = Math.Max(0.1, p.Pos.Y); p.T.OffsetZ = p.Pos.Z;
        }

        _glintT -= dt;
        if (_glintT < 0 && !_busy && _gems.Count > 0) { _glintT = 0.25 + _rng.NextDouble() * 0.45; GlintRandomGem(); }

        if (!_busy && !_levelDone && _hintGems.Count == 0 && _board != null)
        {
            _idle += dt;
            if (_idle > 10) ShowHint();
        }
    }

    // ===================================================================== particles
    private void Spawn(Point3D pos, Vector3D vel, int material, double size, double life, bool glint = false)
    {
        if (_particles.Count > 700) return;
        var s = new ScaleTransform3D(size, size, size);
        var tr = new TranslateTransform3D(pos.X, pos.Y, pos.Z);
        var grp = new Transform3DGroup();
        grp.Children.Add(s); grp.Children.Add(tr);
        var model = glint
            ? new GeometryModel3D(Meshes.Star, Meshes.GlintMaterial) { BackMaterial = Meshes.GlintMaterial }
            : new GeometryModel3D(Meshes.Spark, Meshes.SparkMaterial(material));
        var v = new ModelVisual3D { Content = model, Transform = grp };
        View.Children.Add(v);
        _particles.Add(new Particle { V = v, S = s, T = tr, Pos = pos, Vel = vel, Life = life, Max = life, Size = size, Glint = glint });
    }

    private void GlintRandomGem()
    {
        var g = _gems[_rng.Next(_gems.Count)];
        if (g.Scale < 0.9 || g.Y < 0) return;
        var pos = new Point3D(Board.WX(g.X) + 0.1, 0.78, Board.WZ(g.Y) + 0.12);
        Spawn(pos, new Vector3D(0, 0, 0), 0, 0.85 + _rng.NextDouble() * 0.4, 0.5, glint: true);
    }

    private void Burst(double col, double row, int material, int count, double speed, double y = 0.5)
    {
        var origin = new Point3D(Board.WX(col), y, Board.WZ(row));
        for (int i = 0; i < count; i++)
        {
            double a = _rng.NextDouble() * Math.PI * 2;
            double sp = speed * (0.4 + _rng.NextDouble() * 0.8);
            var vel = new Vector3D(Math.Cos(a) * sp, 1.5 + _rng.NextDouble() * speed, Math.Sin(a) * sp);
            Spawn(origin, vel, material, 0.7 + _rng.NextDouble() * 0.8, 0.55 + _rng.NextDouble() * 0.5);
        }
    }

    private void Firework()
    {
        var o = new Point3D((_rng.NextDouble() - 0.5) * 7, 1.5 + _rng.NextDouble() * 2.5, (_rng.NextDouble() - 0.5) * 6);
        int mat = _rng.Next(Meshes.GemTypes + 1);
        for (int i = 0; i < 26; i++)
        {
            double a = _rng.NextDouble() * Math.PI * 2, b = (_rng.NextDouble() - 0.5) * Math.PI;
            double sp = 3 + _rng.NextDouble() * 2.5;
            var vel = new Vector3D(Math.Cos(a) * Math.Cos(b) * sp, Math.Sin(b) * sp + 2, Math.Sin(a) * Math.Cos(b) * sp);
            Spawn(o, vel, mat, 1.0 + _rng.NextDouble() * 0.7, 0.9 + _rng.NextDouble() * 0.6);
        }
    }

    // ===================================================================== HUD
    private void UpdateHud()
    {
        LevelText.Text = _level.ToString();
        ScoreText.Text = _score.ToString("N0");
        if (_board != null)
        {
            int total = _board.CountTiles(), done = _board.CountGilded();
            TilesText.Text = $"{done} / {total}";
            Progress.Maximum = total;
            Progress.Value = done;
        }
    }

    private void ShowToast(string text)
    {
        int id = ++_toastId;
        Toast.Text = text;
        var tr = (TranslateTransform)Toast.RenderTransform;
        _ = _tw.Run(1.4, p =>
        {
            if (id != _toastId) return;
            Toast.Opacity = p < 0.12 ? p / 0.12 : p > 0.75 ? (1 - p) / 0.25 : 1;
            tr.Y = -22 * p;
        });
    }

    private void ShowOverlay(string title, string sub, string button, bool next)
    {
        OverTitle.Text = title; OverSub.Text = sub; OverBtn.Content = button;
        _overlayNext = next;
        Overlay.Visibility = Visibility.Visible;
    }

    // ===================================================================== game flow
    private async Task StartLevel(int lv)
    {
        _busy = true; _levelDone = false;
        Overlay.Visibility = Visibility.Collapsed;
        _level = lv;
        _levelStartScore = _score;
        ClearScene();
        _board = Board.ForLevel(lv, _rng);
        _board.FillInitial(_rng);
        BuildTiles();
        UpdateHud();
        foreach (var g in _board.Cells)
        {
            if (g == null) continue;
            g.Y = g.Row - 9 - g.Col * 0.35;
            AttachGem(g);
        }
        ShowToast($"Level {lv}");

        await _tw.Run(0.55, p =>
        {
            for (int r = 0; r < Board.N; r++)
                for (int c = 0; c < Board.N; c++)
                    if (_tileMove[r, c] != null && _board.Valid[r, c])
                    {
                        double q = Math.Clamp(p * 1.5 - (r + c) * 0.03, 0, 1);
                        _tileMove[r, c].OffsetY = -(1 - Ease.Smooth(q)) * 1.5;
                    }
        });
        await Fall(_gems.ToList());
        _busy = false; _idle = 0;
    }

    private async Task Fall(List<Gem> gems)
    {
        if (gems.Count == 0) return;
        foreach (var g in gems) if (!_gems.Contains(g)) AttachGem(g);
        var from = gems.Select(g => g.Y).ToArray();
        var to = gems.Select(g => (double)g.Row).ToArray();
        var dur = from.Select((f, i) => 0.14 + 0.10 * Math.Sqrt(Math.Max(0, to[i] - f))).ToArray();
        double total = dur.Max();
        await _tw.Run(total, p =>
        {
            double el = p * total;
            for (int i = 0; i < gems.Count; i++)
            {
                double q = Math.Min(1, el / dur[i]);
                gems[i].Y = from[i] + (to[i] - from[i]) * q * q;
            }
        });
        foreach (var g in gems) g.Y = g.Row;
    }

    private async Task SwapAnim(Gem a, Gem b)
    {
        double ax = a.X, ay = a.Y, bx = b.X, by = b.Y;
        await _tw.Run(0.2, p =>
        {
            double e = Ease.Smooth(p);
            a.X = ax + (bx - ax) * e; a.Y = ay + (by - ay) * e;
            b.X = bx + (ax - bx) * e; b.Y = by + (ay - by) * e;
            a.Lift = Math.Sin(p * Math.PI) * 0.35;      // the first gem hops over the other
            b.Lift = 0;
        });
        a.Lift = 0;
    }

    private async Task TrySwap(Gem a, Gem b)
    {
        _busy = true; _selected = null; _dragFrom = null; ClearHint(); _idle = 0;
        Sfx.Play("swap");
        await SwapAnim(a, b);
        _board.Swap(a, b);
        if (_board.FindMatches(out _).Count == 0)
        {
            Sfx.Play("invalid");
            await SwapAnim(a, b);
            _board.Swap(a, b);
            _busy = false;
            return;
        }
        await Resolve();

        if (_board.AllGilded()) { await LevelComplete(); return; }
        if (_board.FindHint() == null) await Reshuffle();
        _busy = false; _idle = 0;
    }

    private async Task Resolve()
    {
        int combo = 0;
        while (true)
        {
            var cells = _board.FindMatches(out int bonus);
            if (cells.Count == 0) break;
            combo++;

            int gain = (cells.Count * 10 + bonus) * combo;
            int gilded = 0;
            foreach (var (r, c) in cells)
            {
                if (_board.Hits[r, c] <= 0) continue;
                _board.Hits[r, c]--;
                _tileModels[r, c].Material = Meshes.TileMaterial(_board.Hits[r, c]);
                if (_board.Hits[r, c] == 0) { gilded++; _ = FlashTile(r, c); }
            }
            gain += gilded * 50 * combo;
            _score += gain;
            Sfx.Match(combo);
            if (gilded > 0) Sfx.Play("gild");

            if (combo >= 2) ShowToast($"Combo x{combo}!");
            else if (cells.Count >= 5) ShowToast("Excellent!");
            else if (bonus > 0) ShowToast("Four in a row!");

            var dying = cells.Select(rc => _board.Cells[rc.r, rc.c]).ToList();
            foreach (var g in dying)
            {
                Burst(g.X, g.Y, g.Type, 9, 2.6);
                _board.Cells[g.Row, g.Col] = null;
                if (g.Hint) g.Hint = false;
            }
            UpdateHud();

            await _tw.Run(0.24, p =>
            {
                foreach (var g in dying) { g.Scale = 1 + 0.25 * Math.Sin(p * Math.PI) - p; g.Spin += 14; }
            });
            foreach (var g in dying) DetachGem(g);

            await Fall(_board.Collapse(_rng));
        }
        UpdateHud();
    }

    private async Task FlashTile(int r, int c)
    {
        Burst(c, r, Meshes.GoldSpark, 7, 2.0, 0.2);
        var mv = _tileMove[r, c];
        await _tw.Run(0.4, p => mv.OffsetY = Math.Sin(p * Math.PI) * 0.35);
        mv.OffsetY = 0;
    }

    private async Task LevelComplete()
    {
        _levelDone = true;
        Sfx.Play("win");
        int bonus = 500 + 100 * _level;
        _score += bonus;
        UpdateHud();
        double next = 0;
        await _tw.Run(1.6, p =>
        {
            if (p >= next) { next += 0.12; Firework(); }
            foreach (var g in _gems)
                g.Lift = Math.Abs(Math.Sin(p * 7 + (g.Col + g.Row) * 0.45)) * 0.35 * (1 - p);
        });
        foreach (var g in _gems) g.Lift = 0;
        ShowOverlay("LEVEL COMPLETE", $"Bonus +{bonus:N0}\nScore {_score:N0}", "Next level", true);
    }

    private async Task Reshuffle()
    {
        ShowToast("No moves left — shuffling!");
        Sfx.Play("shuffle");
        await _tw.Run(0.35, p => { foreach (var g in _gems) g.Scale = 1 - p; });
        foreach (var g in _gems.ToList()) DetachGem(g);
        _board.FillInitial(_rng);
        foreach (var g in _board.Cells)
        {
            if (g == null) continue;
            g.Scale = 0;
            AttachGem(g);
        }
        await _tw.Run(0.4, p => { foreach (var g in _gems) g.Scale = Ease.Smooth(p); });
    }

    // ===================================================================== hints
    private void ShowHint()
    {
        ClearHint();
        var h = _board.FindHint();
        if (h == null) return;
        var a = _board.Cells[h.Value.a.r, h.Value.a.c];
        var b = _board.Cells[h.Value.b.r, h.Value.b.c];
        a.Hint = b.Hint = true;
        _hintGems.Add(a); _hintGems.Add(b);
    }

    private void ClearHint()
    {
        foreach (var g in _hintGems) g.Hint = false;
        _hintGems.Clear();
    }

    // ===================================================================== input
    private Gem GemAt(Point p)
    {
        Gem found = null;
        VisualTreeHelper.HitTest(View, null, res =>
        {
            if (res is RayHitTestResult && ((RayHitTestResult)res).VisualHit is ModelVisual3D mv && _pick.TryGetValue(mv, out var o))
            {
                if (o is Gem g) found = g;
                else if (o is ValueTuple<int, int> rc) found = _board.Cells[rc.Item1, rc.Item2];
                if (found != null) return HitTestResultBehavior.Stop;
            }
            return HitTestResultBehavior.Continue;
        }, new PointHitTestParameters(p));
        return found;
    }

    private static bool Adjacent(Gem a, Gem b) => Math.Abs(a.Row - b.Row) + Math.Abs(a.Col - b.Col) == 1;

    private void DoSwap(Gem a, Gem b) => Fire(() => TrySwap(a, b));

    private void Stage_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_busy || _board == null || Overlay.Visibility == Visibility.Visible) return;
        var g = GemAt(e.GetPosition(View));
        if (g == null) return;
        _idle = 0; ClearHint();
        _dragFrom = g;
        if (_selected != g && !(_selected != null && Adjacent(_selected, g))) Sfx.Play("select");
        if (_selected == null) _selected = g;
        else if (_selected == g) _selected = null;
        else if (Adjacent(_selected, g)) { DoSwap(_selected, g); }
        else _selected = g;
    }

    private void Stage_MouseMove(object sender, MouseEventArgs e)
    {
        if (_board == null) return;
        var g = _busy ? null : GemAt(e.GetPosition(View));
        _hovered = g;
        if (!_busy && g != null && _dragFrom != null && e.LeftButton == MouseButtonState.Pressed
            && g != _dragFrom && Adjacent(g, _dragFrom))
        {
            var from = _dragFrom;
            _dragFrom = null;
            DoSwap(from, g);
        }
    }

    private void Stage_MouseUp(object sender, MouseButtonEventArgs e) => _dragFrom = null;
    private void Stage_MouseLeave(object sender, MouseEventArgs e) { _hovered = null; _dragFrom = null; }

    private void Sound_Click(object sender, RoutedEventArgs e)
    {
        Sfx.Muted = !Sfx.Muted;
        SoundBtn.Content = Sfx.Muted ? "Sound: Off" : "Sound: On";
    }

    private void Hint_Click(object sender, RoutedEventArgs e)
    {
        if (!_busy && !_levelDone && _board != null) { _selected = null; ShowHint(); }
    }

    private void Restart_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _score = _levelStartScore;
        Fire(() => StartLevel(_level));
    }

    private void NewGame_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _score = 0;
        Fire(() => StartLevel(1));
    }

    private void OverBtn_Click(object sender, RoutedEventArgs e)
    {
        Overlay.Visibility = Visibility.Collapsed;
        int next = _overlayNext ? _level + 1 : _level;
        Fire(() => StartLevel(next));
    }
}
