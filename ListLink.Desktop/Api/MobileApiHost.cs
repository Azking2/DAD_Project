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
            var rows = await db.TransactionItems.AsNoTracking()
                .Where(i => i.Transaction.ClientTransactionId != null && i.Transaction.ListerId == lister)
                .OrderByDescending(i => i.Transaction.TransactionDate)
                .Select(i => new { receipt_number = i.Transaction.ReceiptNumber, saved_at = i.Transaction.TransactionDate,
                    buyer_id = i.Transaction.CustomerId, buyer_name = i.Transaction.Customer.Name, address = i.Transaction.Customer.Address,
                    credit_verified = i.Transaction.Customer.CreditVerified, sale_type = i.Transaction.SaleType,
                    requested_payment_type = i.Transaction.RequestedPaymentType ?? "cash",
                    cashier_decision = i.Transaction.CashierDecision,
                    fish = i.FishItem.Name, quantity = i.Quantity, unit = i.Unit, unit_price = i.UnitPrice,
                    seller_source = i.Transaction.SellerSource, byahedor_id = i.Transaction.ByahedorId })
                .ToListAsync();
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
            var problem = Validate(input);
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
                string Original(string field, string current) =>
                    approved.FirstOrDefault(c => c.Field == field)?.Original ?? current;
                var item = existing.Items.Single();
                var same = Original("buyer_id", existing.CustomerId) == input.BuyerId.Trim()
                    && existing.ListerId == input.ListerId.Trim()
                    && existing.SaleType == input.SaleType.Trim().ToLowerInvariant()
                    && (existing.RequestedPaymentType ?? "cash") == input.RequestedPaymentType.Trim().ToLowerInvariant()
                    && existing.SellerSource == input.SellerSource.Trim().ToLowerInvariant()
                    && string.Equals(existing.ByahedorId, input.ByahedorId?.Trim(), StringComparison.Ordinal)
                    && Original("fish_item_id", item.FishItemId) == input.FishItemId.Trim()
                    && Original("quantity", item.Quantity.ToString("G29", CultureInfo.InvariantCulture)) == input.Quantity.ToString("G29", CultureInfo.InvariantCulture)
                    && item.Unit == input.Unit.Trim().ToLowerInvariant()
                    && Original("unit_price", item.UnitPrice.ToString("G29", CultureInfo.InvariantCulture)) == input.UnitPrice.ToString("G29", CultureInfo.InvariantCulture);
                return same ? Results.Ok(ToResponse(existing)) : Results.Conflict(new { error = "The idempotency key is already linked to different listing details." });
            }

            var references = await db.Customers.AnyAsync(x => x.Id == input.BuyerId)
                && await db.Employees.AnyAsync(x => x.Id == input.ListerId && x.Role == "lister" && x.Active)
                && await db.FishItems.AnyAsync(x => x.Id == input.FishItemId);
            if (!references) return Results.ValidationProblem(new Dictionary<string, string[]> { ["references"] = ["Select an existing buyer, active lister, and fish item from the approved demo catalog."] });

            var fish = await db.FishItems.AsNoTracking().SingleAsync(x => x.Id == input.FishItemId);
            var sale = new SaleTransaction
            {
                ReceiptNumber = $"CF-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid():N}"[..20].ToUpperInvariant(),
                ClientTransactionId = input.ClientTransactionId,
                CustomerId = input.BuyerId.Trim(),
                ListerId = input.ListerId.Trim(),
                SaleType = input.SaleType.ToLowerInvariant(),
                RequestedPaymentType = input.RequestedPaymentType.Trim().ToLowerInvariant(),
                CashierDecision = "Pending",
                SellerSource = input.SellerSource.Trim().ToLowerInvariant(),
                ByahedorId = input.ByahedorId?.Trim(),
                TransactionDate = DateTime.Now,
                Items = [new TransactionItem { FishItemId = fish.Id, Quantity = input.Quantity, Unit = input.Unit.ToLowerInvariant(), UnitPrice = input.UnitPrice }]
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

    private static string? Validate(MobileListingRequest input)
    {
        if (!Guid.TryParse(input.ClientTransactionId, out _)) return "client_transaction_id must be a UUID idempotency key.";
        if (string.IsNullOrWhiteSpace(input.BuyerId) || string.IsNullOrWhiteSpace(input.FishItemId) || string.IsNullOrWhiteSpace(input.ListerId)) return "Buyer, fish item, and lister are required.";
        if ((input.RequestedPaymentType ?? "").Trim().ToLowerInvariant() is not ("cash" or "credit")) return "requested_payment_type must be cash or credit.";
        var type = (input.SaleType ?? "").Trim().ToLowerInvariant();
        if (type is not ("wholesale" or "retail")) return "sale_type must be wholesale or retail.";
        var expectedUnit = type == "wholesale" ? "tub" : "kg";
        if (!string.Equals(input.Unit?.Trim(), expectedUnit, StringComparison.OrdinalIgnoreCase)) return $"{type} listings must use {expectedUnit}; unit conversions are not assumed.";
        if (input.Quantity <= 0) return "quantity must be greater than zero.";
        if (input.UnitPrice <= 0 || decimal.Round(input.UnitPrice, 2) != input.UnitPrice) return "unit_price must be greater than zero and use no more than two decimal places.";
        var source = (input.SellerSource ?? "").Trim().ToLowerInvariant();
        if (source is not ("terminal" or "byahedor")) return "seller_source must be terminal or byahedor.";
        if (source == "byahedor" && string.IsNullOrWhiteSpace(input.ByahedorId)) return "byahedor_id is required for a byahedor source.";
        return null;
    }

    private static MobileListingResponse ToResponse(SaleTransaction sale)
    {
        var item = sale.Items.First();
        return new MobileListingResponse($"TX-{sale.Id:000000}", sale.ReceiptNumber, sale.ClientTransactionId ?? "",
            sale.CustomerId, sale.SaleType, sale.RequestedPaymentType ?? "cash", sale.CashierDecision, item.FishItemId, item.Quantity, item.Unit, item.UnitPrice, item.Amount,
            sale.ListerId, sale.TransactionDate, "saved");
    }
}
