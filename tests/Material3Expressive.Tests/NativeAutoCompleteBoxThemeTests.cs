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

    [AvaloniaFact]
    public void ExplicitThemeCanSupplyItsOwnTemplate()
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
