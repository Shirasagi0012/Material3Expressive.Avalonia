// NestedScrollNode.kt / Scrollable.kt / AbstractScrollableNode.kt at docs/upstream-baseline.json.
// Copyright The Android Open Source Project. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation.Input;

/// <summary>
/// An ancestor's part in a one-axis scroll. Values are physical pixels (pixels per second for fling).
/// Positive moves content right or down. Return only what this participant consumed. Post callbacks
/// receive the child and inner post consumption, excluding any pre consumption.
/// </summary>
public interface IMaterialNestedScrollConnection
{
    float OnPreScroll(Orientation axis, float available, bool isUserInput) => 0;
    float OnPostScroll(Orientation axis, float consumed, float available, bool isUserInput) => 0;
    Task<float> OnPreFlingAsync(Orientation axis, float available, CancellationToken cancellationToken) =>
        Task.FromResult(0f);
    Task<float> OnPostFlingAsync(Orientation axis, float consumed, float available, CancellationToken cancellationToken) =>
        Task.FromResult(0f);
}

public static partial class MaterialScrollInput
{
    public static readonly AttachedProperty<IMaterialNestedScrollConnection?> NestedScrollConnectionProperty =
        AvaloniaProperty.RegisterAttached<Control, IMaterialNestedScrollConnection?>("NestedScrollConnection", typeof(MaterialScrollInput));
    public static readonly AttachedProperty<bool> NestedScrollEnabledProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("NestedScrollEnabled", typeof(MaterialScrollInput), true, inherits: true);

    public static IMaterialNestedScrollConnection? GetNestedScrollConnection(Control owner) =>
        owner.GetValue(NestedScrollConnectionProperty);

    /// <summary>Install a connection on this ancestor in place of its default handling.
    /// Set null to use built-in handling. Connections are visited once, without inheritance.</summary>
    public static void SetNestedScrollConnection(Control owner, IMaterialNestedScrollConnection? connection) =>
        owner.SetValue(NestedScrollConnectionProperty, connection);

    public static bool GetNestedScrollEnabled(Control control) => control.GetValue(NestedScrollEnabledProperty);
    /// <summary>Enable or disable ancestor dispatch from Material scroll sources in this subtree.</summary>
    public static void SetNestedScrollEnabled(Control control, bool enabled) => control.SetValue(NestedScrollEnabledProperty, enabled);

    private static IEnumerable<IMaterialNestedScrollConnection> Ancestors(Control source)
    {
        if (!GetNestedScrollEnabled(source)) yield break;
        foreach (var parent in source.GetVisualAncestors().OfType<Control>())
        {
            if (!parent.IsEffectivelyEnabled) continue;
            if ((GetNestedScrollConnection(parent) ?? parent as IMaterialNestedScrollConnection) is { } connection)
                yield return connection;
            else if (parent is ScrollViewer viewer && PhysicalScrollConnection.Supports(viewer))
                yield return PhysicalScrollConnection.For(viewer);
        }
    }

    /// <summary>Dispatch one physical axis displacement starting immediately outside source.
    /// The callback consumes content movement after pre-scroll. Returns total consumed pixels.</summary>
    public static float DispatchScroll(Control source, Orientation axis, float available, Func<float, float> consumeContent,
        bool isUserInput = true)
    {
        source.VerifyAccess();
        ArgumentNullException.ThrowIfNull(consumeContent);
        var parents = Ancestors(source).ToArray();
        var pre = 0f;
        for (var i = parents.Length - 1; i >= 0; i--)
            pre += parents[i].OnPreScroll(axis, available - pre, isUserInput);
        var remaining = available - pre;
        var body = consumeContent(remaining);
        remaining -= body;
        var post = 0f;
        foreach (var parent in parents)
        {
            var consumed = parent.OnPostScroll(axis, body + post, remaining, isUserInput);
            remaining -= consumed;
            post += consumed;
        }
        return pre + body + post;
    }

    /// <summary>Dispatch a physical axis release. The callback and this method return consumed
    /// velocity in px/s. Dispatch the body's subsequent movement with isUserInput set to false.</summary>
    public static async Task<float> DispatchFlingAsync(Control source, Orientation axis, float available,
        Func<float, CancellationToken, Task<float>> consumeContent, CancellationToken cancellationToken = default)
    {
        source.VerifyAccess();
        ArgumentNullException.ThrowIfNull(consumeContent);
        var parents = Ancestors(source).ToArray();
        var pre = 0f;
        for (var i = parents.Length - 1; i >= 0; i--)
        {
            cancellationToken.ThrowIfCancellationRequested();
            pre += await parents[i].OnPreFlingAsync(axis, available - pre, cancellationToken);
        }
        cancellationToken.ThrowIfCancellationRequested();
        var remaining = available - pre;
        var body = await consumeContent(remaining, cancellationToken);
        remaining -= body;
        var post = 0f;
        foreach (var parent in parents)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var consumed = await parent.OnPostFlingAsync(axis, body + post, remaining, cancellationToken);
            remaining -= consumed;
            post += consumed;
        }
        cancellationToken.ThrowIfCancellationRequested();
        return available - remaining;
    }
}
