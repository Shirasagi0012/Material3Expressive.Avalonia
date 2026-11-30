namespace ControlCatalog.Pages.Scaffolds;

internal static class SandboxAnimation
{
    public static async Task AllowInterruption(this Task animation)
    {
        try
        {
            await animation;
        }
        catch (OperationCanceledException) when (animation.IsCanceled)
        {
            // Another gesture, a resize, or closing the window can end a transition early.
        }
    }
}
