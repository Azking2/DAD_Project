using System.Text.Json.Serialization;

namespace ListLink.Desktop.Api;

public sealed record MobileListingRequest
{
    [JsonPropertyName("client_transaction_id")] public string ClientTransactionId { get; init; } = "";
    [JsonPropertyName("buyer_id")] public string BuyerId { get; init; } = "";
    [JsonPropertyName("sale_type")] public string SaleType { get; init; } = "";
    [JsonPropertyName("fish_item_id")] public string FishItemId { get; init; } = "";
    [JsonPropertyName("quantity")] public decimal Quantity { get; init; }
    [JsonPropertyName("unit")] public string Unit { get; init; } = "";
    [JsonPropertyName("unit_price")] public decimal UnitPrice { get; init; }
    [JsonPropertyName("seller_source")] public string SellerSource { get; init; } = "terminal";
    [JsonPropertyName("byahedor_id")] public string? ByahedorId { get; init; }
    [JsonPropertyName("lister_id")] public string ListerId { get; init; } = "STAFF-L01";
    [JsonPropertyName("payment_plan")] public string? PaymentPlan { get; init; }
    [JsonPropertyName("planned_cash")] public decimal? PlannedCash { get; init; }
    [JsonPropertyName("items")] public List<MobileListingItemRequest> Items { get; init; } = [];
}

public sealed record MobileListingItemRequest
{
    [JsonPropertyName("fish_item_id")] public string FishItemId { get; init; } = "";
    [JsonPropertyName("quantity")] public decimal Quantity { get; init; }
    [JsonPropertyName("unit")] public string Unit { get; init; } = "";
    [JsonPropertyName("unit_price")] public decimal UnitPrice { get; init; }
}

public sealed record MobileListingResponse(
    [property: JsonPropertyName("transaction_id")] string TransactionId,
    [property: JsonPropertyName("receipt_number")] string ReceiptNumber,
    [property: JsonPropertyName("client_transaction_id")] string ClientTransactionId,
    [property: JsonPropertyName("buyer_id")] string BuyerId,
    [property: JsonPropertyName("sale_type")] string SaleType,
    [property: JsonPropertyName("fish_item_id")] string FishItemId,
    [property: JsonPropertyName("quantity")] decimal Quantity,
    [property: JsonPropertyName("unit")] string Unit,
    [property: JsonPropertyName("unit_price")] decimal UnitPrice,
    [property: JsonPropertyName("amount")] decimal Amount,
    [property: JsonPropertyName("lister_id")] string ListerId,
    [property: JsonPropertyName("saved_at")] DateTime SavedAt,
    [property: JsonPropertyName("status")] string Status);
