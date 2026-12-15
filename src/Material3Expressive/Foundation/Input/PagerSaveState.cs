namespace Material3Expressive.Foundation.Input;

/// <summary>Latest valid pager position. Retain one instance per logical pager on the UI thread
/// or serialize it when saving the page. Empty layouts preserve the last known position.
/// No data items, controls, focus, input or animation state are retained.</summary>
public sealed class PagerSaveState
{
    public PagerSaveState() { }

    [System.Text.Json.Serialization.JsonConstructor]
    public PagerSaveState(int page, float offsetFraction, int pageCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageCount);
        ArgumentOutOfRangeException.ThrowIfNegative(page);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(page, Math.Max(1, pageCount));
        if (!float.IsFinite(offsetFraction) || offsetFraction is < -.5f or > .5f ||
            pageCount == 0 && offsetFraction != 0)
            throw new ArgumentOutOfRangeException(nameof(offsetFraction));
        Save(page, offsetFraction, pageCount);
    }

    public int Page { get; private set; }
    public float OffsetFraction { get; private set; }
    /// <summary>Zero for an empty snapshot. A cyclic field stores its virtual page count.</summary>
    public int PageCount { get; private set; }

    internal void Save(int page, float fraction, int count)
    {
        Page = page;
        OffsetFraction = Math.Clamp(fraction, -.5f, .5f);
        PageCount = count;
    }
}
