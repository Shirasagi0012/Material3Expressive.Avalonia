using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Catalog.Demos.Player;

public sealed record Song(string Title, string Artist, int Artwork);

public sealed partial class PlayerViewModel : ObservableObject
{
    public ReadOnlyCollection<Song> Songs { get; } =
    [
        new("暮色以南", "夏屿", 0),
        new("白帆与潮汐", "岸线来信", 1),
        new("橙花季", "方未央", 2),
        new("Lime Loop", "Odd Sunday", 3),
        new("末班车经过凌晨", "深夜电台", 4),
        new("月亮的背面", "晚安星球", 5),
        new("光的台阶", "程朔", 6),
        new("山谷回声", "寻雾", 7),
        new("琥珀色", "Lin & Noa", 8)
    ];

    [ObservableProperty]
    public partial Song Current { get; set; }

    [ObservableProperty]
    public partial bool IsPlayerOpen { get; set; }

    [ObservableProperty]
    public partial bool IsPlaying { get; set; } = true;

    public PlayerViewModel()
    {
        Current = Songs[0];
    }

    [RelayCommand]
    private void Select(Song song)
    {
        Current = song;
        IsPlaying = true;
        IsPlayerOpen = true;
    }

    [RelayCommand]
    private void Expand() => IsPlayerOpen = true;

    [RelayCommand]
    private void Collapse() => IsPlayerOpen = false;

    [RelayCommand]
    private void TogglePlayback() => IsPlaying = !IsPlaying;

    [RelayCommand]
    private void Previous() => Move(-1);

    [RelayCommand]
    private void Next() => Move(1);

    private void Move(int delta)
    {
        var index = Songs.IndexOf(Current);
        Current = Songs[(index + delta + Songs.Count) % Songs.Count];
    }
}
