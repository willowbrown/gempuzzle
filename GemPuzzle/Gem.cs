using System;
using System.Windows.Media.Media3D;

namespace GemPuzzle;

/// <summary>One gem: logical grid position (Row/Col) plus a visual float position (X/Y) used for animation.</summary>
public sealed class Gem
{
    public int Type, Row, Col;
    public double X, Y;                 // animated position in grid units (col, row)
    public double Scale = 1;
    public double Spin, SpinSpeed;
    public double HoverT, SelT, Lift;
    public bool Hint;

    public readonly ModelVisual3D Visual = new();
    private readonly ScaleTransform3D _scale = new(1, 1, 1);
    private readonly AxisAngleRotation3D _rot = new(new Vector3D(0, 1, 0), 0);
    private readonly TranslateTransform3D _move = new();

    private static readonly Random Rng = new();

    public Gem(int type)
    {
        Type = type;
        Visual.Content = new GeometryModel3D(Meshes.GemMesh(type), Meshes.GemMaterial(type));
        var g = new Transform3DGroup();
        g.Children.Add(_scale);
        g.Children.Add(new RotateTransform3D(_rot));
        g.Children.Add(_move);
        Visual.Transform = g;
        Spin = Rng.NextDouble() * 360;
        SpinSpeed = 28 + Rng.NextDouble() * 22;
    }

    public void Update(double time)
    {
        double pulse = Hint ? 0.5 * (1 + Math.Sin(time * 9)) : 0;
        double s = Math.Max(0.001, Scale * 0.9 * (1 + 0.10 * HoverT + 0.16 * SelT + 0.14 * pulse));
        _scale.ScaleX = _scale.ScaleY = _scale.ScaleZ = s;
        _rot.Angle = Spin;
        _move.OffsetX = Board.WX(X);
        _move.OffsetY = 0.09 + Lift + SelT * (0.22 + 0.06 * Math.Sin(time * 8)) + pulse * 0.18;
        _move.OffsetZ = Board.WZ(Y);
    }
}
