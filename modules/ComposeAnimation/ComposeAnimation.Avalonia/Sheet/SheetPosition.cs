namespace ComposeAnimation;

// The unassigned weight belongs to the compact view. On interruption a row can
// hand off to either endpoint without first jumping to the compact path.
internal readonly record struct SheetPosition(double Open, double Row)
{
    internal static SheetPosition Rest(bool open) => new(open ? 1 : 0, 0);

    internal SheetPosition Toward(SheetPosition end, double amount)
    {
        var t = Math.Clamp(amount, 0, 1);
        return new SheetPosition(Open + (end.Open - Open) * t, Row + (end.Row - Row) * t);
    }

    // Vertical travel leads lateral motion and growth. Keep the same mixture
    // of row and compact origins while shifting the expanded weight.
    internal SheetPosition Horizontal()
    {
        var t = Math.Clamp((Open - .06) / .44, 0, 1);
        var across = Open * t * t * (3 - 2 * t);
        var row = Open < 1 ? Row * ((1 - across) / (1 - Open)) : 0;
        return new SheetPosition(across, row);
    }

    internal bool ReleaseTarget(double velocity)
    {
        // Coalesced input can leave the previous velocity at a completed drag.
        if (Open == 0 || Open == 1)
        {
            return Open == 1;
        }
        return Open + velocity * .16 >= .5;
    }

    internal SheetPosition Drag(double delta)
    {
        if (delta > 0 && Open < 1)
        {
            return Toward(Rest(true), delta / (1 - Open));
        }
        if (delta < 0 && Open > 0)
        {
            return Toward(Rest(false), -delta / Open);
        }
        return this;
    }
}
