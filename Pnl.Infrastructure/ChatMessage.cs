using System.ComponentModel.DataAnnotations;
namespace Pnl.Infrastructure;

public sealed class ChatMessage { 
    public long Id { get; set; } 
    public string SenderUserId { get; set; } = ""; 
    public string RecipientUserId { get; set; } = ""; [MaxLength(4000)] 
    public string Text { get; set; } = ""; 
    public DateTime SentAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAtUtc { get; set; } 
}
