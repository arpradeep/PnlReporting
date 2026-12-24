namespace Pnl.Domain;

public enum FeedType { File, Queue, Manual }
public enum PnlStatus { Validated, Excluded, Invalid }
public abstract class PnlRecord
{
    public long Id { get; set; }
    public string SourceSystem { get; set; } = ""; public int AccountNumber { get; set; }
    public int PnlAmount { get; set; }
    public FeedType FeedType { get; set; }
    public DateOnly BusinessDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateTime ReceivedDate { get; set; } = DateTime.UtcNow; 
    public DateTime ProcessedDate { get; set; } = DateTime.UtcNow;
    public string? MessageId { get; set; }
    public PnlStatus Status { get; set; }
    public string? ExclusionReason { get; set; }
}
public sealed class ValidatedPnl : PnlRecord { }
public sealed class ExcludedPnl : PnlRecord { }
public sealed class NegativePnl : PnlRecord { }
public sealed class PnlValidationResult(bool valid, string? reason) { 
    public bool Valid { get; } = valid; 
    public string? Reason { get; } = reason; 
}

