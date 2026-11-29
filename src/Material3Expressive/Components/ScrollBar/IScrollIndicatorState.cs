namespace Material3Expressive.Components;

/// <summary>Scroll metrics in physical pixels for a non-interactive Material scrollbar.</summary>
public interface IScrollIndicatorState
{
    int ScrollOffset { get; }
    int ContentSize { get; }
    int ViewportSize { get; }
    /// <summary>Raised on the UI thread when the current metrics change.</summary>
    event EventHandler? MetricsChanged;
}
