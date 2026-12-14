using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Controls.Primitives;
using Avalonia.Dialogs;
using Avalonia.Dialogs.Internal;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Baseline;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using SkiaSharp;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class ManagedFileChooserThemeTests
{
    [Fact]
    public Task OpenPicker_NavigatesAndReturnsMultipleFilteredFiles() => Run(async (owner, folder) =>
    {
        var child = Directory.CreateDirectory(Path.Combine(folder, "child")).FullName;
        File.WriteAllText(Path.Combine(child, "first.txt"), "first");
        File.WriteAllText(Path.Combine(child, "second.txt"), "second");
        File.WriteAllText(Path.Combine(child, "other.log"), "log");
        if (OperatingSystem.IsWindows())
        {
            var hidden = Path.Combine(child, "hidden.txt");
            File.WriteAllText(hidden, "hidden");
            File.SetAttributes(hidden, FileAttributes.Hidden);
        }
        else
        {
            File.WriteAllText(Path.Combine(child, ".hidden.txt"), "hidden");
        }

        var provider = owner.StorageProvider;
        var result = provider.OpenFilePickerWithResultAsync(new FilePickerOpenOptions
        {
            SuggestedStartLocation = await provider.TryGetFolderFromPathAsync(folder),
            FileTypeFilter = [new FilePickerFileType("Text") { Patterns = ["*.txt"] }, FilePickerFileTypes.All],
            AllowMultiple = true,
        });
        var (picker, chooser) = CurrentPicker(owner, result);
        var quickLinks = Part<ListBox>(chooser, "PART_QuickLinks");
        var files = Part<ListBox>(chooser, "PART_Files");
        var location = Part<TextBox>(chooser, "Location");
        var filter = Part<ComboBox>(chooser, "Filters");
        var ok = Part<Button>(chooser, "Ok");
        Assert.Null(chooser.Theme);
        Assert.False(ok.IsEffectivelyEnabled);
        Assert.Contains("Fixture volume", Names(quickLinks));
        Assert.Equal(SelectionMode.Multiple, files.SelectionMode);
        Assert.Equal(["child"], Names(files));

        Click(picker, Row(files, "child"), count: 2);
        Assert.Equal(child, location.Text);
        Assert.Equal(["first.txt", "second.txt"], Names(files));
        Click(picker, Part<CheckBox>(chooser, "ShowHiddenFiles"));
        Assert.Contains(Names(files), name => name.EndsWith("hidden.txt", StringComparison.Ordinal));
        Click(picker, Part<CheckBox>(chooser, "ShowHiddenFiles"));

        Click(picker, filter);
        Assert.True(filter.IsDropDownOpen);
        Press(picker, Key.Down, PhysicalKey.ArrowDown);
        var popup = Part<Popup>(filter, "PART_Popup");
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        popup.Closed += (_, _) => closed.SetResult();
        Press(picker, Key.Enter, PhysicalKey.Enter);
        Assert.Equal("All", filter.SelectedItem?.ToString());
        Assert.Contains("other.log", Names(files));

        // The dismiss overlay still intercepts clicks during the filter's exit animation.
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
        Click(picker, Row(quickLinks, "Fixture volume"));
        Assert.Equal(folder, location.Text);
        Click(picker, location);
        Press(picker, Key.A, PhysicalKey.A, CommandModifier(picker));
        picker.KeyTextInput(child);
        Press(picker, Key.Enter, PhysicalKey.Enter);
        Assert.Equal(child, location.Text);
        Assert.Contains("other.log", Names(files));

        Click(picker, Row(files, "first.txt"));
        Click(picker, Row(files, "second.txt"), modifiers: CommandModifier(picker));
        Assert.Equal(2, files.SelectedItems!.Count);
        Assert.True(ok.IsEffectivelyEnabled);
        Click(picker, ok);
        var opened = await result.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(new[] { Path.Combine(child, "first.txt"), Path.Combine(child, "second.txt") },
            opened.Files.Select(file => file.TryGetLocalPath()).Order());
        Assert.Equal(FilePickerFileTypes.All, opened.SelectedFileType);
    });

    [Fact]
    public Task FolderPicker_ReturnsCurrentDirectoryAndCancelReturnsNothing() => Run(async (owner, folder) =>
    {
        var child = Directory.CreateDirectory(Path.Combine(folder, "child")).FullName;
        File.WriteAllText(Path.Combine(folder, "file.txt"), "text");

        var provider = owner.StorageProvider;
        var options = new FolderPickerOpenOptions
        {
            SuggestedStartLocation = await provider.TryGetFolderFromPathAsync(folder),
        };
        var result = provider.OpenFolderPickerAsync(options);
        var (picker, chooser) = CurrentPicker(owner, result);
        var files = Part<ListBox>(chooser, "PART_Files");
        Assert.False(Part<TextBox>(chooser, "FileName").IsVisible);
        Assert.False(Part<ComboBox>(chooser, "Filters").IsVisible);
        Assert.Equal(["child"], Names(files));
        var density = new MaterialResource();
        chooser.Resources.MergedDictionaries.Add(density);
        var headers = Part<Grid>(chooser, "FileHeaders");
        Assert.Equal(new Thickness(16, 0, 16, 4), headers.Margin);
        density.Children.Add(new CompactDensityTokenSource());
        Layout(picker);
        var row = Row(files, "child");
        Assert.Equal(32, row.Bounds.Height);
        Assert.Equal(new Thickness(8, 0, 8, 4), headers.Margin);
        Assert.Equal(headers.TranslatePoint(default, picker)!.Value.X,
            row.Presenter!.Child!.TranslatePoint(default, picker)!.Value.X);
        density.Children.Clear();
        Layout(picker);
        Assert.Equal(new Thickness(16, 0, 16, 4), headers.Margin);
        Click(picker, Row(files, "child"), count: 2);
        Click(picker, Part<Button>(chooser, "Ok"));
        var chosen = Assert.Single(await result.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.Equal(child, chosen.TryGetLocalPath());

        var cancelled = provider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            SuggestedStartLocation = options.SuggestedStartLocation,
        });
        (picker, chooser) = CurrentPicker(owner, cancelled);
        Click(picker, Part<Button>(chooser, "Cancel"));
        Assert.Empty(await cancelled.WaitAsync(TimeSpan.FromSeconds(3)));
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SavePicker_PreselectsAndScrollsThenCancelsAndConfirmsOverwrite(bool dark) => Run(async (owner, folder) =>
    {
        var variant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        Application.Current!.RequestedThemeVariant = variant;
        Application.Current.Resources["StringManagedFileChooserOverwritePromptFileAlreadyExistsText"] =
            "Replace the file “{0}”?";
        Application.Current.Resources["StringManagedFileChooserOkText"] = "Save";
        var bytes = new byte[] { 3, 37, 215, 42 };
        var existing = Path.Combine(folder, "existing.txt");
        File.WriteAllBytes(existing, bytes);
        for (var index = 0; index < 40; index++)
            File.WriteAllText(Path.Combine(folder, $"entry-{index:D2}.txt"), "fixture");

        var provider = owner.StorageProvider;
        var result = provider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedStartLocation = await provider.TryGetFolderFromPathAsync(folder),
            SuggestedFileName = "existing.txt",
            DefaultExtension = "txt",
        });
        var (picker, chooser) = CurrentPicker(owner, result);
        var files = Part<ListBox>(chooser, "PART_Files");
        var fileName = Part<TextBox>(chooser, "FileName");
        var ok = Part<Button>(chooser, "Ok");
        Assert.Equal("Save", ok.Content);
        Assert.Equal("existing.txt", Assert.IsType<ManagedFileChooserItemViewModel>(files.SelectedItem).DisplayName);
        var indexOfExisting = files.SelectedIndex;
        Assert.True(indexOfExisting > 30);
        var scroll = Assert.IsType<ScrollViewer>(files.Scroll);
        // Avalonia 12.1.5 also requests a scroll to the preceding row after 100 ms.
        await Task.Delay(200, TestContext.Current.CancellationToken);
        Layout(picker);
        Assert.True(scroll.Offset.Y > 0 && RowIsInViewport(),
            $"Selected row {indexOfExisting} at offset {scroll.Offset}, viewport {scroll.Viewport}. "
            + $"Row bounds: {files.ContainerFromIndex(indexOfExisting)?.Bounds}.");
        var quickLinks = Part<ListBox>(chooser, "PART_QuickLinks");
        AssertMaterialFrame(picker, quickLinks, variant, MaterialTokens.Sys.Color.SurfaceContainerLow,
            new Point(10, quickLinks.Bounds.Height - 10));

        EnterFileName();
        Click(picker, ok);
        var prompt = CheckPrompt();
        var confirm = Part<Button>(prompt, "Confirm");
        var cancel = Part<Button>(prompt, "Cancel");
        Assert.True(confirm.IsDefault);
        Assert.True(cancel.IsCancel);
        Assert.Same(confirm, picker.FocusManager!.GetFocusedElement());
        Press(picker, Key.Tab, PhysicalKey.Tab);
        Assert.Same(cancel, picker.FocusManager.GetFocusedElement());
        Press(picker, Key.Escape, PhysicalKey.Escape);
        Assert.False(prompt.IsAttachedToVisualTree());
        Assert.True(picker.IsVisible);
        Assert.False(result.IsCompleted);
        Assert.Equal(bytes, File.ReadAllBytes(existing));

        bool RowIsInViewport() =>
            files.ContainerFromIndex(indexOfExisting) is ListBoxItem { IsSelected: true } row
            && row.TranslatePoint(default, scroll) is { } point
            && point.Y >= -1 && point.Y + row.Bounds.Height <= scroll.Viewport.Height + 1;

        EnterFileName();
        Click(picker, ok);
        prompt = CheckPrompt();
        Assert.Same(Part<Button>(prompt, "Confirm"), picker.FocusManager.GetFocusedElement());
        Press(picker, Key.Enter, PhysicalKey.Enter);
        var saved = await result.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(existing, saved!.TryGetLocalPath());
        Assert.Equal(bytes, File.ReadAllBytes(existing));

        void EnterFileName()
        {
            Click(picker, fileName);
            Assert.True(fileName.IsFocused);
            Press(picker, Key.A, PhysicalKey.A, CommandModifier(picker));
            picker.KeyTextInput("existing");
            Assert.Equal("existing", fileName.Text);
        }

        ManagedFileChooserOverwritePrompt CheckPrompt()
        {
            var overwrite = Assert.Single(picker.GetVisualDescendants().OfType<ManagedFileChooserOverwritePrompt>());
            Assert.Null(overwrite.Theme);
            var popup = Assert.IsType<FlyoutPresenter>(overwrite.FindAncestorOfType<FlyoutPresenter>());
            var center = popup.TranslatePoint(new Point(popup.Bounds.Width / 2, popup.Bounds.Height / 2), picker)!.Value;
            Assert.InRange(Math.Abs(center.X - picker.Bounds.Width / 2), 0, 2);
            Assert.InRange(Math.Abs(center.Y - picker.Bounds.Height / 2), 0, 2);
            var message = Part<TextBlock>(overwrite, "Message");
            Assert.Equal("Replace the file “existing.txt”?", message.Text);
            var background = AssertMaterialFrame(picker, overwrite, variant, MaterialTokens.Sys.Color.SurfaceContainerHigh, new Point(4, 4));
            using var frame = Capture(picker);
            var start = message.TranslatePoint(default, picker)!.Value;
            var hasGlyphs = Enumerable.Range((int)start.Y, (int)message.Bounds.Height)
                .Any(y => Enumerable.Range((int)start.X, (int)message.Bounds.Width)
                    .Any(x => frame.GetPixel(x, y) != background));
            Assert.True(hasGlyphs, "The overwrite message must render visible glyphs.");
            return overwrite;
        }
    });

    private static async Task Run(Func<Window, string, Task> test)
    {
        var folder = Directory.CreateTempSubdirectory("m3-managed-picker-");
        try
        {
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ManagedPickerAppBuilder));
            await session.Dispatch(async () =>
            {
                using var fixture = AvaloniaLocator.EnterScope();
                AvaloniaLocator.CurrentMutable.Bind<IMountedVolumeInfoProvider>()
                    .ToConstant(new FixtureVolume(folder.FullName));
                var app = Application.Current!;
                app.Styles.Add(new MaterialTheme());
                Assert.IsType<MaterialTheme>(Assert.Single(app.Styles));
                var owner = new Window { Width = 800, Height = 560 };
                owner.Show();
                try
                {
                    Assert.Equal("ManagedStorageProvider", owner.StorageProvider.GetType().Name);
                    await test(owner, folder.FullName);
                    return true;
                }
                finally
                {
                    owner.Close();
                }
            }, TestContext.Current.CancellationToken);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    public static class ManagedPickerAppBuilder
    {
        public static AppBuilder BuildAvaloniaApp()
        {
            if (OperatingSystem.IsLinux() || OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
                return HeadlessTestAppBuilder.BuildAvaloniaApp().UseManagedSystemDialogs();
            throw new PlatformNotSupportedException();
        }
    }

    private sealed class FixtureVolume(string path) : IMountedVolumeInfoProvider
    {
        public IDisposable Listen(ObservableCollection<MountedVolumeInfo> mountedDrives)
        {
            var volume = new MountedVolumeInfo { VolumePath = path, VolumeLabel = "Fixture volume" };
            mountedDrives.Add(volume);
            return new VolumeRegistration(mountedDrives, volume);
        }

        private sealed class VolumeRegistration(ObservableCollection<MountedVolumeInfo> drives, MountedVolumeInfo volume)
            : IDisposable
        {
            public void Dispose() => drives.Remove(volume);
        }
    }

    private static (Window Picker, ManagedFileChooser Chooser) CurrentPicker(Window owner, Task result)
    {
        Assert.False(result.IsCompleted, result.Exception?.ToString());
        var picker = Assert.Single(owner.OwnedWindows);
        Assert.Same(owner, picker.Owner);
        Assert.True(picker.IsVisible);
        Layout(picker);
        return (picker, Assert.IsType<ManagedFileChooser>(picker.Content));
    }

    private static T Part<T>(Control owner, string name) where T : Control =>
        Assert.Single(owner.GetVisualDescendants().OfType<T>(), part => part.Name == name && part.TemplatedParent == owner);

    private static string[] Names(ListBox list) =>
        list.Items.Cast<ManagedFileChooserItemViewModel>().Select(item => item.DisplayName!).ToArray();

    private static ListBoxItem Row(ListBox list, string name) =>
        Assert.IsType<ListBoxItem>(list.ContainerFromIndex(Array.IndexOf(Names(list), name)));

    private static RawInputModifiers CommandModifier(Window window) =>
        (RawInputModifiers)window.GetPlatformSettings()!.HotkeyConfiguration.CommandModifiers;

    private static void Click(Window window, Control control, int count = 1, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseMove(point, modifiers);
        for (var click = 0; click < count; click++)
        {
            window.MouseDown(point, MouseButton.Left, modifiers);
            window.MouseUp(point, MouseButton.Left, modifiers);
        }
        Layout(window);
    }

    private static void Press(Window window, Key key, PhysicalKey physicalKey, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(key, modifiers, physicalKey, null);
        if (window.IsVisible)
        {
            window.KeyRelease(key, modifiers, physicalKey, null);
            Layout(window);
        }
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static SKColor AssertMaterialFrame(Window window, Control control, ThemeVariant variant,
        MaterialTokenKey<Color> token, Point point)
    {
        Assert.Equal(variant, control.ActualThemeVariant);
        Assert.True(new ColorScheme().TryGetToken(token, variant, out var value));
        var color = Assert.IsType<Color>(value);
        using var frame = Capture(window);
        var pixel = control.TranslatePoint(point, window)!.Value;
        var actual = frame.GetPixel((int)pixel.X, (int)pixel.Y);
        Assert.Equal(new SKColor(color.R, color.G, color.B, color.A), actual);
        return actual;
    }

    private static SKBitmap Capture(Window window)
    {
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }
}
