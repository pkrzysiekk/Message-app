namespace Message_Backend.Application.Helpers;

public static class Limits
{
    public const int MaxMessageTextLength = 4000;
    /// <summary>Images travel through SignalR as base64 (+33%); the hub accepts at most 5 MB per call.</summary>
    public const int MaxMessageImageBytes = 3_670_016;   // 3.5 MB
    public const int MaxAvatarBytes = 2 * 1024 * 1024;
    public const int MaxMessagesPageSize = 100;
    public const int SearchResultsLimit = 10;
}
