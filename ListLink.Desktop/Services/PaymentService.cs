using ListLink.Desktop.Data;
using ListLink.Desktop.Domain;
using Microsoft.EntityFrameworkCore;

namespace ListLink.Desktop.Services;

public sealed record PaymentOutcome(string PaymentReference, string ReceiptNumber, string BuyerName,
    decimal AmountReceived, decimal AmountApplied, decimal Change, decimal RemainingBalance, bool Saved,
    IReadOnlyList<CreditAllocation> Allocations);
public sealed record CreditAllocation(string ReceiptNumber, decimal AmountApplied, decimal RemainingBalance);

public sealed class PaymentRuleException(string message) : InvalidOperationException(message);

public sealed class PaymentService(IDbContextFactory<TerminalDbContext> contextFactory)
{
    public async Task<PaymentOutcome> ReceivePaymentAsync(string receiptNumber, decimal cashReceived, string cashierId,
        CancellationToken cancellationToken = default)
    {
        ValidateCash(cashReceived);
        if (string.IsNullOrWhiteSpace(receiptNumber)) throw new PaymentRuleException("Enter a receipt number first.");
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var sale = await db.Transactions.Include(x => x.Customer).Include(x => x.Items).Include(x => x.Payments)
            .SingleOrDefaultAsync(x => x.ReceiptNumber == receiptNumber.Trim(), cancellationToken);
        if (sale is null) throw new PaymentRuleException("No listing found. Check the receipt number or wait for the lister to sync.");
        var total = sale.Items.Sum(i => i.Amount);
        var paid = sale.Payments.Sum(p => p.Amount);
        var balance = Math.Max(0, total - paid);
        if (balance <= 0) throw new PaymentRuleException("This listing is already paid in full. No additional payment was recorded.");
        if (cashReceived == 0)
            return new PaymentOutcome("", sale.ReceiptNumber, sale.Customer.Name, 0, 0, 0, balance, false, []);

        var applied = Math.Min(cashReceived, balance);
        var change = Math.Max(0, cashReceived - applied);
        var reference = NewPaymentReference();
        sale.Payments.Add(new PaymentRecord { TransactionId = sale.Id, CashierId = cashierId, Amount = applied, PaidAt = DateTime.Now, PaymentReference = reference });
        sale.HandledAt ??= DateTime.Now;
        sale.HandledBy ??= cashierId;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PaymentOutcome(reference, sale.ReceiptNumber, sale.Customer.Name, cashReceived, applied, change,
            Math.Max(0, balance - applied), true, [new CreditAllocation(sale.ReceiptNumber, applied, Math.Max(0, balance - applied))]);
    }

    public async Task ApproveCreditAsync(string receiptNumber, string cashierId)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var sale = await db.Transactions.Include(x => x.Items).Include(x => x.Payments)
            .SingleOrDefaultAsync(x => x.ReceiptNumber == receiptNumber);
        if (sale is null) throw new PaymentRuleException("Listing could not be found.");
        if (sale.HandledAt != null || sale.Payments.Count > 0)
            throw new PaymentRuleException("The cashier has already handled this listing.");
        if (sale.Items.Sum(item => item.Amount) <= 0)
            throw new PaymentRuleException("There is no balance to approve for credit.");
        sale.HandledAt = DateTime.Now;
        sale.HandledBy = cashierId;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task<PaymentOutcome> CollectCreditAsync(string customerId, decimal cashReceived, string cashierId,
        CancellationToken cancellationToken = default)
    {
        ValidateCash(cashReceived);
        if (cashReceived <= 0) throw new PaymentRuleException("Enter a cash amount greater than zero.");
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == customerId, cancellationToken)
            ?? throw new PaymentRuleException("Customer not found. Search again and select a buyer.");
        var sales = await db.Transactions.Where(x => x.CustomerId == customerId && (x.HandledAt != null || x.Payments.Any()))
            .Include(x => x.Items).Include(x => x.Payments)
            .OrderBy(x => x.TransactionDate).ThenBy(x => x.Id).ToListAsync(cancellationToken);
        var balances = sales.Select(s => (Sale: s, Balance: Math.Max(0, s.Items.Sum(i => i.Amount) - s.Payments.Sum(p => p.Amount))))
            .Where(x => x.Balance > 0).ToList();
        var totalOwed = balances.Sum(x => x.Balance);
        if (totalOwed <= 0) throw new PaymentRuleException("This customer has no outstanding credit to collect.");

        var appliedTotal = Math.Min(cashReceived, totalOwed);
        var change = Math.Max(0, cashReceived - appliedTotal);
        var reference = NewPaymentReference();
        var remainingCash = appliedTotal;
        var allocations = new List<CreditAllocation>();
        foreach (var entry in balances)
        {
            if (remainingCash <= 0) break;
            var applied = Math.Min(entry.Balance, remainingCash);
            entry.Sale.Payments.Add(new PaymentRecord { TransactionId = entry.Sale.Id, CashierId = cashierId, Amount = applied, PaidAt = DateTime.Now, PaymentReference = reference });
            entry.Sale.HandledAt ??= DateTime.Now;
            entry.Sale.HandledBy ??= cashierId;
            remainingCash -= applied;
            allocations.Add(new CreditAllocation(entry.Sale.ReceiptNumber, applied, entry.Balance - applied));
        }
        // The related payment rows and first-handled markers commit together; an exception rolls back every allocation.
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PaymentOutcome(reference, allocations.FirstOrDefault()?.ReceiptNumber ?? "", customer.Name,
            cashReceived, appliedTotal, change, Math.Max(0, totalOwed - appliedTotal), true, allocations);
    }

    private static void ValidateCash(decimal cash)
    {
        if (cash < 0) throw new PaymentRuleException("Cash received must be zero or greater.");
        if (decimal.Round(cash, 2) != cash) throw new PaymentRuleException("Enter cash to two decimal places.");
    }

    public static string NewPaymentReference() => $"PAY-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid():N}"[..25].ToUpperInvariant();
}
