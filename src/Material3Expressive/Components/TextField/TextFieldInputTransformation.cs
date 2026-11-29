// InputTransformation.kt at the fixed Foundation baseline. Apache-2.0.
namespace Material3Expressive.Components;

/// <summary>Edits a proposed user transaction before its value is published to TextFieldState.</summary>
public sealed class TextFieldInputTransformation
{
    private readonly Action<TextFieldBuffer> _transform;
    public TextFieldInputTransformation(Action<TextFieldBuffer> transform) =>
        _transform = transform ?? throw new ArgumentNullException(nameof(transform));

    public void TransformInput(TextFieldBuffer buffer) => _transform(buffer);

    public TextFieldInputTransformation Then(TextFieldInputTransformation next)
    {
        ArgumentNullException.ThrowIfNull(next);
        return new(buffer => { _transform(buffer); next._transform(buffer); });
    }

    public static TextFieldInputTransformation MaxLength(int maxLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxLength);
        return new(buffer => { if (buffer.Length > maxLength) buffer.RevertAllChanges(); });
    }

    public static TextFieldInputTransformation ByValue(Func<string, string, string> transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        return new(buffer =>
        {
            var proposed = buffer.ToString();
            var accepted = transform(buffer.OriginalText, proposed) ?? throw new InvalidOperationException("The input transformation returned null.");
            if (ReferenceEquals(accepted, proposed)) return;
            if (ReferenceEquals(accepted, buffer.OriginalText)) buffer.RevertAllChanges();
            else buffer.SetTextIfChanged(accepted);
        });
    }
}
