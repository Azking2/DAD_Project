using System.Net;
using ListLink.Desktop.Services;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using ListLink.Desktop.Api;
using ListLink.Desktop.Data;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ListLink.Tests;

public sealed class MobileApiIntegrationTests
{
    [Fact]
    public async Task MobileListing_IsAuthenticated_Idempotent_AndPersistedForDesktop()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"listlink-api-{Guid.NewGuid():N}.db");
        var previousKey = Environment.GetEnvironmentVariable("LISTLINK_MOBILE_API_KEY");
        const string apiKey = "local-test-only-key";
        Environment.SetEnvironmentVariable("LISTLINK_MOBILE_API_KEY", apiKey);

        try
        {
            var options = new DbContextOptionsBuilder<TerminalDbContext>()
                .UseSqlite($"Data Source={databasePath};Default Timeout=15")
                .Options;
            await using (var seed = new TerminalDbContext(options))
                await DatabaseInitializer.InitializeAsync(seed);

            await using var app = await MobileApiHost.StartAsync(databasePath, "http://127.0.0.1:0");
            var server = app.Services.GetRequiredService<IServer>();
            var address = server.Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var authorized = new HttpClient { BaseAddress = new Uri(address) };
            authorized.DefaultRequestHeaders.Add("X-ListLink-Api-Key", apiKey);
            using var unauthorized = new HttpClient { BaseAddress = new Uri(address) };

            Assert.Equal(HttpStatusCode.Unauthorized,
                (await unauthorized.GetAsync("/api/v1/mobile/buyers")).StatusCode);
            var buyers = await authorized.GetFromJsonAsync<List<BuyerRow>>("/api/v1/mobile/buyers");
            var fish = await authorized.GetFromJsonAsync<List<FishRow>>("/api/v1/mobile/fish-items");
            Assert.Contains(buyers!, x => x.BuyerId == "BUY-1042");
            Assert.Contains(fish!, x => x.FishItemId == "FISH-012");

            await using (var addCustomer = new TerminalDbContext(options))
            {
                addCustomer.Customers.Add(new ListLink.Desktop.Domain.Customer
                {
                    Id = "BUY-1072", Name = "New Demo Buyer", Address = "Bagontaas",
                    ContactNumber = "09171234567", CreditVerified = false
                });
                await addCustomer.SaveChangesAsync();
            }
            buyers = await authorized.GetFromJsonAsync<List<BuyerRow>>("/api/v1/mobile/buyers");
            Assert.Contains(buyers!, x => x.BuyerId == "BUY-1072");

            var clientId = Guid.NewGuid().ToString();
            var listing = new
            {
                client_transaction_id = clientId,
                buyer_id = "BUY-1042",
                lister_id = "STAFF-L01",
                sale_type = "retail",
                fish_item_id = "FISH-012",
                quantity = 3.5m,
                unit = "kg",
                unit_price = 200m,
                seller_source = "terminal",
                byahedor_id = (string?)null
            };

            using var created = await authorized.PostAsJsonAsync("/api/v1/mobile/listings", listing);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var saved = await created.Content.ReadFromJsonAsync<SavedListing>();
            Assert.NotNull(saved);
            Assert.Equal(clientId, saved!.ClientTransactionId);
            Assert.StartsWith("CF-", saved.ReceiptNumber);
            Assert.Equal("saved", saved.Status);

            using var retry = await authorized.PostAsJsonAsync("/api/v1/mobile/listings", listing);
            Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
            var retried = await retry.Content.ReadFromJsonAsync<SavedListing>();
            Assert.Equal(saved.ReceiptNumber, retried!.ReceiptNumber);

            var differentListing = new
            {
                client_transaction_id = clientId,
                buyer_id = "BUY-1042",
                lister_id = "STAFF-L01",
                sale_type = "retail",
                fish_item_id = "FISH-012",
                quantity = 3.5m,
                unit = "kg",
                unit_price = 201m,
                seller_source = "terminal",
                byahedor_id = (string?)null
            };
            using var conflict = await authorized.PostAsJsonAsync("/api/v1/mobile/listings", differentListing);
            Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

            var historyPath = "/api/v1/mobile/listings?lister=STAFF-L01";
            Assert.Equal(HttpStatusCode.Unauthorized, (await unauthorized.GetAsync(historyPath)).StatusCode);
            var history = await authorized.GetFromJsonAsync<List<SavedListing>>(historyPath);
            Assert.Contains(history!, row => row.ReceiptNumber == saved.ReceiptNumber);
            Assert.Empty((await authorized.GetFromJsonAsync<List<SavedListing>>("/api/v1/mobile/listings?lister=other"))!);

            var change = new CorrectionInput(saved.ReceiptNumber, "STAFF-L01", "quantity", "4", "Quantity checked against receipt");
            Assert.Equal(HttpStatusCode.Unauthorized, (await unauthorized.PostAsJsonAsync("/api/v1/mobile/corrections", change)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await authorized.PostAsJsonAsync("/api/v1/mobile/corrections", change with { Replacement = "-2" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await authorized.PostAsJsonAsync("/api/v1/mobile/corrections", change)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await authorized.PostAsJsonAsync("/api/v1/mobile/corrections", change)).StatusCode);

            await using var desktopRead = new TerminalDbContext(options);
            var persisted = await desktopRead.Transactions.AsNoTracking()
                .Include(x => x.Items)
                .SingleAsync(x => x.ClientTransactionId == clientId);
            Assert.Equal(saved.ReceiptNumber, persisted.ReceiptNumber);
            Assert.Equal("BUY-1042", persisted.CustomerId);
            Assert.Equal("STAFF-L01", persisted.ListerId);
            Assert.Equal("terminal", persisted.SellerSource);
            Assert.Equal(1, await desktopRead.Transactions.CountAsync(x => x.ClientTransactionId == clientId));
            Assert.Equal(3.5m, Assert.Single(persisted.Items).Quantity);
            Assert.Equal(200m, persisted.Items.Single().UnitPrice);
            var previousAdmin = Environment.GetEnvironmentVariable("LISTLINK_ADMIN_KEY");
            Environment.SetEnvironmentVariable("LISTLINK_ADMIN_KEY", "review-test");
            try
            {
                var pending = await desktopRead.Corrections.AsNoTracking().SingleAsync();
                Assert.Equal("3.5", pending.Original);
                await Assert.ThrowsAsync<PaymentRuleException>(() => CorrectionService.ReviewAsync(desktopRead, pending.Id, true, "wrong"));
                await CorrectionService.ReviewAsync(desktopRead, pending.Id, true, "review-test");
                await Assert.ThrowsAsync<PaymentRuleException>(() => CorrectionService.ReviewAsync(desktopRead, pending.Id, false, "review-test"));
                var approved = await desktopRead.Corrections.AsNoTracking().SingleAsync();
                Assert.Equal("Approved", approved.Status);
                Assert.Equal(Environment.UserName, approved.ReviewedBy);
                Assert.NotNull(approved.ReviewedAt);
                Assert.Equal(4m, (await desktopRead.TransactionItems.AsNoTracking().SingleAsync(i => i.TransactionId == persisted.Id)).Quantity);
                using var afterCorrection = await authorized.PostAsJsonAsync("/api/v1/mobile/listings", listing);
                Assert.Equal(HttpStatusCode.OK, afterCorrection.StatusCode);
                var second = await CorrectionService.RequestAsync(desktopRead, change with { Replacement = "5" });
                await CorrectionService.ReviewAsync(desktopRead, second.Id, false, "review-test");
                Assert.Equal("Rejected", second.Status);

                var multi = new MobileListingRequest
                {
                    ClientTransactionId = Guid.NewGuid().ToString(), BuyerId = "BUY-1042",
                    ListerId = "STAFF-L02", SaleType = "mixed", PaymentPlan = "credit",
                    Items = [new() { FishItemId = "FISH-012", Quantity = 0.125m, Unit = "kg", UnitPrice = 1m },
                             new() { FishItemId = "FISH-018", Quantity = 0.125m, Unit = "tub", UnitPrice = 1m }]
                };
                using var savedMulti = await authorized.PostAsJsonAsync("/api/v1/mobile/listings", multi);
                Assert.Equal(HttpStatusCode.Created, savedMulti.StatusCode);
                var info = await savedMulti.Content.ReadFromJsonAsync<MobileListingResponse>();
                Assert.Equal(0.26m, info!.Amount);
                var multiHistory = await authorized.GetFromJsonAsync<System.Text.Json.JsonElement[]>("/api/v1/mobile/listings?lister=STAFF-L02");
                var mobileRecord = Assert.Single(multiHistory!);
                Assert.Equal("credit", mobileRecord.GetProperty("payment_plan").GetString());
                var targetId = mobileRecord.GetProperty("items")[1].GetProperty("item_id").GetInt64();
                var changeLine = new CorrectionInput(info.ReceiptNumber, "STAFF-L02", "quantity", "2", "Second line count", targetId);
                Assert.Equal(HttpStatusCode.OK, (await authorized.PostAsJsonAsync("/api/v1/mobile/corrections", changeLine)).StatusCode);
                var lineRequest = await desktopRead.Corrections.AsNoTracking().SingleAsync(c => c.TransactionItemId == targetId);
                await CorrectionService.ReviewAsync(desktopRead, lineRequest.Id, true, "review-test");
                var updatedLines = await desktopRead.TransactionItems.AsNoTracking()
                    .Where(i => i.Transaction.ReceiptNumber == info.ReceiptNumber).OrderBy(i => i.Id).ToListAsync();
                Assert.Equal(0.125m, updatedLines[0].Quantity);
                Assert.Equal(2m, updatedLines[1].Quantity);
                Assert.Equal(HttpStatusCode.OK, (await authorized.PostAsJsonAsync("/api/v1/mobile/listings", multi)).StatusCode);
            }
            finally { Environment.SetEnvironmentVariable("LISTLINK_ADMIN_KEY", previousAdmin); }
        }
        finally
        {
            Environment.SetEnvironmentVariable("LISTLINK_MOBILE_API_KEY", previousKey);
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath)) File.Delete(databasePath);
        }
    }

    private sealed record BuyerRow([property: JsonPropertyName("buyer_id")] string BuyerId);
    private sealed record FishRow([property: JsonPropertyName("fish_item_id")] string FishItemId);
    private sealed record SavedListing(
        [property: JsonPropertyName("client_transaction_id")] string ClientTransactionId,
        [property: JsonPropertyName("receipt_number")] string ReceiptNumber,
        [property: JsonPropertyName("status")] string Status);
}
