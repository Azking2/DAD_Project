using System.Globalization;
using ListLink.Desktop.Data;
using ListLink.Desktop.Domain;
using Microsoft.EntityFrameworkCore;

namespace ListLink.Desktop.Services;

public sealed record CorrectionInput(string Receipt, string Lister, string Field, string Replacement, string Reason, long? TransactionItemId = null);

public static class CorrectionService
{
    public static async Task<Correction> RequestAsync(TerminalDbContext db, CorrectionInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Length > 500)
            throw new PaymentRuleException("Enter a reason of up to 500 characters.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var sale = await db.Transactions.Include(s => s.Items).SingleOrDefaultAsync(s =>
            s.ReceiptNumber == input.Receipt && s.ListerId == input.Lister && s.ClientTransactionId != null)
            ?? throw new PaymentRuleException("Receipt does not belong to this lister.");
        if (await db.Payments.AnyAsync(p => p.TransactionId == sale.Id))
            throw new PaymentRuleException("A payment exists on this receipt. Its recorded sale cannot be changed.");
        var item = FindLine(sale, input.Field, input.TransactionItemId);
        var original = CurrentValue(sale, item, input.Field);
        var replacement = await ValidateValue(db, input.Field, input.Replacement);
        ValidateLineAmount(item, input.Field, replacement);
        var reason = input.Reason.Trim();
        var itemId = item?.Id;
        var prior = await db.Corrections.FirstOrDefaultAsync(c => c.TransactionId == sale.Id && c.Status == "Pending"
            && c.Field == input.Field && c.TransactionItemId == itemId && c.Replacement == replacement && c.Reason == reason);
        if (prior != null) return prior;
        if (original == replacement) throw new PaymentRuleException("Enter a value different from the recorded value.");
        var row = new Correction { Transaction = sale, RequestedBy = sale.ListerId, RequestedAt = DateTime.UtcNow,
            Reason = reason, Field = input.Field, TransactionItemId = itemId, Original = original, Replacement = replacement };
        db.Corrections.Add(row);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return row;
    }

    public static async Task ReviewAsync(TerminalDbContext db, long id, bool approve, string reviewerKey)
    {
        var configured = Environment.GetEnvironmentVariable("LISTLINK_ADMIN_KEY");
        if (string.IsNullOrWhiteSpace(configured) || configured != reviewerKey)
            throw new PaymentRuleException("A matching workstation administrator key is required.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var row = await db.Corrections.Include(c => c.Transaction).ThenInclude(s => s.Items)
            .SingleAsync(c => c.Id == id);
        if (row.Status != "Pending") throw new PaymentRuleException("This request has already been reviewed.");
        if (approve)
        {
            var sale = row.Transaction;
            if (await db.Payments.AnyAsync(p => p.TransactionId == sale.Id))
                throw new PaymentRuleException("A payment exists on this receipt. Its recorded sale cannot be changed.");
            var item = FindLine(sale, row.Field, row.TransactionItemId);
            if (CurrentValue(sale, item, row.Field) != row.Original)
                throw new PaymentRuleException("The recorded value changed since this request. Reject it and request a fresh correction.");
            var value = await ValidateValue(db, row.Field, row.Replacement);
            ValidateLineAmount(item, row.Field, value);
            switch (row.Field)
            {
                case "quantity": item!.Quantity = decimal.Parse(value, CultureInfo.InvariantCulture); break;
                case "unit_price": item!.UnitPrice = decimal.Parse(value, CultureInfo.InvariantCulture); break;
                case "buyer_id": sale.CustomerId = value; break;
                case "fish_item_id": item!.FishItemId = value; break;
            }
        }
        row.Status = approve ? "Approved" : "Rejected";
        row.ReviewedAt = DateTime.UtcNow;
        row.ReviewedBy = Environment.UserName;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private static TransactionItem? FindLine(SaleTransaction sale, string field, long? itemId)
    {
        if (field == "buyer_id") return null;
        var item = itemId is long id ? sale.Items.SingleOrDefault(line => line.Id == id)
            : sale.Items.Count == 1 ? sale.Items.Single() : null;
        return item ?? throw new PaymentRuleException("Select a fish line on this receipt.");
    }

    private static string CurrentValue(SaleTransaction sale, TransactionItem? item, string field) => field switch
    {
        "buyer_id" => sale.CustomerId,
        "fish_item_id" => item!.FishItemId,
        "quantity" => item!.Quantity.ToString("G29", CultureInfo.InvariantCulture),
        "unit_price" => item!.UnitPrice.ToString("G29", CultureInfo.InvariantCulture),
        _ => throw new PaymentRuleException("Choose buyer, fish item, quantity, or unit price.")
    };

    private static void ValidateLineAmount(TransactionItem? item, string field, string replacement)
    {
        if (item is null || field is not ("quantity" or "unit_price")) return;
        var number = decimal.Parse(replacement, CultureInfo.InvariantCulture);
        var amount = field == "quantity" ? number * item.UnitPrice : number * item.Quantity;
        if (amount < 0.005m || amount >= 999999999.995m)
            throw new PaymentRuleException("The fish line total must be between 0.01 and 999,999,999.99.");
    }

    private static async Task<string> ValidateValue(TerminalDbContext db, string field, string? raw)
    {
        var value = raw?.Trim() ?? "";
        if (field == "buyer_id" && await db.Customers.AnyAsync(x => x.Id == value)) return value;
        if (field == "fish_item_id" && await db.FishItems.AnyAsync(x => x.Id == value)) return value;
        if ((field == "quantity" || field == "unit_price")
            && decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
            && number > 0 && number <= 999999999 && decimal.Round(number, field == "quantity" ? 3 : 2) == number)
            return number.ToString("G29", CultureInfo.InvariantCulture);
        throw new PaymentRuleException("Enter an existing catalog ID or a valid positive amount for the selected field.");
    }
}
