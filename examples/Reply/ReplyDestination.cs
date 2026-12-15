using CommunityToolkit.Mvvm.ComponentModel;
using MaterialSymbols;

namespace Reply;

public sealed partial class ReplyDestination(string label, MaterialSymbolCodepoint icon, EmailCategory? category = null)
    : ObservableObject
{
    public string Label { get; } = label;
    public MaterialSymbolCodepoint Icon { get; } = icon;
    internal bool Includes(Email email) => category == null || email.Category == category;

    [ObservableProperty]
    public partial bool IsSelected { get; internal set; }
}
