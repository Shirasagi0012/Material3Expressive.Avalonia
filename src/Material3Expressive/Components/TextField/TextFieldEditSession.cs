namespace Material3Expressive.Components;

// TextBox can raise TextChanging, push its proposal through the two-way
// presenter and then move both selection endpoints in one synchronous edit.
// A state update during any of those steps supersedes the whole proposal.
internal sealed class TextFieldEditSession(Action applyState)
{
    private int _depth;
    internal bool IsEditing => _depth != 0;
    internal bool StatePending { get; private set; }
    internal int Revision { get; private set; }

    internal void InvalidateInput() => Revision++;

    internal void StateChanged()
    {
        InvalidateInput();
        StatePending = true;
        if (!IsEditing) ApplyPending();
    }

    private void ApplyPending()
    {
        while (StatePending)
        {
            StatePending = false;
            _depth++;
            try { applyState(); }
            finally { _depth--; }
        }
    }

    internal Edit Begin()
    {
        _depth++;
        return new(this, Revision);
    }

    internal readonly struct Edit(TextFieldEditSession session, int revision) : IDisposable
    {
        internal bool IsCurrent => revision == session.Revision;

        public void Dispose()
        {
            if (--session._depth == 0 && session.StatePending) session.ApplyPending();
        }
    }
}
