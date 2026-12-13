using System.Globalization;
using ListLink.Desktop.Data;
using ListLink.Desktop.Domain;
using Microsoft.EntityFrameworkCore;

namespace ListLink.Desktop.Services;

public sealed record CorrectionInput(string Receipt, string Lister, string Field, string Replacement, string Reason);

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
        var original = CurrentValue(sale, input.Field);
        var replacement = await ValidateValue(db, input.Field, input.Replacement);
        var reason = input.Reason.Trim();
        var prior = await db.Corrections.FirstOrDefaultAsync(c => c.TransactionId == sale.Id && c.Status == "Pending"
            && c.Field == input.Field && c.Replacement == replacement && c.Reason == reason);
        if (prior != null) return prior;
        if (original == replacement) throw new PaymentRuleException("Enter a value different from the recorded value.");
        var row = new Correction { Transaction = sale, RequestedBy = sale.ListerId, RequestedAt = DateTime.UtcNow,
            Reason = reason, Field = input.Field, Original = original, Replacement = replacement };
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
            if (CurrentValue(sale, row.Field) != row.Original)
                throw new PaymentRuleException("The recorded value changed since this request. Reject it and request a fresh correction.");
            var value = await ValidateValue(db, row.Field, row.Replacement);
            var item = sale.Items.FirstOrDefault();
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

    private static string CurrentValue(SaleTransaction sale, string field) => field switch
    {
        "buyer_id" => sale.CustomerId,
        "fish_item_id" when sale.Items.Count == 1 => sale.Items.First().FishItemId,
        "quantity" when sale.Items.Count == 1 => sale.Items.First().Quantity.ToString("G29", CultureInfo.InvariantCulture),
        "unit_price" when sale.Items.Count == 1 => sale.Items.First().UnitPrice.ToString("G29", CultureInfo.InvariantCulture),
        "fish_item_id" or "quantity" or "unit_price" => throw new PaymentRuleException("For a transaction with multiple fish lines, request item corrections through the cashier administrator."),
        _ => throw new PaymentRuleException("Choose buyer, fish item, quantity, or unit price.")
    };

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
