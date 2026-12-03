namespace Pnl.Domain;

public sealed record AuthRegister(string Email, string FullName, string Password);
public sealed record AuthLogin(string Email, string Password);

public sealed record ManualFeedRequest(
    string? SourceSystem,
    int AccountNumber,
    int PnlAmount,
    DateOnly? BusinessDate,
    FeedType FeedType = FeedType.Manual);

public sealed record FeedDto(string SourceSystem, int AccountNumber, int PnlAmount, string? MessageId);
public sealed record SendMessageRequest(string RecipientUserId, string Text);
public sealed record HomeSummary(int Validated, int Excluded);
public sealed record ChatUserDto(string Id, string Name, string? Email, int Unread);
public sealed record FeedMessage(string SourceSystem, int AccountNumber, int PnlAmount, string? MessageId);
