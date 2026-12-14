# Sheet

Connect a compact view to an expanded view in the same window. The view model exposes a Boolean and the selected data. The controls stay in the original tree. The sheet takes care of drag capture, release velocity, interruption and the transfer of focus.

[Initialize the window](../README.md#set-up-the-window) once. The [music player](../../../Catalog/Demos/Player/MusicPlayerView.axaml) and [view model](../../../Catalog/Demos/Player/PlayerViewModel.cs) show a complete application of the pattern.

## Connect two views

Put the expanded view above the compact one in a common layout. Give the host a stable height so that opening the sheet does not move the compact view. The example uses a `Grid` with a bottom row for the bar. Declare `xmlns:ca="https://github.com/Shirasagi0012/ComposeAnimation"` on the view. With compiled bindings, declare the namespace of your view model as `local` and set `x:DataType="local:PlayerViewModel"` on the host.

```xml
<Grid RowDefinitions="*,Auto">
    <ItemsControl x:Name="Tracks" ItemsSource="{Binding Songs}" />
    <Button x:Name="Bar" Grid.Row="1" HorizontalAlignment="Stretch"
            Command="{Binding ExpandCommand}">
        <TextBlock ca:Sheet.Part="title" Text="{Binding Current.Title}" />
    </Button>
    <Grid Grid.RowSpan="2" RowDefinitions="*,Auto" Background="#17191E"
          ca:Sheet.From="{Binding #Bar}"
          ca:Sheet.Backdrop="{Binding #Tracks}"
          ca:Sheet.IsOpen="{Binding IsPlayerOpen}">
        <TextBlock ca:Sheet.Part="title" Text="{Binding Current.Title}"
                   FontSize="32" Foreground="White" VerticalAlignment="Center" />
        <Button Grid.Row="1" Content="Close" Command="{Binding CollapseCommand}" />
    </Grid>
</Grid>
```

Use `Sheet.IsOpen` in place of the expanded view's `IsVisible` binding. Leave the compact view mounted. The sheet hides and disables the covered controls at rest and restores the application's property values when the view disconnects. The optional `Backdrop` identifies the content behind the sheet. Omit it if the background should stay independent.

The following members of a partial `PlayerViewModel : ObservableObject` use the CommunityToolkit.Mvvm source generators to control expansion. The view model does not need references to controls, animation progress or pointer handlers.

```csharp
[ObservableProperty]
public partial bool IsPlayerOpen { get; set; }

[RelayCommand]
private void Expand() => IsPlayerOpen = true;

[RelayCommand]
private void Collapse() => IsPlayerOpen = false;
```

`Sheet.IsOpen` binds two ways by default. Dragging updates only the presentation until release. A reversal starts from what is currently visible. Capture loss returns to the committed state. Clearing the attached value, or assigning `null` in C#, removes the behavior.

## Open from a list row

Give each row a normal `Button` command and mark the same parts in its template. Each row has its own set of names. In the example above, add this template inside `Tracks`. Declare `local` for the namespace containing `PlayerViewModel` and `Song`.

```xml
<ItemsControl.ItemTemplate>
    <DataTemplate x:DataType="local:Song" x:CompileBindings="True">
        <Button Command="{Binding $parent[ItemsControl].((local:PlayerViewModel)DataContext).SelectCommand}"
                CommandParameter="{Binding}">
            <TextBlock ca:Sheet.Part="title" Text="{Binding Title}" />
        </Button>
    </DataTemplate>
</ItemsControl.ItemTemplate>
```

In the command, set the current item before opening. For a synchronous button command in the backdrop the sheet reads the clicked row's geometry once. A part missing from the row, such as a playback button, starts in the compact view. Closing always returns to the compact view.

```csharp
[RelayCommand]
private void Select(Song song)
{
    Current = song;
    IsPlayerOpen = true;
}
```

An asynchronous command can simply set `IsPlayerOpen` on completion and open from the bar. When the original source still exists and the view needs a specific origin, call `Sheet.OpenFrom(expandedView, sourceControl)` on the UI thread. This opens once from the supplied source and keeps the binding. A source that has left the window falls back to the bar.

## Keep the gesture predictable

- Use one nonempty, case-sensitive `Sheet.Part` name per region. Pair a compact control with a descendant of the expanded view. The compact control itself can be the thumbnail. Missing or duplicate pairs follow ordinary sheet movement.
- Match separate, non-overlapping parts. A square cover, two single-line labels and a playback button work well. The expanded controls translate and scale uniformly. Text uses the ratio of font sizes. Keep matching shapes, aspect ratios and text wrapping compatible.
- Leave the sheet's own transform and the paired parts' transforms available during movement. Put independent transforms inside a part. Clips on ancestors still apply. Use [SharedTransition](shared-transition.md) for a separate overlay or when an outgoing page must be retained.
- Put `ca:Sheet.IsDragEnabled="False"` on a scrollable subtree or slider to leave its gestures alone. This property inherits. For a handle-only drag, set it to false on the region and true on the handle.
- Keep the expanded view, the compact view and any backdrop under a shared visual ancestor. Neither endpoint may contain the other. A view waiting for its peer still follows the bound destination. If the endpoints separate, the presentation is released.

A sheet is a vertical, two-endpoint interaction. It has no window-wide navigation stack, virtualized item identity or modal focus trap.
