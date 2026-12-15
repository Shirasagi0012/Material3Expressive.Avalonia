using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Catalog.Framework;
using ComposeAnimation;

namespace Catalog.Demos.Player;

[Demo("sheet/music", Title = "连续手势 · 潮声", Page = "共享过渡", PageOrder = 4, Order = 0)]
internal partial class MusicSheetDemo : DemoControlBase
{
    private readonly PlayerViewModel _player = new();

    public MusicSheetDemo(DemoContext context) : base(context)
    {
        InitializeComponent();
        DataContext = _player;
        AddDiagnostic("歌曲", () => _player.Current.Title);
        AddDiagnostic("播放中", () => _player.IsPlaying);
        AddDiagnostic("播放器顶边", () => Phone.Player.IsVisible ? Origin(Phone.Player).Y : Phone.Bar.Bounds.Top,
            () => _player.IsPlayerOpen ? 0 : Phone.Bar.Bounds.Top, "DIP");
    }

    private Point Origin(Control part) => part.TranslatePoint(default, Phone)!.Value;

    private Dictionary<string, Point> PartOrigins(Control owner) =>
        owner.GetVisualDescendants().OfType<Control>()
            .Where(part => Sheet.GetPart(part) != null)
            .ToDictionary(part => Sheet.GetPart(part)!, Origin);

    private void CheckContinuity(Dictionary<string, Point> before)
    {
        var after = PartOrigins(Phone.Player);
        foreach (var (key, point) in before)
        {
            Assert(((Vector)(after[key] - point)).Length < 1, $"{key} 在切换时保持位置连续");
        }
    }

    [DemoAction("点歌后反向收起，再从播放条打开。检查封面起点、播放状态与落点。")]
    public async Task LaunchAndReverse()
    {
        await AdvanceAsync(2);
        await CaptureAsync("library");
        var row = Phone.Songs.ContainerFromIndex(2)!.GetVisualDescendants().OfType<Button>().Single();
        var start = PartOrigins(row);
        Assert(start.Count == 3, "歌曲行包含封面、歌名和歌手");

        // Raising a routed Click directly does not run Button's command.
        Click(row);
        row.Command!.Execute(row.CommandParameter);
        UpdateLayout();
        CheckContinuity(start);
        await AssertEventuallyAsync(() => Origin(Phone.Player).Y < Phone.Bar.Bounds.Top * .75, "播放器开始展开");
        Assert(Origin(Phone.Player).Y > 0, "尚未到达展开终点");
        await CaptureAsync("flight");

        var current = PartOrigins(Phone.Player);
        _player.CollapseCommand.Execute(null);
        UpdateLayout();
        CheckContinuity(current);
        await AssertEventuallyAsync(() => !Phone.Player.IsVisible && Phone.Bar.Opacity == 1, "播放条恢复");
        Assert(_player.Current == _player.Songs[2], "播放条保留选中的歌曲");
        await CaptureAsync("compact");

        _player.TogglePlaybackCommand.Execute(null);
        var paused = PartOrigins(Phone.Bar);
        Assert(paused.Count == 4, "播放条还包含播放按钮");
        _player.ExpandCommand.Execute(null);
        UpdateLayout();
        CheckContinuity(paused);
        await AssertEventuallyAsync(() => !Phone.Bar.IsEnabled && Math.Abs(Origin(Phone.Player).Y) < 1, "播放器接管交互");
        Assert(!_player.IsPlaying && _player.IsPlayerOpen, "展开后保持暂停");
        await CaptureAsync("player");
    }
}
