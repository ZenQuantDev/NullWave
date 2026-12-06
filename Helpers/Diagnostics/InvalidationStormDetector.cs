using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Serilog;

namespace NullWave.Helpers.Diagnostics;

/// <summary>
/// Dev tool (Settings > Dev > Invalidation Storm Detector). While attached to a window it follows the
/// control under the pointer and logs a warning when that control goes through more than
/// <see cref="Threshold"/> layout passes during one hover. Helps find "animation storms" and
/// overlapping hit-test areas that waste GPU time.
/// </summary>
public sealed class InvalidationStormDetector : IDisposable
{
    public const int Threshold = 5;

    private readonly TopLevel _root;
    private Control? _hovered;
    private int _passes;

    public InvalidationStormDetector(TopLevel root)
    {
        _root = root;
        _root.AddHandler(InputElement.PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        var control = e.Source as Control;
        if (ReferenceEquals(control, _hovered)) return;
        EndHover();
        _hovered = control;
        if (_hovered != null) _hovered.LayoutUpdated += OnLayoutUpdated;
    }

    private void OnLayoutUpdated(object? sender, EventArgs e) => _passes++;

    private void EndHover()
    {
        if (_hovered == null) return;
        _hovered.LayoutUpdated -= OnLayoutUpdated;
        if (_passes > Threshold)
            Log.Warning("[Perf] Invalidation storm on {Control}: {Count} layout passes during a single hover.",
                _hovered.GetType().Name, _passes);
        _hovered = null;
        _passes = 0;
    }

    public void Dispose()
    {
        _root.RemoveHandler(InputElement.PointerMovedEvent, OnPointerMoved);
        EndHover();
    }
}
