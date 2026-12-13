using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ListLink.Desktop.Data;
using ListLink.Desktop.Domain;
using ListLink.Desktop.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ListLink.Desktop.Api;

public static class MobileApiHost
{
    public static event Action? ListingSaved;

    public static async Task<WebApplication> StartAsync(string databasePath, string url, CancellationToken cancellationToken = default, string? configuredKey = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ApplicationName = typeof(MobileApiHost).Assembly.FullName });
        builder.WebHost.UseUrls(url);
        var connectionString = $"Data Source={databasePath};Default Timeout=15;Pooling=True";
        builder.Services.AddDbContextFactory<TerminalDbContext>(options => options.UseSqlite(connectionString));
        var app = builder.Build();
        var apiKey = configuredKey ?? Environment.GetEnvironmentVariable("LISTLINK_MOBILE_API_KEY");

        app.MapGet("/health", () => Results.Ok(new { status = "ready", mode = "development", productionConnected = false }));
        app.MapGet("/api/v1/mobile/buyers", async (HttpRequest request, IDbContextFactory<TerminalDbContext> factory, string? query) =>
        {
            if (!Authorized(request, apiKey)) return Unauthorized(apiKey);
            await using var db = await factory.CreateDbContextAsync();
            var customers = await db.Customers.AsNoTracking().OrderBy(c => c.Name).ToListAsync();
            var rows = customers.Where(c => string.IsNullOrWhiteSpace(query) || c.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || c.Id.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Select(c => new { buyer_id = c.Id, name = c.Name, address = c.Address, credit_verified = c.CreditVerified });
            return Results.Ok(rows);
        });
        app.MapGet("/api/v1/mobile/fish-items", async (HttpRequest request, IDbContextFactory<TerminalDbContext> factory) =>
        {
            if (!Authorized(request, apiKey)) return Unauthorized(apiKey);
            await using var db = await factory.CreateDbContextAsync();
            var rows = await db.FishItems.AsNoTracking().OrderBy(x => x.Name)
                .Select(x => new { fish_item_id = x.Id, name = x.Name, price_per_kg = x.DefaultPricePerKg, price_per_tub = x.DefaultPricePerTub })
                .ToListAsync();
            return Results.Ok(rows);
        });
        app.MapGet("/api/v1/mobile/listings", async (string lister, HttpRequest request, IDbContextFactory<TerminalDbContext> factory) =>
        {
            if (!Authorized(request, apiKey)) return Unauthorized(apiKey);
            await using var db = await factory.CreateDbContextAsync();
            var sales = await db.Transactions.AsNoTracking().Include(x => x.Customer)
                .Include(x => x.Items).ThenInclude(i => i.FishItem).Include(x => x.Payments)
                .Where(x => x.ClientTransactionId != null && x.ListerId == lister)
                .OrderByDescending(x => x.TransactionDate).ToListAsync();
            var rows = sales.Select(s => new { receipt_number = s.ReceiptNumber, saved_at = s.TransactionDate,
                buyer_id = s.CustomerId, buyer_name = s.Customer.Name, address = s.Customer.Address,
                credit_verified = s.Customer.CreditVerified, sale_type = s.SaleType,
                fish = string.Join(", ", s.Items.Select(i => i.FishItem.Name).Distinct()),
                quantity = s.Items.Sum(i => i.Quantity), unit = s.Items.Select(i => i.Unit).Distinct().Count() == 1 ? s.Items.First().Unit : "mixed",
                unit_price = s.Items.First().UnitPrice,
                payment_plan = s.RequestedPaymentPlan, planned_cash = s.RequestedCashAmount,
                amount_paid = s.Payments.Sum(p => p.Amount), credit_approved = s.HandledAt != null || s.Payments.Count > 0,
                items = s.Items.OrderBy(i => i.Id).Select(i => new { item_id = i.Id, fish_item_id = i.FishItemId, fish = i.FishItem.Name, quantity = i.Quantity, unit = i.Unit, unit_price = i.UnitPrice, amount = i.Amount }),
                seller_source = s.SellerSource, byahedor_id = s.ByahedorId });
            return Results.Ok(rows);
        });
        app.MapPost("/api/v1/mobile/corrections", async (CorrectionInput input, HttpRequest request, IDbContextFactory<TerminalDbContext> factory) =>
        {
            if (!Authorized(request, apiKey)) return Unauthorized(apiKey);
            await using var db = await factory.CreateDbContextAsync();
            try
            {
                var row = await CorrectionService.RequestAsync(db, input);
                return Results.Ok(new { id = row.Id, status = row.Status });
            }
            catch (PaymentRuleException error) { return Results.BadRequest(new { error = error.Message }); }
        });
        app.MapPost("/api/v1/mobile/listings", async (MobileListingRequest input, HttpRequest request, IDbContextFactory<TerminalDbContext> factory) =>
        {
            if (!Authorized(request, apiKey)) return Unauthorized(apiKey);
            var items = NormalizeItems(input);
            var problem = Validate(input, items);
            if (problem is not null) return Results.ValidationProblem(new Dictionary<string, string[]> { ["listing"] = [problem] });

            await using var db = await factory.CreateDbContextAsync();
            var existing = await db.Transactions.Include(x => x.Items)
                .SingleOrDefaultAsync(x => x.ClientTransactionId == input.ClientTransactionId);
            if (existing is not null)
            {
                // A correction edits the sale, but the original submission still owns its retry ID.
                var approved = await db.Corrections.AsNoTracking()
                    .Where(c => c.TransactionId == existing.Id && c.Status == "Approved")
                    .OrderBy(c => c.ReviewedAt).ThenBy(c => c.Id).ToListAsync();
                var oldItems = existing.Items.OrderBy(x => x.Id).ToList();
                string Original(string field, string current, long? itemId = null) =>
                    approved.FirstOrDefault(c => c.Field == field && (c.TransactionItemId == itemId
                        || itemId != null && oldItems.Count == 1 && c.TransactionItemId == null))?.Original ?? current;
                var sameItems = oldItems.Count == items.Count && oldItems.Zip(items).All(pair =>
                    Original("fish_item_id", pair.First.FishItemId, pair.First.Id) == pair.Second.FishItemId.Trim()
                    && Original("quantity", pair.First.Quantity.ToString("G29", CultureInfo.InvariantCulture), pair.First.Id)
                        == pair.Second.Quantity.ToString("G29", CultureInfo.InvariantCulture)
                    && pair.First.Unit == pair.Second.Unit.Trim().ToLowerInvariant()
                    && Original("unit_price", pair.First.UnitPrice.ToString("G29", CultureInfo.InvariantCulture), pair.First.Id)
                        == pair.Second.UnitPrice.ToString("G29", CultureInfo.InvariantCulture));
                var source = (input.SellerSource ?? "terminal").Trim().ToLowerInvariant();
                var same = Original("buyer_id", existing.CustomerId) == input.BuyerId.Trim()
                    && existing.ListerId == input.ListerId.Trim()
                    && existing.SaleType == input.SaleType.Trim().ToLowerInvariant()
                    && existing.SellerSource == source
                    && string.Equals(existing.ByahedorId, input.ByahedorId?.Trim(), StringComparison.Ordinal)
                    && (existing.RequestedPaymentPlan == null || existing.RequestedPaymentPlan == input.PaymentPlan
                        && existing.RequestedCashAmount == input.PlannedCash)
                    && sameItems;
                return same ? Results.Ok(ToResponse(existing)) : Results.Conflict(new { error = "The idempotency key is already linked to different listing details." });
            }

            const decimal maxLineTotal = 999999999.99m;
            if (items.Any(i => i.Quantity > 999999999m || i.UnitPrice > 999999999m
                || decimal.Round(i.Quantity, 3) != i.Quantity || i.Quantity * i.UnitPrice < 0.005m
                || i.Quantity * i.UnitPrice >= maxLineTotal + 0.005m))
                return Results.BadRequest(new { error = "Use up to three quantity decimals and two price decimals. Each line total must be between 0.01 and 999,999,999.99." });
            var total = items.Sum(i => decimal.Round(i.Quantity * i.UnitPrice, 2, MidpointRounding.AwayFromZero));
            if (input.PaymentPlan is not (null or "cash" or "credit" or "partial_credit")
                || (input.PaymentPlan == "partial_credit" ? input.PlannedCash is not decimal cash || cash <= 0
                    || cash >= total || decimal.Round(cash, 2) != cash : input.PlannedCash != null))
                return Results.BadRequest(new { error = "Select a payment plan and enter a valid partial amount when required." });

            var references = await db.Customers.AnyAsync(x => x.Id == input.BuyerId)
                && await db.Employees.AnyAsync(x => x.Id == input.ListerId && x.Role == "lister" && x.Active)
                && await db.FishItems.AnyAsync(x => items.Select(i => i.FishItemId).Contains(x.Id));
            references = references && await db.FishItems.CountAsync(x => items.Select(i => i.FishItemId).Contains(x.Id)) == items.Select(i => i.FishItemId).Distinct().Count();
            if (!references) return Results.ValidationProblem(new Dictionary<string, string[]> { ["references"] = ["Select an existing buyer, active lister, and fish item from the approved demo catalog."] });

            var sale = new SaleTransaction
            {
                ReceiptNumber = $"CF-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid():N}"[..20].ToUpperInvariant(),
                ClientTransactionId = input.ClientTransactionId,
                CustomerId = input.BuyerId.Trim(),
                ListerId = input.ListerId.Trim(),
                SaleType = input.SaleType.Trim().ToLowerInvariant(),
                SellerSource = input.SellerSource.Trim().ToLowerInvariant(),
                ByahedorId = input.ByahedorId?.Trim(),
                TransactionDate = DateTime.Now,
                RequestedPaymentPlan = input.PaymentPlan,
                RequestedCashAmount = input.PlannedCash,
                Items = items.Select(i => new TransactionItem { FishItemId = i.FishItemId, Quantity = i.Quantity, Unit = i.Unit.Trim().ToLowerInvariant(), UnitPrice = i.UnitPrice }).ToList()
            };
            db.Transactions.Add(sale);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException) { return Results.Conflict(new { error = "The listing could not be saved. Check its idempotency key and try again." }); }
            ListingSaved?.Invoke();
            return Results.Created($"/api/v1/mobile/listings/{sale.ReceiptNumber}", ToResponse(sale));
        });

        await app.StartAsync(cancellationToken);
        return app;
    }

    private static bool Authorized(HttpRequest request, string? configuredKey)
    {
        if (string.IsNullOrWhiteSpace(configuredKey)) return false;
        var supplied = request.Headers["X-ListLink-Api-Key"].ToString();
        return !string.IsNullOrEmpty(supplied)
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied), Encoding.UTF8.GetBytes(configuredKey));
    }

    private static IResult Unauthorized(string? key) => string.IsNullOrWhiteSpace(key)
        ? Results.Problem("The development mobile API is disabled. Configure LISTLINK_MOBILE_API_KEY to enable it.", statusCode: StatusCodes.Status503ServiceUnavailable)
        : Results.Unauthorized();

    private static List<MobileListingItemRequest> NormalizeItems(MobileListingRequest input) => input.Items is { Count: > 0 }
        ? input.Items
        : [new MobileListingItemRequest { FishItemId = input.FishItemId, Quantity = input.Quantity, Unit = input.Unit, UnitPrice = input.UnitPrice }];

    private static string? Validate(MobileListingRequest input, List<MobileListingItemRequest> items)
    {
        if (!Guid.TryParse(input.ClientTransactionId, out _)) return "client_transaction_id must be a UUID idempotency key.";
        if (string.IsNullOrWhiteSpace(input.BuyerId) || items.Count == 0 || string.IsNullOrWhiteSpace(input.ListerId)) return "Buyer, at least one fish item, and lister are required.";
        var type = (input.SaleType ?? "").Trim().ToLowerInvariant();
        if (type is not ("wholesale" or "retail" or "mixed")) return "sale_type must be wholesale, retail, or mixed.";
        if (items.Any(i => i is null || string.IsNullOrWhiteSpace(i.FishItemId) || i.Quantity <= 0 || i.UnitPrice <= 0 || decimal.Round(i.UnitPrice, 2) != i.UnitPrice || (i.Unit ?? "").Trim().ToLowerInvariant() is not ("kg" or "tub" or "banyera"))) return "Each fish line needs an item, positive quantity and price, and unit kg, tub, or banyera.";
        var source = (input.SellerSource ?? "").Trim().ToLowerInvariant();
        if (source is not ("terminal" or "byahedor")) return "seller_source must be terminal or byahedor.";
        if (source == "byahedor" && string.IsNullOrWhiteSpace(input.ByahedorId)) return "byahedor_id is required for a byahedor source.";
        return null;
    }

    private static MobileListingResponse ToResponse(SaleTransaction sale)
    {
        var item = sale.Items.First();
        var unit = sale.Items.Select(i => i.Unit).Distinct().Count() == 1 ? item.Unit : "mixed";
        return new MobileListingResponse($"TX-{sale.Id:000000}", sale.ReceiptNumber, sale.ClientTransactionId ?? "",
            sale.CustomerId, sale.SaleType, item.FishItemId, sale.Items.Sum(i => i.Quantity), unit, item.UnitPrice, sale.Items.Sum(i => i.Amount),
            sale.ListerId, sale.TransactionDate, "saved");
    }
}
