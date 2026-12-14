/* Translated from the fixed AndroidX NestedScrollNode.kt, AppBar.kt and SearchBar.kt.
 * Copyright The Android Open Source Project. Apache License 2.0. */
using Avalonia;
using Avalonia.Layout;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Foundation.Input;

namespace Material3Expressive.Components;

public partial class AppBarScrollScope : IMaterialNestedScrollConnection
{
    /// <summary>Dispatches a custom viewport's physical pixel delta. The callback receives the
    /// remainder after ancestor pre-scroll and returns the amount its body consumed.
    /// The result includes both content and bar consumption. Positive Y moves content down.</summary>
    public Vector DispatchScroll(Vector available, Func<Vector, Vector> consumeContent)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(consumeContent);
        var scopes = this.GetVisualAncestors().OfType<AppBarScrollScope>().Prepend(this).ToArray();
        var remaining = available;
        foreach (var scope in scopes.Reverse()) scope.PreScroll(ref remaining);
        var consumed = consumeContent(remaining);
        remaining -= consumed;
        foreach (var scope in scopes) scope.PostScroll(ref consumed, ref remaining);
        return available - remaining;
    }

    private void PreScroll(ref Vector remaining)
    {
        if (TopScrollBehavior is { } top)
            remaining -= new Vector(0, top.ConsumePreScroll((float)remaining.Y));
        if (SearchScrollBehavior is { } search)
        {
            var scale = (float)LayoutHelper.GetLayoutScale(this);
            remaining -= new Vector(0, search.OnPreScroll((float)remaining.Y / scale) * scale);
        }
    }

    private void PostScroll(ref Vector consumed, ref Vector remaining)
    {
        BottomScrollBehavior?.ConsumePostScroll((float)consumed.Y);
        if (SearchScrollBehavior is { } search)
        {
            var scale = (float)LayoutHelper.GetLayoutScale(this);
            var post = new Vector(0, search.OnPostScroll((float)consumed.Y / scale, (float)remaining.Y / scale) * scale);
            consumed += post;
            remaining -= post;
        }
        if (TopScrollBehavior is { } top)
        {
            var post = new Vector(0, top.ConsumePostScroll((float)consumed.Y, (float)remaining.Y));
            consumed += post;
            remaining -= post;
        }
    }

    float IMaterialNestedScrollConnection.OnPreScroll(Orientation axis, float available, bool isUserInput)
    {
        if (axis != Orientation.Vertical) return 0;
        if (isUserInput) InterruptUiAnimations();
        var remaining = new Vector(0, available);
        PreScroll(ref remaining);
        return (float)(available - remaining.Y);
    }

    float IMaterialNestedScrollConnection.OnPostScroll(Orientation axis, float consumed, float available, bool isUserInput)
    {
        if (axis != Orientation.Vertical) return 0;
        var body = new Vector(0, consumed);
        var remaining = new Vector(0, available);
        PostScroll(ref body, ref remaining);
        return (float)(available - remaining.Y);
    }

    async Task<float> IMaterialNestedScrollConnection.OnPostFlingAsync(Orientation axis, float consumed, float available,
        CancellationToken token)
    {
        if (axis != Orientation.Vertical) return 0;
        var handled = await DispatchFlingAsync(new Vector(0, available), (_, _) => Task.FromResult(default(Vector)), token, [this]);
        return (float)handled.Y;
    }

    /// <summary>Dispatches a custom viewport's release in physical px/s. The body returns
    /// consumed velocity and may dispatch inertia deltas through DispatchScroll. Ancestors
    /// settle from the remaining velocity in inner-to-outer order.</summary>
    public async Task<Vector> DispatchFlingAsync(Vector available,
        Func<Vector, CancellationToken, Task<Vector>> consumeContent, CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        var scopes = this.GetVisualAncestors().OfType<AppBarScrollScope>().Prepend(this).ToArray();
        return await DispatchFlingAsync(available, consumeContent, cancellationToken, scopes);
    }

    private async Task<Vector> DispatchFlingAsync(Vector available, Func<Vector, CancellationToken, Task<Vector>> consumeContent,
        CancellationToken cancellationToken, AppBarScrollScope[] scopes)
    {
        ArgumentNullException.ThrowIfNull(consumeContent);
        cancellationToken.ThrowIfCancellationRequested();
        using var clock = AnimationScope.CreateAttachment(this, "App bar fling");
        using var run = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, clock.Lifetime);
        foreach (var scope in scopes)
        {
            scope.InterruptUiAnimations();
            ((IAppBarDragScope)scope).Register(run);
        }
        try
        {
            // The fixed top, bottom and search connections all consume zero in pre-fling.
            var body = await consumeContent(available, run.Token);
            var remainingY = (float)available.Y - (float)body.Y;
            var postY = 0f;
            foreach (var scope in scopes)
            {
                run.Token.ThrowIfCancellationRequested();
                if (scope.BottomScrollBehavior is { } bottom)
                    Consume((float)(await bottom.ConsumePostFlingAsync(remainingY, clock, run.Token)).Y);
                run.Token.ThrowIfCancellationRequested();
                if (scope.SearchScrollBehavior is { } search)
                {
                    var scale = (float)LayoutHelper.GetLayoutScale(scope);
                    Consume(await search.OnPostFlingAsync(remainingY / scale, run.Token) * scale);
                }
                run.Token.ThrowIfCancellationRequested();
                if (scope.TopScrollBehavior is { } top)
                    Consume((float)(await top.ConsumePostFlingAsync(remainingY, clock, run.Token)).Y);
            }
            run.Token.ThrowIfCancellationRequested();
            return new Vector(body.X, (float)body.Y + postY);

            void Consume(float velocity)
            {
                // Compose Velocity and each node's addition/subtraction are Float operations.
                remainingY -= velocity;
                postY += velocity;
            }
        }
        finally
        {
            foreach (IAppBarDragScope scope in scopes) scope.Unregister(run);
        }
    }
}
