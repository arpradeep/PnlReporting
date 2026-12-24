using Pnl.Domain;
namespace Pnl.Application;

public interface IPnlProcessor { 
    Task<PnlRecord> ProcessAsync(PnlRecord record, CancellationToken cancellationToken = default);
}
public interface IFeedPublisher { 
    Task PublishAsync(PnlRecord record, CancellationToken cancellationToken = default);
}
public interface IPnlRepository { 
    Task<PnlRecord> SaveAsync(PnlRecord record, CancellationToken cancellationToken = default); 
    IQueryable<PnlRecord> Query();
}
public sealed class PnlRules
{
    public PnlValidationResult Validate(PnlRecord r) => string.IsNullOrWhiteSpace(r.SourceSystem) ? new(false, "Missing source system") : r.AccountNumber <= 0 ? new(false, "Invalid account number") : r.PnlAmount <= 0 ? new(false, r.PnlAmount == 0 ? "Zero PnL amount" : "Negative PnL amount") : new(true, null);
}
public sealed class PnlProcessor(IPnlRepository repository, PnlRules rules) : IPnlProcessor
{
    public async Task<PnlRecord> ProcessAsync(PnlRecord record, CancellationToken ct = default) { 
        var result = rules.Validate(record); 
        PnlRecord saved; 
        if 
            (result.Valid) saved = new ValidatedPnl(); 
        else if (record.PnlAmount < 0 && !string.IsNullOrWhiteSpace(record.SourceSystem) && record.AccountNumber > 0)
            saved = new NegativePnl();
        else
            saved = new ExcludedPnl();
        saved.SourceSystem = record.SourceSystem;
        saved.AccountNumber = record.AccountNumber;
        saved.PnlAmount = record.PnlAmount;
        saved.FeedType = record.FeedType; 
        saved.BusinessDate = record.BusinessDate; 
        saved.ReceivedDate = record.ReceivedDate; 
        saved.ProcessedDate = DateTime.UtcNow; 
        saved.MessageId = record.MessageId; 
        saved.Status = result.Valid ? PnlStatus.Validated : (string.IsNullOrWhiteSpace(record.SourceSystem) || record.AccountNumber <= 0 ? PnlStatus.Invalid : PnlStatus.Excluded);
        saved.ExclusionReason = result.Reason; 
        return await repository.SaveAsync(saved, ct); }
}

