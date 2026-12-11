using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GemPuzzle;

public static class Ease
{
    public static double Smooth(double t) => t * t * (3 - 2 * t);
}

/// <summary>
/// Tiny frame-driven tween engine. Run() returns a Task that completes when the
/// animation finishes, so game flow can be written as straight-line async code.
/// </summary>
public sealed class Tweener
{
    private sealed class Tween
    {
        public double Duration, Elapsed;
        public Action<double> Step;
        public TaskCompletionSource Done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private readonly List<Tween> _active = new();

    public Task Run(double seconds, Action<double> step)
    {
        if (seconds <= 0) { step(1); return Task.CompletedTask; }
        var t = new Tween { Duration = seconds, Step = step };
        _active.Add(t);
        step(0);
        return t.Done.Task;
    }

    public void Update(double dt)
    {
        if (_active.Count == 0) return;
        foreach (var t in _active.ToArray())
        {
            t.Elapsed += dt;
            double p = Math.Min(1, t.Elapsed / t.Duration);
            t.Step(p);
            if (p >= 1)
            {
                _active.Remove(t);
                t.Done.SetResult();
            }
        }
    }
}
