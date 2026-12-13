namespace ListLink.Desktop.Domain;

public sealed class Correction
{
    public long Id { get; set; }
    public long TransactionId { get; set; }
    public long? TransactionItemId { get; set; }
    public int? FishLineNumber => TransactionItemId is long itemId
        ? Transaction.Items.Count(item => item.Id <= itemId) : null;
    public SaleTransaction Transaction { get; set; } = null!;
    public string RequestedBy { get; set; } = "";
    public DateTime RequestedAt { get; set; }
    public string Field { get; set; } = "";
    public string Original { get; set; } = "";
    public string Replacement { get; set; } = "";
    public string Reason { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public string? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
}
