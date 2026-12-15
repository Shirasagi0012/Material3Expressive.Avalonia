namespace Reply;

public sealed record ReplyAccount(string Name, string Label, string AvatarFile)
{
    public string DisplayName => $"{Name} · {Label}";

    public static IReadOnlyList<ReplyAccount> All { get; } =
    [
        new("Jeff Hansen", "Personal", "avatar_10.jpg"),
        new("Jeff H", "Hiking", "avatar_2.jpg"),
        new("Jeff Hansen", "Work", "avatar_9.jpg")
    ];
}
