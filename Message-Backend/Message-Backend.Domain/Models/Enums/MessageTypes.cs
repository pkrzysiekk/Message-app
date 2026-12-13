namespace Message_Backend.Domain.Models.Enums;

/// <summary>MIME types a message may have.</summary>
public static class MessageTypes
{
    public const string Text = "text/plain";

    public static readonly IReadOnlySet<string> Images = new HashSet<string>
    {
        "image/png", "image/jpeg", "image/gif", "image/webp",
    };

    public static bool IsAllowed(string? type) => type == Text || (type != null && Images.Contains(type));
}
