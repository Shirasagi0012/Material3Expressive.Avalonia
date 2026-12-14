// Material3 Text.kt and Foundation TextLinkScope.kt, pinned Compose baseline.
// Copyright The Android Open Source Project. Licensed under Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Metadata;
using Avalonia.LogicalTree;

namespace Material3Expressive.Components;

/// <summary>An interactive range of inline text inside a TextLinkHost.</summary>
[PseudoClasses(":focus", ":pointerover", ":pressed")]
public sealed class TextLink : Span
{
    public static readonly StyledProperty<Uri?> NavigateUriProperty =
        AvaloniaProperty.Register<TextLink, Uri?>(nameof(NavigateUri));

    public Uri? NavigateUri { get => GetValue(NavigateUriProperty); set => SetValue(NavigateUriProperty, value); }

    /// <summary>Handles activation in place of the default URI launcher.</summary>
    public event EventHandler? Click;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        // StyledElement removes the old theme. Unlike a Control, this inline
        // won't receive a measure pass that applies the replacement.
        if (change.Property == ThemeProperty && this is ILogical { IsAttachedToLogicalTree: true })
            ApplyStyling();
    }

    internal void Activate(Control target)
    {
        if (Click is { } listener) listener(this, EventArgs.Empty);
        else if (NavigateUri is { IsAbsoluteUri: true } uri && TopLevel.GetTopLevel(target) is { } root)
            _ = root.Launcher.LaunchUriAsync(uri);
    }

    internal void SetInteraction(bool focus, bool hover, bool press)
    {
        PseudoClasses.Set(":focus", focus);
        PseudoClasses.Set(":pointerover", hover);
        PseudoClasses.Set(":pressed", press);
    }
}
