using System.Collections;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Baseline;
using Material3Expressive.Components;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class NativeAutoCompleteBoxThemeTests
{
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void TypingFiltersAndNativeKeysPreviewCancelAndCommit(bool fluent)
    {
        var box = new AutoCompleteBox
        {
            ItemsSource = new[] { "Taipei", "Tainan", "Kyoto" },
            MinimumPrefixLength = 2,
            FilterMode = AutoCompleteFilterMode.StartsWith,
            PlaceholderText = "Destination",
        };
        var before = new Button { Content = "Before" };
        var window = Show(new StackPanel { Children = { before, box } }, fluent);
        try
        {
            Assert.True(before.Focus());
            Press(window, Key.Tab, PhysicalKey.Tab);
            window.KeyTextInput("T");
            Layout(window);
            Assert.Equal("T", box.Text);
            Assert.False(box.IsDropDownOpen);

            var editor = Editor(box);
            Assert.True(editor.IsFocused);
            Assert.Equal("Destination", editor.PlaceholderText);
            window.KeyTextInput("a");
            Layout(window);
            var (_, popup, list) = Parts(box);
            Assert.Equal("Ta", box.SearchText);
            Assert.True(popup.IsOpen);
            Assert.Equal(new[] { "Taipei", "Tainan" }, list.Items.Cast<string>());

            Press(window, Key.Down, PhysicalKey.ArrowDown);
            Assert.Equal("Taipei", box.Text);
            Press(window, Key.Down, PhysicalKey.ArrowDown);
            Assert.Equal("Tainan", list.SelectedItem);
            Press(window, Key.Up, PhysicalKey.ArrowUp);
            Assert.Equal("Taipei", list.SelectedItem);
            Press(window, Key.Escape, PhysicalKey.Escape);
            Assert.False(popup.IsOpen);
            Assert.Equal("Ta", box.Text);
            Assert.Null(box.SelectedItem);
            Assert.True(editor.IsFocused);

            window.KeyTextInput("i");
            Layout(window);
            Press(window, Key.Down, PhysicalKey.ArrowDown);
            Press(window, Key.Enter, PhysicalKey.Enter);
            Assert.False(popup.IsOpen);
            Assert.Equal("Taipei", box.SelectedItem);
            Assert.Equal("Taipei", editor.Text);
            Assert.True(editor.IsFocused);
            Assert.Equal(editor.SelectionStart, editor.SelectionEnd);

            Press(window, Key.A, PhysicalKey.A, RawInputModifiers.Control);
            Press(window, Key.Back, PhysicalKey.Backspace);
            Assert.Equal(string.Empty, box.Text);
            Assert.Null(box.SelectedItem);
            Assert.False(popup.IsOpen);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void NativePointerPicksATemplatedResultAndOutsidePressDismisses(bool fluent)
    {
        var box = new AutoCompleteBox
        {
            VerticalAlignment = VerticalAlignment.Top,
            ItemsSource = new[] { "Taipei", "Tainan", "Kyoto" },
            ItemTemplate = new FuncDataTemplate<string>((item, _) => new TextBlock { Text = $"To {item}" }),
        };
        var outside = new Button { Content = "Outside", VerticalAlignment = VerticalAlignment.Bottom };
        var window = Show(new Grid { Children = { box, outside } }, fluent);
        try
        {
            Click(box);
            window.KeyTextInput("Ta");
            Layout(window);
            var (editor, popup, list) = Parts(box);
            Assert.True(popup.IsOpen);
            Assert.Same(box.ItemTemplate, list.ItemTemplate);
            var item = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(1));
            Assert.Contains(item.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "To Tainan");
            Click(item);
            Layout(window);
            Assert.False(popup.IsOpen);
            Assert.Equal("Tainan", box.SelectedItem);
            Assert.True(editor.IsFocused);

            Press(window, Key.A, PhysicalKey.A, RawInputModifiers.Control);
            window.KeyTextInput("Ky");
            Layout(window);
            Assert.True(popup.IsOpen);
            Click(outside);
            Layout(window);
            Assert.False(popup.IsOpen);
            Assert.False(box.IsDropDownOpen);
            Assert.Equal("Ky", box.Text);

            Press(window, Key.A, PhysicalKey.A, RawInputModifiers.Control);
            Assert.NotEqual(editor.SelectionStart, editor.SelectionEnd);
            Click(outside);
            Layout(window);
            Assert.True(outside.IsFocused);
            Assert.Equal(editor.SelectionStart, editor.SelectionEnd);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TypingStartsAsyncPopulationAndCancelsThePreviousQuery(bool fluent)
    {
        var stale = new TaskCompletionSource<IEnumerable<object>>();
        var current = new TaskCompletionSource<IEnumerable<object>>();
        var populated = new TaskCompletionSource();
        var requests = new List<(string? Query, CancellationToken Token)>();
        var box = new AutoCompleteBox
        {
            FilterMode = AutoCompleteFilterMode.None,
            IsTextCompletionEnabled = true,
            AsyncPopulator = (query, token) =>
            {
                requests.Add((query, token));
                return query == "T" ? stale.Task : current.Task;
            },
        };
        box.Populated += (_, _) => populated.TrySetResult();
        var window = Show(box, fluent);
        try
        {
            Click(box);
            window.KeyTextInput("T");
            Layout(window);
            Assert.Equal("T", Assert.Single(requests).Query);
            Assert.False(box.IsDropDownOpen);

            window.KeyTextInput("a");
            Layout(window);
            Assert.Equal(new[] { "T", "Ta" }, requests.Select(request => request.Query));
            Assert.True(requests[0].Token.IsCancellationRequested);
            Assert.False(requests[1].Token.IsCancellationRequested);

            current.SetResult(["Taipei", "Tainan"]);
            await populated.Task.WaitAsync(TimeSpan.FromSeconds(5));
            stale.SetResult(["Tokyo"]);
            Layout(window);
            var (editor, popup, list) = Parts(box);
            Assert.True(popup.IsOpen);
            Assert.Equal(new[] { "Taipei", "Tainan" }, list.Items.Cast<string>());
            Assert.Equal("Taipei", editor.Text);
            Assert.Equal(2, editor.SelectionStart);
            Assert.Equal(6, editor.SelectionEnd);
            Press(window, Key.Escape, PhysicalKey.Escape);
            Assert.False(popup.IsOpen);
            Assert.Equal("Ta", editor.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public void SuggestionsFitAboveTheEditorAndFollowTheScopedTheme(FlowDirection direction)
    {
        var box = new AutoCompleteBox
        {
            Width = 180,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 186, 0, 0),
            FlowDirection = direction,
            ItemsSource = Enumerable.Range(1, 100).Select(i => $"Taipei station {i}").ToArray(),
        };
        var scope = new ThemeVariantScope { RequestedThemeVariant = ThemeVariant.Dark, Child = box };
        var window = Show(scope, fluent: false);
        try
        {
            Click(box);
            window.KeyTextInput("Tai");
            Layout(window);
            var (editor, popup, list) = Parts(box);
            Assert.True(popup.IsOpen);
            Assert.Equal(100, list.ItemCount);
            var surface = Assert.Single(popup.Child!.GetVisualDescendants().OfType<MaterialSurface>(),
                element => element.Name == "PART_SuggestionsContainer");
            var position = surface.TranslatePoint(default, window)!.Value;
            var anchor = box.TranslatePoint(default, window)!.Value;
            Assert.True(position.Y >= 0 && position.Y + surface.Bounds.Height <= anchor.Y + 1,
                $"Popup at {position} with size {surface.Bounds.Size}, editor at {anchor}.");
            Assert.True(surface.Bounds.Width >= box.Bounds.Width);
            Assert.Equal(direction, list.FlowDirection);
            Assert.True(Assert.IsType<ScrollViewer>(list.Scroll).Extent.Height > list.Scroll!.Viewport.Height);

            var colors = new ColorScheme();
            AssertAppearance(ThemeVariant.Dark);
            scope.RequestedThemeVariant = ThemeVariant.Light;
            Layout(window);
            AssertAppearance(ThemeVariant.Light);

            box.MaxDropDownHeight = 86;
            Layout(window);
            Assert.InRange(surface.Bounds.Height, 1, 86);

            void AssertAppearance(ThemeVariant variant)
            {
                Assert.Equal(variant, list.ActualThemeVariant);
                AssertColor(editor.Background, MaterialTokens.Sys.Color.SurfaceContainerHighest);
                AssertColor(surface.Background, MaterialTokens.Sys.Color.SurfaceContainerLow);
                Press(window, Key.Down, PhysicalKey.ArrowDown);
                var selected = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(list.SelectedIndex));
                AssertColor(selected.Background, MaterialTokens.Sys.Color.TertiaryContainer);
                AssertColor(selected.Foreground, MaterialTokens.Sys.Color.OnTertiaryContainer);

                void AssertColor(IBrush? brush, MaterialTokenKey<Color> key)
                {
                    Assert.True(colors.TryGetToken(key, variant, out var expected));
                    Assert.Equal(Assert.IsType<Color>(expected), Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color);
                }
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void BoundValidationAndExplicitEditorOverridesFollowNativeInput()
    {
        const string required = "Enter a destination";
        var model = new RequiredQuery(required);
        var box = new AutoCompleteBox
        {
            MaxLength = 3,
            PlaceholderForeground = Brushes.Navy,
            InnerLeftContent = new TextBlock { Text = "To" },
        };
        box.Bind(AutoCompleteBox.TextProperty, new Binding(nameof(RequiredQuery.Text)) { Source = model });
        var window = Show(box, fluent: false);
        try
        {
            var editor = Editor(box);
            var validation = Assert.Single(box.GetVisualDescendants().OfType<DataValidationErrors>());
            Assert.Same(box, validation.Owner);
            Assert.True(DataValidationErrors.GetHasErrors(box));
            Assert.Equal(new[] { required }, DataValidationErrors.GetErrors(editor)?.Cast<string>());
            Assert.Contains(validation.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == required);
            Assert.Same(Brushes.Navy, editor.PlaceholderForeground);
            Assert.Same(box.InnerLeftContent, editor.InnerLeftContent);

            Assert.True(editor.Focus());
            window.KeyTextInput("Taipei");
            Layout(window);
            Assert.Equal("Tai", model.Text);
            Assert.False(DataValidationErrors.GetHasErrors(box));
            Assert.False(DataValidationErrors.GetHasErrors(editor));
            Assert.DoesNotContain(validation.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == required);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitThemeCanSupplyItsOwnTemplate(bool compact)
    {
        var template = new FuncControlTemplate<AutoCompleteBox>((_, scope) =>
        {
            var editor = new TextBox { Name = "PART_TextBox", PlaceholderText = "Custom template" };
            scope.Register(editor.Name, editor);
            return editor;
        });
        var box = new AutoCompleteBox
        {
            Theme = new ControlTheme(typeof(AutoCompleteBox))
            {
                Setters = { new Setter(TemplatedControl.TemplateProperty, template) },
            },
        };
        if (compact)
            AddCompact(box);
        var window = Show(box, fluent: false);
        try
        {
            var editor = Editor(box);
            Assert.Equal("Custom template", editor.PlaceholderText);
            Assert.DoesNotContain(box.GetVisualDescendants(), visual => visual is Popup);
            Click(editor);
            window.KeyTextInput("Ta");
            Layout(window);
            Assert.Equal("Ta", box.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void OpenSuggestionsRemeasureWithScopedDensityAndKeepStandardMenuOverrides()
    {
        var box = DestinationBox();
        var sibling = DestinationBox();
        var resources = new MaterialResource();
        var scope = new StackPanel { Children = { box } };
        scope.Resources.MergedDictionaries.Add(resources);
        var window = Show(new StackPanel { Children = { scope, sibling } }, fluent: false);
        try
        {
            var (editor, popup, list) = Parts(box);
            var emptySize = editor.Bounds.Size;
            Assert.Equal(new Size(220, 57), emptySize);
            TypeQuery(box, window);
            var editorSize = editor.Bounds.Size;
            Assert.Equal("De", editor.Text);
            Assert.Equal(new Size(220, 56), editorSize);
            AssertRows(list, 48, 5);

            var first = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(0));
            Assert.Equal(16, first.FontSize);
            var compact = new CompactDensityTokenSource();
            var minimum = new MaterialTokenKey<double>("test.suggestion.minimum-height");
            scope.Resources[MaterialTokens.Comp.Menu.MinimumInteractiveSize] = new TokenRef(minimum);
            scope.Resources[minimum] = 52d;
            Layout(window);
            AssertRows(list, 52, 4);

            box.Resources[minimum] = 54d;
            Layout(window);
            AssertRows(list, 54, 4);

            resources.Children.Add(compact);
            Layout(window);
            AssertRows(list, 54, 4);
            scope.Resources.Remove(MaterialTokens.Comp.Menu.MinimumInteractiveSize);
            Layout(window);
            AssertRows(list, 28, 8);
            Assert.Equal(13, first.FontSize);
            Assert.Equal(new Thickness(8, 0), first.Padding);
            Assert.Equal(32, editor.Bounds.Height);

            var compactEditorSize = editor.Bounds.Size;
            Assert.Equal("De", editor.Text);
            Assert.Equal(new Size(220, 48), compactEditorSize);
            box.Resources[MaterialTokens.Comp.AutoCompleteBox.SuggestionMinimumHeight] = 46d;
            Layout(window);
            AssertRows(list, 46, 5);
            Assert.Equal(compactEditorSize, editor.Bounds.Size);
            Press(window, Key.Escape, PhysicalKey.Escape);
            Assert.False(popup.IsOpen);
            Press(window, Key.Down, PhysicalKey.ArrowDown);
            Assert.True(popup.IsOpen);
            AssertRows(list, 46, 5);

            box.Resources.Remove(MaterialTokens.Comp.AutoCompleteBox.SuggestionMinimumHeight);
            Layout(window);
            AssertRows(list, 28, 8);
            resources.Children.Remove(compact);
            Layout(window);
            AssertRows(list, 48, 5);
            Press(window, Key.Escape, PhysicalKey.Escape);
            Assert.False(popup.IsOpen);
            Assert.Equal("De", editor.Text);
            Assert.Equal(editorSize, editor.Bounds.Size);
            box.Text = string.Empty;
            Layout(window);
            Assert.Equal(emptySize, editor.Bounds.Size);

            resources.Children.Add(compact);
            TypeQuery(sibling, window);
            AssertRows(Parts(sibling).List, 48, 5);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompactAdjacentSuggestionsCommitAtTheSharedBoundary(bool touch)
    {
        var box = DestinationBox();
        AddCompact(box);
        var window = Show(box, fluent: false);
        try
        {
            var (editor, popup, list) = Parts(box);
            foreach (var (offset, index) in new[] { (-1d, 1), (1d, 2) })
            {
                TypeQuery(box, window);
                Assert.Null(box.SelectedItem);
                AssertRows(list, 28, 8);
                var row = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(2));
                var root = TopLevel.GetTopLevel(row)!;
                var point = row.TranslatePoint(new Point(row.Bounds.Width / 2, offset), root)!.Value;
                if (touch)
                {
                    using var tap = root.TouchBegin(point);
                    Assert.True(popup.IsOpen);
                    root.TouchEnd(tap, point);
                }
                else
                {
                    root.MouseMove(point);
                    root.MouseDown(point, MouseButton.Left);
                    root.MouseUp(point, MouseButton.Left);
                }
                Layout(window);
                Assert.False(popup.IsOpen);
                Assert.Equal($"Destination {index + 1}", box.SelectedItem);
                Assert.Equal(box.SelectedItem, editor.Text);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CompactSuggestionsPreserveNativeKeyboardPreviewCancelAndCommit()
    {
        var box = DestinationBox();
        AddCompact(box);
        var window = Show(box, fluent: false);
        try
        {
            var (editor, popup, list) = Parts(box);
            TypeQuery(box, window);
            Press(window, Key.Down, PhysicalKey.ArrowDown);
            Press(window, Key.Down, PhysicalKey.ArrowDown);
            Assert.Equal("Destination 2", list.SelectedItem);
            Press(window, Key.Up, PhysicalKey.ArrowUp);
            Assert.Equal("Destination 1", editor.Text);
            Press(window, Key.Escape, PhysicalKey.Escape);
            Assert.False(popup.IsOpen);
            Assert.Equal("De", editor.Text);
            Assert.Null(box.SelectedItem);
            Assert.True(editor.IsFocused);

            Press(window, Key.Down, PhysicalKey.ArrowDown);
            Press(window, Key.Down, PhysicalKey.ArrowDown);
            Press(window, Key.Enter, PhysicalKey.Enter);
            Assert.False(popup.IsOpen);
            Assert.Equal("Destination 1", box.SelectedItem);
            Assert.Equal(box.SelectedItem, editor.Text);
            Assert.True(editor.IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CompactSuggestionsMeasureWrappedAndSupportingTextAtALargerFontInRtl()
    {
        var box = DestinationBox();
        box.FlowDirection = FlowDirection.RightToLeft;
        box.ItemTemplate = new FuncDataTemplate<string>((item, _) => new StackPanel
        {
            Children =
            {
                new TextBlock
                {
                    Text = $"{item} with a long label that needs to wrap",
                    FontSize = 24,
                    LineHeight = 30,
                    TextWrapping = TextWrapping.Wrap,
                },
                new TextBlock { Text = "Supporting details", LineHeight = 24 },
            },
        });
        var window = Show(box, fluent: false);
        try
        {
            TypeQuery(box, window);
            var (_, _, list) = Parts(box);
            var row = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(0));
            var height = row.Bounds.Height;
            Assert.True(height > 48);
            AddCompact(box);
            Layout(window);

            var surface = Assert.Single(row.GetVisualDescendants().OfType<MaterialSurface>());
            var blocks = row.GetVisualDescendants().OfType<TextBlock>().ToArray();
            Assert.Equal(FlowDirection.RightToLeft, row.FlowDirection);
            Assert.True(row.Bounds.Height > 48);
            Assert.Equal(row.Bounds.Height, surface.Bounds.Height);
            Assert.Equal(24, blocks[0].FontSize);
            Assert.True(blocks[0].Bounds.Height > blocks[0].LineHeight);
            Assert.True(blocks[1].TranslatePoint(new Point(0, blocks[1].Bounds.Height), surface)!.Value.Y <= surface.Bounds.Height);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public void LiveSafeAreaCanNarrowFlipAndSlideAnOpenList(FlowDirection direction)
    {
        var box = DestinationBox();
        box.FlowDirection = direction;
        Canvas.SetLeft(box, 12);
        Canvas.SetTop(box, 100);
        var window = Show(new Canvas { Children = { box } }, fluent: false);
        try
        {
            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(42, 20, 178, 80));
            TypeQuery(box, window);
            var (_, popup, list) = Parts(box);
            var surface = Assert.IsType<AutoCompleteSuggestionsViewport>(popup.Child);
            var anchor = new Rect(box.PhysicalOriginIn(window)!.Value, box.Bounds.Size);
            Assert.Equal(new Rect(42, anchor.Bottom, 180, 280 - anchor.Bottom), Bounds());
            Assert.Equal(new Thickness(42, 20, 178, 80), list.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(100, 18, 120, 176));
            Assert.Equal(new Rect(100, 18, 180, 82), Bounds());
            // Same client, available width, and height. Only the safety rectangle moved.
            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(60, 18, 160, 176));
            Assert.Equal(new Rect(60, 18, 180, 82), Bounds());
            box.MaxDropDownHeight = 48;
            Assert.Equal(new Rect(60, 52, 180, 48), Bounds());
            MaterialWindowInsets.SetSystemBarsOverride(window, null);
            Assert.Equal(new Rect(12, anchor.Bottom, 220, 48), Bounds());
            Assert.Equal(PlacementMode.BottomEdgeAlignedLeft, popup.Placement);
            Press(window, Key.Escape, PhysicalKey.Escape);
            Assert.False(popup.IsOpen);
            MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(20, 20, 200, 80));
            Assert.Equal(default, surface.GetValue(MaterialWindowInsets.ConsumedPaddingProperty));
            Press(window, Key.Down, PhysicalKey.ArrowDown);
            Assert.True(popup.IsOpen);
            Assert.Equal(new Rect(20, anchor.Bottom, 180, 48), Bounds());

            Rect Bounds()
            {
                Layout(window);
                return new Rect(surface.PhysicalOriginIn(window)!.Value, surface.Bounds.Size);
            }
        }
        finally { window.Close(); }
    }

    private static AutoCompleteBox DestinationBox() => new()
    {
        Width = 220,
        MaxDropDownHeight = 244,
        MinimumPrefixLength = 2,
        FilterMode = AutoCompleteFilterMode.StartsWith,
        ItemsSource = Enumerable.Range(1, 12).Select(index => $"Destination {index}").ToArray(),
    };

    private static void AddCompact(Control scope)
    {
        var resources = new MaterialResource();
        resources.Children.Add(new CompactDensityTokenSource());
        scope.Resources.MergedDictionaries.Add(resources);
    }

    private static void TypeQuery(AutoCompleteBox box, Window window)
    {
        Assert.True(Editor(box).Focus());
        Press(window, Key.A, PhysicalKey.A, RawInputModifiers.Control);
        window.KeyTextInput("De");
        Layout(window);
        Assert.True(box.IsDropDownOpen);
    }

    private static void AssertRows(ListBox list, double height, int count)
    {
        var scroll = Assert.IsType<ScrollViewer>(list.Scroll);
        var viewport = Assert.IsAssignableFrom<Control>(scroll.Presenter);
        var row = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(0));
        Assert.Equal(240, scroll.Viewport.Height);
        Assert.Equal(height, row.Bounds.Height);
        Assert.Equal(height, Assert.Single(row.GetVisualDescendants().OfType<MaterialSurface>()).Bounds.Height);
        Assert.Equal(count, viewport.GetVisualDescendants().OfType<ListBoxItem>().Count(item =>
            item.Bounds.Height > 0 && item.TranslatePoint(default, viewport) is { } origin &&
            origin.Y >= -.001 && origin.Y + item.Bounds.Height <= viewport.Bounds.Height + .001));
    }

    private static (TextBox Editor, Popup Popup, ListBox List) Parts(AutoCompleteBox box)
    {
        var popup = Assert.Single(box.GetVisualDescendants().OfType<Popup>(), x => x.Name == "PART_Popup");
        var list = Assert.Single(popup.Child!.GetVisualDescendants().OfType<ListBox>(),
            x => x.Name == "PART_SelectingItemsControl");
        return (Editor(box), popup, list);
    }

    private static TextBox Editor(AutoCompleteBox box) =>
        Assert.Single(box.GetVisualDescendants().OfType<TextBox>(), x => x.Name == "PART_TextBox");

    private static Window Show(Control content, bool fluent)
    {
        var window = new MotionTestWindow { Width = 400, Height = 360 };
        if (fluent)
            window.Styles.Add(new FluentTheme());
        else
            window.Styles.Add(new MaterialTheme());
        window.Content = content;
        window.Show();
        Layout(window);
        return window;
    }

    private static void Press(Window window, Key key, PhysicalKey physicalKey,
        RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(key, modifiers, physicalKey, null);
        window.KeyRelease(key, modifiers, physicalKey, null);
        Layout(window);
    }

    private static void Click(Control control)
    {
        var root = TopLevel.GetTopLevel(control)!;
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), root)!.Value;
        root.MouseDown(point, MouseButton.Left);
        root.MouseUp(point, MouseButton.Left);
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        using var frame = window.CaptureRenderedFrame();
    }

    private sealed class RequiredQuery(string message) : INotifyDataErrorInfo
    {
        private string _text = string.Empty;
        public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;
        public bool HasErrors => string.IsNullOrWhiteSpace(Text);

        public string Text
        {
            get => _text;
            set
            {
                _text = value;
                ErrorsChanged?.Invoke(this, new(nameof(Text)));
            }
        }

        public IEnumerable GetErrors(string? propertyName) =>
            propertyName == nameof(Text) && HasErrors ? new[] { message } : Array.Empty<string>();
    }
}
