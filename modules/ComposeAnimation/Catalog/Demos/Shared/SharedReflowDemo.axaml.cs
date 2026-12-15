using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Catalog.Framework;
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Catalog.Demos.Shared;

[Demo("shared/reflow", Title = "共享卡片 · 文本重排", Page = "共享过渡", PageOrder = 4, Order = 2, Experimental = true)]
internal partial class SharedReflowDemo : DemoControlBase
{
    public const string Body = "天色渐暗，沿河的小路上亮起一盏盏路灯。走过桥头的书店，再穿过开满橙花的巷子，就能到达旧车站。";
    public static readonly SharedBoundsTransform Flight = new()
    {
        Spec = new TweenSpec<Rect>(TimeSpan.FromMilliseconds(600), easing: new LinearEasing())
    };

    private Transition<bool>? _page;

    public SharedReflowDemo(DemoContext context) : base(context)
    {
        InitializeComponent();
        AddDiagnostic("正文宽度", () => Paragraph()?.Bounds.Width, unit: "DIP");
        AddDiagnostic("正文行数", () => Paragraph()?.TextLayout.TextLines.Count);
        AddDiagnostic("共享会话", () => Host.ActiveSessionCount);
    }

    private TextBlock? Paragraph() =>
        Host.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(block => block.Text == Body);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _page = new Transition<bool>(false, "shared/reflow");
        Host.Transition = _page;
        Compact.Source = VisibilitySource.From(_page, wide => !wide);
        Wide.Source = VisibilitySource.From(_page, wide => wide);
        var scope = Motion;
        _ = scope.Launch(token => _page.RunAsync(scope, token));
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _page?.Dispose();
        _page = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void Swap(object? sender, RoutedEventArgs e) => _page!.UpdateTarget(!_page.TargetState);

    [DemoAction("检查普通 DataTemplate 内的 TextBlock 在共享矩形飞行时重新换行。")]
    public async Task ReflowText()
    {
        await AdvanceAsync(3);
        var initial = Paragraph()!;
        var originalLines = initial.TextLayout.TextLines.Count;
        var originalWidth = initial.Bounds.Width;
        await CaptureAsync("narrow");
        Click(Toggle);
        await AssertEventuallyAsync(() => Paragraph()?.Bounds.Width >= (originalWidth + End.Width - 32) / 2,
            "正文宽度到达中间值");
        Assert(Host.IsOverlayActive, "两张卡片共享过渡层");
        var live = Paragraph()!;
        Assert(live.Bounds.Width > originalWidth && live.Bounds.Width < End.Width - 32, "正文使用当前宽度");
        Assert(live.TextLayout.TextLines.Count < originalLines, "同一段文字换行减少");
        Assert(Start.Bounds.Width == Start.Width && End.Bounds.Width == End.Width, "父级预留两个原生槽位");
        await CaptureAsync("reflow");
        await AssertEventuallyAsync(() => Wide.IsContentPresent && !Compact.IsContentPresent && !Host.IsOverlayActive,
            "宽卡片接管");
        Assert(Host.LastSessionError == null && Host.LastPreparationError == null, "过渡未报告错误");
        await CaptureAsync("wide");
    }
}
