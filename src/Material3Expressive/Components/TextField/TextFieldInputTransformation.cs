// InputTransformation.kt at the fixed Foundation baseline. Apache-2.0.
namespace Material3Expressive.Components;

/// <summary>Edits a proposed user transaction before its value is published to TextFieldState.</summary>
public sealed class TextFieldInputTransformation
{
    private readonly Action<TextFieldBuffer> _transform;
    public TextFieldInputTransformation(Action<TextFieldBuffer> transform) =>
        _transform = transform ?? throw new ArgumentNullException(nameof(transform));

    /// <summary>The maximum UTF-16 length advertised to accessibility clients. This hint alone does not filter input.</summary>
    public int? MaxTextLength
    {
        get;
        init => field = value is < 0 ? throw new ArgumentOutOfRangeException(nameof(value)) : value;
    }

    public void TransformInput(TextFieldBuffer buffer) => _transform(buffer);

    public TextFieldInputTransformation Then(TextFieldInputTransformation next)
    {
        ArgumentNullException.ThrowIfNull(next);
        // Both transformations apply their semantics, in order, to the same receiver.
        return new(buffer => { _transform(buffer); next._transform(buffer); })
        {
            MaxTextLength = next.MaxTextLength ?? MaxTextLength
        };
    }

    public static TextFieldInputTransformation MaxLength(int maxLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxLength);
        return new(buffer => { if (buffer.Length > maxLength) buffer.RevertAllChanges(); }) { MaxTextLength = maxLength };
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
