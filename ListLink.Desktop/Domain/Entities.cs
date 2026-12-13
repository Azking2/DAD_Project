namespace ListLink.Desktop.Domain;

public sealed class Customer
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string ContactNumber { get; set; } = "";
    public bool CreditVerified { get; set; }
    public ICollection<SaleTransaction> Transactions { get; set; } = new List<SaleTransaction>();
}

public sealed class Employee
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Role { get; set; } = "";
    public bool Active { get; set; } = true;
}

public sealed class FishItem
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal DefaultPricePerKg { get; set; }
    public decimal DefaultPricePerTub { get; set; }
}

public sealed class SaleTransaction
{
    public long Id { get; set; }
    public string ReceiptNumber { get; set; } = "";
    public string? ClientTransactionId { get; set; }
    public string CustomerId { get; set; } = "";
    public Customer Customer { get; set; } = null!;
    public string ListerId { get; set; } = "";
    public Employee Lister { get; set; } = null!;
    public string SaleType { get; set; } = "retail";
    public string SellerSource { get; set; } = "terminal";
    public string? ByahedorId { get; set; }
    public DateTime TransactionDate { get; set; }
    public string? RequestedPaymentPlan { get; set; }
    public decimal? RequestedCashAmount { get; set; }
    public DateTime? HandledAt { get; set; }
    public string? HandledBy { get; set; }
    public ICollection<TransactionItem> Items { get; set; } = new List<TransactionItem>();
    public ICollection<PaymentRecord> Payments { get; set; } = new List<PaymentRecord>();
}

public sealed class TransactionItem
{
    public long Id { get; set; }
    public long TransactionId { get; set; }
    public SaleTransaction Transaction { get; set; } = null!;
    public string FishItemId { get; set; } = "";
    public FishItem FishItem { get; set; } = null!;
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "kg";
    public decimal UnitPrice { get; set; }
    public decimal Amount => decimal.Round(Quantity * UnitPrice, 2, MidpointRounding.AwayFromZero);
}

public sealed class PaymentRecord
{
    public long Id { get; set; }
    public long TransactionId { get; set; }
    public SaleTransaction Transaction { get; set; } = null!;
    public string CashierId { get; set; } = "";
    public Employee Cashier { get; set; } = null!;
    public decimal Amount { get; set; }
    public DateTime PaidAt { get; set; }
    public string PaymentReference { get; set; } = "";
}
