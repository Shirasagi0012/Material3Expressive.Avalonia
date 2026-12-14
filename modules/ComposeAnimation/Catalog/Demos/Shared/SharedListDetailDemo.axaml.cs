using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.VisualTree;
using Catalog.Framework;
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Catalog.Demos.Shared;

/// <summary>列表和详情共用同一个条目及共享键。</summary>
public sealed record SharedCardItem(string Id, string Title, Color Color)
{
    public IBrush Brush { get; } = new ImmutableSolidColorBrush(Color);
    public string Description { get; } =
        $"#{Color.R:X2}{Color.G:X2}{Color.B:X2}";
}

/// <summary>
/// 移植自 Scratchpad/SharedTransitionDemo 的列表 → 详情共享元素过渡（ScaleToBounds 简化版）。
/// 与原 demo 的关键差异：调用方持有的 Transition&lt;bool&gt; 在基类 Motion 作用域中运行
/// （自动化模式 = ProbeFrameSource，交互模式 = 环境帧源），因此运行推迟到附加可视树之后。
/// </summary>
[Demo("shared/list-detail", Title = "卡片展开", Page = "共享过渡", PageOrder = 4, Order = 0, Experimental = true)]
internal partial class SharedListDetailDemo : DemoControlBase
{
    /// <summary>边界动画：弹性矩形。默认本就是 SpringSpec&lt;Rect&gt;，这里显式给出稍慢的参数便于观察飞行。</summary>
    public static readonly SharedBoundsTransform CardMotion = new()
    {
        Spec = new SpringSpec<Rect>(dampingRatio: 0.9, stiffness: 300)
    };

    /// <summary>内容交接：两侧内容布局不同（列表卡片 ↔ 详情头图），用短补间交叉淡入淡出。</summary>
    public static readonly IFiniteAnimationSpec<double> ContentCrossfade =
        new TweenSpec<double>(TimeSpan.FromMilliseconds(240), easing: new CubicEaseInOut());

    private static readonly IFiniteAnimationSpec<double> PageFade =
        new TweenSpec<double>(TimeSpan.FromMilliseconds(120), easing: new CubicEaseInOut());

    /// <summary>页面进出过渡：只作用于共享卡片之外的页面内容。</summary>
    public static readonly EnterTransition PageEnter = new FadeIn { Spec = PageFade };
    public static readonly ExitTransition PageExit = new FadeOut { Spec = PageFade };

    public static IReadOnlyList<SharedCardItem> Items { get; } =
    [
        Item("lake", "Lake", 70, 130, 180),
        Item("grove", "Grove", 46, 139, 87),
        Item("dusk", "Dusk", 178, 87, 80),
        Item("coral", "Coral", 205, 92, 92),
        Item("sand", "Sand", 194, 163, 107),
        Item("mist", "Mist", 122, 158, 159)
    ];

    private Transition<bool>? _page;

    public SharedListDetailDemo(DemoContext context) : base(context)
    {
        InitializeComponent();
        AddDiagnostic("共享会话", () => Host.ActiveSessionCount, () => 0);
        AddHandler(InputElement.PointerPressedEvent, OnCardPointerPressed);
    }

    private bool IsTransitioning =>
        _page is { IsRunning: true } || Host.IsPreparing || Host.IsOverlayActive;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_page is not null) return;
        // 时钟接线：自动化模式 Clock 为 ProbeFrameSource；交互模式为懒创建的环境时钟，需附加后才能访问。
        _page = new Transition<bool>(true, "shared/list-detail");
        BackButton.IsEnabled = false;
        Host.Transition = _page;
        ListPage.Source = VisibilitySource.From(_page, list => list);
        DetailsPage.Source = VisibilitySource.From(_page, list => !list);
        var motion = Motion;
        _ = motion.Launch(ct => _page.RunAsync(motion, ct));
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _page?.Dispose(); // Dispose 会同时取消 RunAsync 帧循环并级联释放子 transition
        _page = null;
    }

    private void OnCardPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // 交互模式下的真实点击路径；自动化动作直接调用 Open（导航方法）。
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || e.Source is not Control source) return;
        // 卡片内的图形和文字都由同一个条目模板生成。
        var shared = source as SharedTransitionContent
            ?? source.GetVisualAncestors().OfType<SharedTransitionContent>().FirstOrDefault();
        if (shared?.DataContext is SharedCardItem item)
            Open(item);
    }

    private void BackButton_OnClick(object? sender, RoutedEventArgs e) => Back();

    private void Open(SharedCardItem item)
    {
        if (_page is not { TargetState: true } || IsTransitioning) return;
        Navigate(item);
    }

    private void Back()
    {
        // 打开飞行中返回同样支持：当前会话原地反转。
        if (_page is not { TargetState: false }) return;
        Navigate(null);
    }

    private void Navigate(SharedCardItem? item)
    {
        if (_page is null) return;
        // 换 key（详情端点切到选中卡片）与页面翻转必须落在同一个准备生成里，
        // 否则会被拆成两次准备，两个方向都匹配不到对端。
        using (Host.BeginUpdate())
        {
            // 返程时保留数据与键，直到共享会话把表面交还给列表卡片。
            if (item is not null) DetailsCard.DataContext = item;
            _page.UpdateTarget(item is null);
        }
        BackButton.IsEnabled = !_page.TargetState;
    }

    [DemoAction("打开 dusk 卡片再返回：验证共享元素飞行、页面交接与回程配对（实验性功能）")]
    public async Task OpenAndClose()
    {
        await WaitForSettledAsync("初始");
        await CaptureAsync("initial");
        Assert(ListPage.IsContentPresent, "初始应显示列表页");
        AssertListRegistrations("初始");
        AssertNoErrors("初始");

        // 直接调用导航方法（与界面点击同一条路径）；真实指针点击走 OnCardPointerPressed。
        var card = Items.Single(item => item.Id == "dusk");
        Open(card);

        await AdvanceAsync(2);
        Assert(Host.IsPreparing || Host.IsOverlayActive || Host.ActiveSessionCount > 0,
            "打开后应进入共享准备或飞行" +
            $"（IsPreparing={Host.IsPreparing}, IsOverlayActive={Host.IsOverlayActive}, Sessions={Host.ActiveSessionCount}, " +
            $"page={_page?.CurrentState}->{_page?.TargetState}, detailKey={DetailsCard.Key}, " +
            $"participants={Host.LastPreparationParticipants}, endpoints=[{Host.EndpointStates}], " +
            $"diag=[{string.Join(";", Host.Diagnostics)}]）");

        await AdvanceAsync(8);
        await CaptureAsync("flight");
        Assert(Host.IsOverlayActive, "去程飞行中覆盖层应处于活动状态");
        Assert(Host.ActiveSessionCount == 1, $"去程飞行中应恰好一个共享会话（当前 {Host.ActiveSessionCount}）");

        await WaitForSettledAsync("去程");
        await CaptureAsync("detail");
        Assert(DetailsPage.IsContentPresent && DetailsPage.IsIdle, "去程收敛后详情页应完全呈现");
        Assert(!ListPage.IsContentPresent, "去程收敛后列表页内容应已卸载");
        Assert(Equals(DetailsCard.Key, card.Id) && ReferenceEquals(DetailsCard.DataContext, card),
            "详情应使用选中条目和同一共享键");
        AssertNoErrors("去程收敛后");

        Click(BackButton);
        await AdvanceAsync(6);
        await CaptureAsync("return-flight");
        Assert(Host.IsOverlayActive, $"回程飞行中覆盖层应处于活动状态，准备={Host.IsPreparing}，" +
            $"参与方=[{Host.LastPreparationParticipants}]，端点=[{Host.EndpointStates}]，" +
            $"诊断=[{string.Join("，", Host.Diagnostics)}]，错误={Host.LastPreparationError}");

        await WaitForSettledAsync("回程");
        await CaptureAsync("list");
        Assert(ListPage.IsContentPresent && ListPage.IsIdle, "回程收敛后列表页应完全呈现");
        Assert(!DetailsPage.IsContentPresent, "回程收敛后详情页内容应已卸载");
        AssertListRegistrations("回程收敛后");
        AssertNoErrors("回程收敛后");
    }

    private void AssertListRegistrations(string phase)
    {
        var cards = ListPage.GetVisualDescendants().OfType<SharedBounds>().ToArray();
        Assert(Host.RegisteredEndpointCount == Items.Count,
            $"{phase}应恰好注册 {Items.Count} 个列表端点，实际为 {Host.RegisteredEndpointCount}，" +
            $"可见卡片 {cards.Length}，[{Host.EndpointStates}]，诊断 [{string.Join("，", Host.Diagnostics)}]");
        Assert(cards.Select(card => card.Key).SequenceEqual(Items.Select(item => item.Id)) &&
               cards.Select(card => card.DataContext).SequenceEqual(Items),
            $"{phase}卡片共享键和数据应与列表逐项一致");
    }

    private bool IsSettled =>
        _page is { IsRunning: false } && !Host.IsPreparing && !Host.IsOverlayActive &&
        Host.ActiveSessionCount == 0 && ListPage.IsIdle && DetailsPage.IsIdle;

    private async Task WaitForSettledAsync(string phase)
    {
        for (var i = 0; i < 900 && !IsSettled; i++)
            await AdvanceAsync(1);
        Assert(IsSettled,
            $"{phase}应在限定帧数内收敛（IsRunning={_page?.IsRunning}, IsPreparing={Host.IsPreparing}, " +
            $"IsOverlayActive={Host.IsOverlayActive}, Sessions={Host.ActiveSessionCount}, {Host.EndpointStates}）");
    }

    private void AssertNoErrors(string phase)
    {
        Assert(Host.LastPreparationError is null, $"{phase}：LastPreparationError 应为 null（{Host.LastPreparationError}）");
        Assert(Host.LastSessionError is null, $"{phase}：LastSessionError 应为 null（{Host.LastSessionError}）");
    }

    private static SharedCardItem Item(string id, string title, byte r, byte g, byte b)
        => new(id, title, Color.FromRgb(r, g, b));
}
