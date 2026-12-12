using ListLink.Desktop.Data;
using ListLink.Desktop.Domain;
using Microsoft.EntityFrameworkCore;

namespace ListLink.Desktop.Services;

public sealed record ListingRow(long Id, string ReceiptNumber, string BuyerId, string BuyerName,
    string ListerName, string SaleType, string FishName, decimal Quantity, string Unit,
    decimal UnitPrice, decimal Total, decimal Paid, decimal Balance, DateTime TransactionDate,
    DateTime? HandledAt, string Status, string SellerSource, string? RequestedPaymentType, string? CashierDecision)
{
    public string QuantityText => $"{Quantity:0.###} {Unit}";
}

public sealed record ListingDetail(ListingRow Summary, IReadOnlyList<ListingItemRow> Items,
    IReadOnlyList<PaymentRow> Payments);
public sealed record ListingItemRow(string FishName, decimal Quantity, string Unit, decimal UnitPrice, decimal Amount);
public sealed record PaymentRow(string Reference, decimal Amount, DateTime PaidAt, string CashierName);

public enum ListingFilter { Awaiting, OnCredit, Paid, All }

public sealed class ListingService(IDbContextFactory<TerminalDbContext> contextFactory)
{
    public async Task<IReadOnlyList<ListingRow>> GetListingsAsync(string? query = null, ListingFilter filter = ListingFilter.All,
        DateTime? from = null, DateTime? through = null, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entities = await db.Transactions.AsNoTracking()
            .Include(x => x.Customer).Include(x => x.Lister).Include(x => x.Items).ThenInclude(i => i.FishItem)
            .Include(x => x.Payments)
            .OrderByDescending(x => x.TransactionDate).ToListAsync(cancellationToken);
        return FilterListings(entities.Select(ToRow), query, filter, from, through);
    }

    public static IReadOnlyList<ListingRow> FilterListings(IEnumerable<ListingRow> rows, string? query, ListingFilter filter,
        DateTime? from = null, DateTime? through = null)
    {
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            rows = rows.Where(x => x.ReceiptNumber.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || x.BuyerName.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || x.BuyerId.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || x.FishName.Contains(needle, StringComparison.OrdinalIgnoreCase));
        }
        if (from is not null) rows = rows.Where(x => x.TransactionDate.Date >= from.Value.Date);
        if (through is not null) rows = rows.Where(x => x.TransactionDate.Date <= through.Value.Date);
        rows = filter switch
        {
            ListingFilter.Awaiting => rows.Where(x => x.Balance > 0 && x.CashierDecision != "Pending" && x.Paid == 0 && x.CashierDecision != "Credit"),
            ListingFilter.OnCredit => rows.Where(x => x.Balance > 0 && (x.Paid > 0 || x.CashierDecision == "Credit")),
            ListingFilter.Paid => rows.Where(x => x.Balance <= 0),
            _ => rows
        };
        return rows.ToList();
    }

    public async Task<ListingDetail?> FindByReceiptAsync(string receiptNumber, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var sale = await db.Transactions.AsNoTracking()
            .Include(x => x.Customer).Include(x => x.Lister).Include(x => x.Items).ThenInclude(i => i.FishItem)
            .Include(x => x.Payments).ThenInclude(p => p.Cashier)
            .SingleOrDefaultAsync(x => x.ReceiptNumber == receiptNumber.Trim(), cancellationToken);
        return sale is null ? null : new ListingDetail(ToRow(sale),
            sale.Items.Select(i => new ListingItemRow(i.FishItem.Name, i.Quantity, i.Unit, i.UnitPrice, i.Amount)).ToList(),
            sale.Payments.OrderBy(p => p.PaidAt).Select(p => new PaymentRow(p.PaymentReference, p.Amount, p.PaidAt, p.Cashier.Name)).ToList());
    }

    public async Task<IReadOnlyList<Customer>> GetCustomersAsync(string? query = null, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var customers = await db.Customers.AsNoTracking().OrderBy(x => x.Name).ToListAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(query) ? customers : customers.Where(c => c.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || c.Id.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public async Task<IReadOnlyList<FishItem>> GetFishItemsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.FishItems.AsNoTracking().OrderBy(x => x.Name).ToListAsync(cancellationToken);
    }

    public static ListingRow ToRow(SaleTransaction sale)
    {
        var total = sale.Items.Sum(x => x.Amount);
        var paid = sale.Payments.Sum(x => x.Amount);
        var first = sale.Items.FirstOrDefault();
        var status = sale.CashierDecision == "Pending" ? "Awaiting cashier decision"
            : total - paid <= 0 ? "Paid" : paid > 0 || sale.CashierDecision == "Credit" ? "On credit" : "Awaiting payment";
        return new ListingRow(sale.Id, sale.ReceiptNumber, sale.CustomerId, sale.Customer.Name, sale.Lister.Name,
            sale.SaleType, string.Join(", ", sale.Items.Select(i => i.FishItem.Name).Distinct()),
            sale.Items.Sum(i => i.Quantity), first?.Unit ?? "", first?.UnitPrice ?? 0, total, paid,
            Math.Max(0, total - paid), sale.TransactionDate, sale.HandledAt, status, sale.SellerSource,
            sale.RequestedPaymentType, sale.CashierDecision);
    }
}
