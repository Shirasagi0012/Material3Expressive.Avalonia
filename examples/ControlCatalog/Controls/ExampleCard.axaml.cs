using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Material3Expressive.Tokens;

namespace ControlCatalog.Controls;

public class ExampleCard : ContentControl
{
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<ExampleCard, string?>(nameof(Title));

    public static readonly StyledProperty<string?> DescriptionProperty =
        AvaloniaProperty.Register<ExampleCard, string?>(nameof(Description));

    public static readonly StyledProperty<string?> ApiTagsProperty =
        AvaloniaProperty.Register<ExampleCard, string?>(nameof(ApiTags));

    public static readonly StyledProperty<string?> AnchorIdProperty =
        AvaloniaProperty.Register<ExampleCard, string?>(nameof(AnchorId));

    private TextBlock? _descriptionText;
    private WrapPanel? _apiTagsPanel;

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    /// <summary>Comma-separated public API symbols (e.g. "MaterialTonalButtonTheme, Classes=medium").</summary>
    public string? ApiTags
    {
        get => GetValue(ApiTagsProperty);
        set => SetValue(ApiTagsProperty, value);
    }

    public string? AnchorId
    {
        get => GetValue(AnchorIdProperty);
        set => SetValue(AnchorIdProperty, value);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _descriptionText = e.NameScope.Find<TextBlock>("PART_Description");
        _apiTagsPanel = e.NameScope.Find<WrapPanel>("PART_ApiTags");
        UpdateDescriptionVisibility();
        RebuildApiTags();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == DescriptionProperty)
            UpdateDescriptionVisibility();
        else if (change.Property == ApiTagsProperty)
            RebuildApiTags();
    }

    private void UpdateDescriptionVisibility()
    {
        if (_descriptionText is not null)
            _descriptionText.IsVisible = !string.IsNullOrWhiteSpace(Description);
    }

    private void RebuildApiTags()
    {
        if (_apiTagsPanel is null)
            return;

        _apiTagsPanel.Children.Clear();

        var tags = (ApiTags ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var tag in tags)
        {
            var pill = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 3)
            };
            pill.BindTokenBrush(Border.BackgroundProperty, MaterialTokens.Sys.Color.SurfaceContainerHigh);

            var label = new TextBlock
            {
                Text = tag,
                FontFamily = new FontFamily("Cascadia Mono, JetBrains Mono, Consolas, Monospace"),
                FontSize = 12
            };
            label.BindTokenBrush(TextBlock.ForegroundProperty, MaterialTokens.Sys.Color.OnSurfaceVariant);

            pill.Child = label;
            _apiTagsPanel.Children.Add(pill);
        }

        _apiTagsPanel.IsVisible = _apiTagsPanel.Children.Count > 0;
    }
}
