namespace Pnl.Domain;

public sealed record AuthRegister(string Email, string FullName, string Password, string RequestedRole = "Viewer");
public sealed record RoleDecisionRequest(string Role);
public sealed record AuthLogin(string Email, string Password);

public sealed record ManualFeedRequest(
    string? SourceSystem,
    int AccountNumber,
    int PnlAmount,
    DateOnly? BusinessDate,
    FeedType FeedType = FeedType.Manual,
    DateTime? MessageDateTime = null);

public sealed record FeedDto(string SourceSystem, int AccountNumber, int PnlAmount, string? MessageId, DateTime? MessageDateTime = null);
public sealed record SendMessageRequest(string RecipientUserId, string Text);
public sealed record HomeSummary(int Validated, int Excluded);
public sealed record ChatUserDto(string Id, string Name, string? Email, int Unread);
public sealed record FeedMessage(string SourceSystem, int AccountNumber, int PnlAmount, string? MessageId, DateTime? ReceivedAtUtc = null, DateOnly? BusinessDate = null, FeedType FeedType = FeedType.Queue);
