using ListLink.Desktop.Data;
using ListLink.Desktop.Domain;
using ListLink.Desktop.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ListLink.Tests;

public sealed class PaymentServiceTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private IDbContextFactory<TerminalDbContext> _factory = null!;
    private PaymentService _payments = null!;
    private ListingService _listings = null!;

    [Fact]
    public async Task EditedReceiptRequiresAnotherLookup()
    {
        var vm = new ListLink.Desktop.ViewModels.MainViewModel(_listings, _payments);
        vm.ReceiptSearch = "R-1001";
        await vm.SearchReceiptCommand.ExecuteAsync(null);
        vm.ReceiptSearch = "R-1002";
        vm.CashReceivedText = "10";
        await vm.SavePaymentCommand.ExecuteAsync(null);
        Assert.Null(vm.SelectedDetail);
        Assert.Equal(0m, (await _listings.GetListingsAsync("R-1001")).Single().Paid);
    }

    [Theory]
    [InlineData("12,50", 0)]
    [InlineData("12.50", 12.50)]
    [InlineData("1,250.00", 1250)]
    public async Task CashInputUsesUnambiguousGrouping(string input, double expected)
    {
        var vm = new ListLink.Desktop.ViewModels.MainViewModel(_listings, _payments);
        vm.ReceiptSearch = "R-1001";
        await vm.SearchReceiptCommand.ExecuteAsync(null);
        vm.CashReceivedText = input;
        await vm.SavePaymentCommand.ExecuteAsync(null);
        Assert.Equal((decimal)expected, (await _listings.GetListingsAsync("R-1001")).Single().Paid);
    }

    [Fact]
    public async Task FullPaymentKeepsReceiptAfterPaidRowLeavesQueue()
    {
        var vm = new ListLink.Desktop.ViewModels.MainViewModel(_listings, _payments);
        await vm.NavigateCommand.ExecuteAsync("2");
        vm.PaymentListingQuery = "R-1001";
        await WaitUntilAsync(() => vm.SelectedDetail?.Summary.ReceiptNumber == "R-1001");
        vm.CashReceivedText = vm.SelectedDetail!.Summary.Balance.ToString(System.Globalization.CultureInfo.InvariantCulture);
        await vm.SavePaymentCommand.ExecuteAsync(null);
        Assert.Empty(vm.AwaitingPaymentListings);
        Assert.Contains("R-1001", vm.PaymentReceiptText);
        Assert.Contains("Saved", vm.PaymentMessage);
    }

    [Fact]
    public async Task SummaryIgnoresListingFilter()
    {
        var vm = new ListLink.Desktop.ViewModels.MainViewModel(_listings, _payments);
        vm.ListingQuery = "absent";
        await vm.NavigateCommand.ExecuteAsync("1");
        Assert.Empty(vm.Listings);
        await vm.NavigateCommand.ExecuteAsync("4");
        Assert.True(vm.GrossSales > 0);
        Assert.Equal(vm.GrossSales, vm.Listings.Sum(x => x.Total));
    }

    [Fact]
    public async Task ReceiptSearchSelectsMatchingBuyerAndStatusAppliesImmediately()
    {
        var vm = new ListLink.Desktop.ViewModels.MainViewModel(_listings, _payments);
        await vm.NavigateCommand.ExecuteAsync("1");
        vm.ListingQuery = " r-1001 ";
        vm.SearchCommand.Execute(null);
        Assert.Equal("BUY-1042", Assert.Single(vm.Listings).BuyerId);
        Assert.Equal("R-1001", vm.SelectedListing?.ReceiptNumber);
        vm.ListingFilterChoice = "Paid";
        Assert.Empty(vm.Listings);
        Assert.Null(vm.SelectedListing);
        vm.ListingFilterChoice = "All";
        vm.PaymentListingQuery = "previous unrelated receipt";
        await vm.OpenSelectedForPaymentCommand.ExecuteAsync(null);
        Assert.Equal("R-1001", vm.SelectedDetail?.Summary.ReceiptNumber);
    }

    [Fact]
    public async Task CustomerSearchSurvivesRefreshAndCreditSearchClearsOldTender()
    {
        var vm = new ListLink.Desktop.ViewModels.MainViewModel(_listings, _payments);
        await vm.NavigateCommand.ExecuteAsync("5");
        vm.CustomerQuery = " 1058 ";
        await vm.RefreshAllCommand.ExecuteAsync(null);
        Assert.Equal("BUY-1058", Assert.Single(vm.Customers).Id);
        vm.CustomerQuery = "";
        Assert.Equal(3, vm.Customers.Count);
        await vm.NavigateCommand.ExecuteAsync("3");
        vm.CustomerCreditQuery = "1042";
        vm.CreditCashText = "500";
        vm.CustomerCreditQuery = " 1058 ";
        Assert.Equal("BUY-1058", Assert.Single(vm.CreditCustomers).CustomerId);
        Assert.Equal("", vm.CreditCashText);
        Assert.All(vm.CreditListings, row => Assert.Equal("BUY-1058", row.BuyerId));
    }

    [Fact]
    public async Task DashboardDateChoicesFilterRecentListerListings()
    {
        await using (var db = await _factory.CreateDbContextAsync())
        {
            db.Transactions.Add(Sale("R-OLD", "BUY-1042", "retail", DateTime.Today.AddDays(-12), 1m, "kg", 100m));
            await db.SaveChangesAsync();
        }

        var vm = new ListLink.Desktop.ViewModels.MainViewModel(_listings, _payments);
        vm.RecentDateChoice = "All dates";
        await vm.RefreshAllCommand.ExecuteAsync(null);
        Assert.Equal(6, vm.RecentListings.Count);

        vm.RecentDateChoice = "Today";
        Assert.Equal(5, vm.RecentListings.Count);

        vm.RecentDateChoice = "Specific date";
        vm.RecentSpecificDate = new DateTimeOffset(DateTime.Today.AddDays(-12));
        Assert.Equal("R-OLD", Assert.Single(vm.RecentListings).ReceiptNumber);
    }

    [Fact]
    public async Task ReceivePaymentListsUnpaidReceiptsAndLoadsSelectedBuyerWithoutRefresh()
    {
        await _payments.ReceivePaymentAsync("R-2001", 200m, "STAFF-C01");
        var vm = new ListLink.Desktop.ViewModels.MainViewModel(_listings, _payments);
        await vm.NavigateCommand.ExecuteAsync("2");

        Assert.Contains(vm.AwaitingPaymentListings, row => row.ReceiptNumber == "R-2001" && row.Status == "On credit");
        Assert.Equal(3, vm.CreditCustomers.Single(row => row.CustomerId == "BUY-1058").OpenListings);

        vm.PaymentListingFilterChoice = "On credit";
        Assert.Equal("R-2001", Assert.Single(vm.AwaitingPaymentListings).ReceiptNumber);
        await WaitUntilAsync(() => vm.SelectedDetail?.Summary.ReceiptNumber == "R-2001");
        Assert.Equal("Demo Buyer 1058", vm.SelectedDetail!.Summary.BuyerName);

        vm.PaymentListingFilterChoice = "All unpaid";
        vm.SelectedPaymentListing = vm.AwaitingPaymentListings.Single(row => row.ReceiptNumber == "R-2002");
        await WaitUntilAsync(() => vm.SelectedDetail?.Summary.ReceiptNumber == "R-2002");
        Assert.Equal("Demo Buyer 1058", vm.SelectedDetail!.Summary.BuyerName);
    }

    [Fact]
    public async Task CustomerCanBeAddedAndEditedWithoutChangingItsAssignedBuyerId()
    {
        var customers = new CustomerService(_factory);
        var created = await customers.CreateAsync("River Market", "Bagontaas, Valencia City", "09171234567", false);
        Assert.Equal("BUY-1072", created.Id);
        Assert.False(created.CreditVerified);

        var updated = await customers.UpdateAsync(created.Id, "River Market Store", "Poblacion, Valencia City", "09179876543", true);
        Assert.Equal(created.Id, updated.Id);
        Assert.Equal("River Market Store", updated.Name);
        Assert.True(updated.CreditVerified);

        var fromDatabase = (await _listings.GetCustomersAsync("BUY-1072")).Single();
        Assert.Equal("River Market Store", fromDatabase.Name);
        Assert.Equal("09179876543", fromDatabase.ContactNumber);
    }

    private static async Task WaitUntilAsync(Func<bool> predicate)
    {
        for (var attempt = 0; attempt < 100 && !predicate(); attempt++)
            await Task.Delay(20);
        Assert.True(predicate(), "The selected listing detail did not finish loading.");
    }

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<TerminalDbContext>().UseSqlite(_connection).Options;
        _factory = new TestContextFactory(options);
        _payments = new PaymentService(_factory);
        _listings = new ListingService(_factory);
        await using var db = await _factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        await SeedAsync(db);
    }

    public async Task DisposeAsync() => await _connection.DisposeAsync();

    [Fact]
    public async Task ReceivePayment_FullTenderCapsPaymentAndShowsChange()
    {
        var result = await _payments.ReceivePaymentAsync("R-1001", 4000m, "STAFF-C01");

        Assert.Equal(3800m, result.AmountApplied);
        Assert.Equal(200m, result.Change);
        Assert.Equal(0m, result.RemainingBalance);
        Assert.Equal("Paid", (await _listings.GetListingsAsync("R-1001")).Single().Status);
    }

    [Fact]
    public async Task DecideMobileListing_CashRecordsPaymentAndFinalCashierDecision()
    {
        await using (var db = await _factory.CreateDbContextAsync())
        {
            var sale = await db.Transactions.SingleAsync(x => x.ReceiptNumber == "R-1001");
            sale.RequestedPaymentType = "credit";
            sale.CashierDecision = "Pending";
            await db.SaveChangesAsync();
        }

        var outcome = await _payments.DecideMobileListingAsync("R-1001", "cash", 4000m, "STAFF-C01");

        Assert.Equal("cash", outcome.Decision);
        Assert.Equal(3800m, outcome.AmountApplied);
        Assert.Equal(200m, outcome.Change);
        await using var verify = await _factory.CreateDbContextAsync();
        Assert.Equal("Cash", await verify.Transactions.Where(x => x.ReceiptNumber == "R-1001").Select(x => x.CashierDecision).SingleAsync());
        Assert.Single(await verify.Payments.Where(x => x.Transaction.ReceiptNumber == "R-1001").ToListAsync());
    }

    [Fact]
    public async Task DecideMobileListing_CreditApprovesBalanceWithoutRecordingCash()
    {
        await using (var db = await _factory.CreateDbContextAsync())
        {
            var sale = await db.Transactions.SingleAsync(x => x.ReceiptNumber == "R-1002");
            sale.CashierDecision = "Pending";
            await db.SaveChangesAsync();
        }

        var outcome = await _payments.DecideMobileListingAsync("R-1002", "credit", 0m, "STAFF-C01");

        Assert.Equal(3800m, outcome.RemainingBalance);
        await using var verify = await _factory.CreateDbContextAsync();
        Assert.Equal("Credit", await verify.Transactions.Where(x => x.ReceiptNumber == "R-1002").Select(x => x.CashierDecision).SingleAsync());
        Assert.Empty(await verify.Payments.Where(x => x.Transaction.ReceiptNumber == "R-1002").ToListAsync());
        Assert.Equal("On credit", (await _listings.GetListingsAsync("R-1002")).Single().Status);
    }

    [Fact]
    public async Task PendingMobileListingCannotBeCollectedAsCreditBeforeCashierDecision()
    {
        await using (var db = await _factory.CreateDbContextAsync())
        {
            var sale = await db.Transactions.SingleAsync(x => x.ReceiptNumber == "R-1002");
            sale.CashierDecision = "Pending";
            var other = await db.Transactions.SingleAsync(x => x.ReceiptNumber == "R-1001");
            other.CashierDecision = "Pending";
            await db.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<PaymentRuleException>(() => _payments.CollectCreditAsync("BUY-1042", 100m, "STAFF-C01"));
        await using var verify = await _factory.CreateDbContextAsync();
        Assert.Empty(await verify.Payments.ToListAsync());
    }

    [Fact]
    public async Task ReceivePayment_PartialTenderCreatesCreditAndSecondWorkflowClearsIt()
    {
        // Clear the buyer's earlier listing first so the later collection targets R-1002.
        await _payments.ReceivePaymentAsync("R-1001", 3800m, "STAFF-C01");
        var first = await _payments.ReceivePaymentAsync("R-1002", 3000m, "STAFF-C01");
        Assert.Equal(800m, first.RemainingBalance);
        var onCredit = (await _listings.GetListingsAsync("R-1002")).Single();
        Assert.Equal("On credit", onCredit.Status);
        Assert.Equal(800m, onCredit.Balance);

        var later = await _payments.CollectCreditAsync("BUY-1042", 800m, "STAFF-C01");
        Assert.Equal(800m, later.AmountApplied);
        await using var persisted = await _factory.CreateDbContextAsync();
        var recorded = await persisted.Payments.Select(x => new { x.TransactionId, x.Amount }).ToListAsync();
        var targetId = await persisted.Transactions.Where(x => x.ReceiptNumber == "R-1002").Select(x => x.Id).SingleAsync();
        Assert.Contains(recorded, x => x.TransactionId == targetId && x.Amount == 800m);
        Assert.Equal(0m, (await _listings.GetListingsAsync("R-1002")).Single().Balance);
    }

    [Fact]
    public async Task ReceivePayment_RejectsAlreadyPaidListingWithoutSecondPayment()
    {
        await _payments.ReceivePaymentAsync("R-1001", 4000m, "STAFF-C01");
        await Assert.ThrowsAsync<PaymentRuleException>(() => _payments.ReceivePaymentAsync("R-1001", 20m, "STAFF-C01"));

        await using var db = await _factory.CreateDbContextAsync();
        Assert.Equal(1, await db.Payments.CountAsync(x => x.TransactionId == 1));
    }

    [Fact]
    public async Task CollectCredit_AllocatesOldestFirstAndUsesOnePaymentReference()
    {
        var outcome = await _payments.CollectCreditAsync("BUY-1058", 1000m, "STAFF-C01");

        Assert.Equal(2, outcome.Allocations.Count);
        Assert.Equal("R-2001", outcome.Allocations[0].ReceiptNumber);
        Assert.Equal(800m, outcome.Allocations[0].AmountApplied);
        Assert.Equal("R-2002", outcome.Allocations[1].ReceiptNumber);
        Assert.Equal(200m, outcome.Allocations[1].AmountApplied);
        Assert.Equal(1500m, outcome.RemainingBalance);
        Assert.Single(outcome.Allocations.Select(_ => outcome.PaymentReference).Distinct());
    }

    [Fact]
    public async Task CollectCredit_RollsBackEveryWriteIfOnePaymentInsertFails()
    {
        await using (var db = await _factory.CreateDbContextAsync())
        {
            var second = await db.Transactions.SingleAsync(x => x.ReceiptNumber == "R-2002");
            var safeId = second.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var triggerSql = string.Concat("CREATE TRIGGER FailSecondPayment BEFORE INSERT ON Payments WHEN NEW.TransactionId = ", safeId,
                " BEGIN SELECT RAISE(ABORT, 'controlled failure'); END;");
            await db.Database.ExecuteSqlRawAsync(triggerSql);
        }

        await Assert.ThrowsAsync<DbUpdateException>(() => _payments.CollectCreditAsync("BUY-1058", 1000m, "STAFF-C01"));

        await using var verify = await _factory.CreateDbContextAsync();
        Assert.Empty(await verify.Payments.ToListAsync());
        Assert.Equal(800m, await BalanceAsync(verify, "R-2001"));
        Assert.Equal(500m, await BalanceAsync(verify, "R-2002"));
        Assert.Equal(1200m, await BalanceAsync(verify, "R-2003"));
    }

    [Fact]
    public async Task PaymentRowsAndBalancesRemainAfterFreshContextReads()
    {
        await _payments.ReceivePaymentAsync("R-1002", 3000m, "STAFF-C01");
        await using var restartedContext = await _factory.CreateDbContextAsync();
        Assert.Equal(1, await restartedContext.Payments.CountAsync(x => x.Transaction.ReceiptNumber == "R-1002"));
        Assert.Equal(800m, await BalanceAsync(restartedContext, "R-1002"));
    }

    [Fact]
    public async Task InvalidCashAndUnknownReceiptLeaveRecordsUntouched()
    {
        await Assert.ThrowsAsync<PaymentRuleException>(() => _payments.ReceivePaymentAsync("R-1001", -1m, "STAFF-C01"));
        await Assert.ThrowsAsync<PaymentRuleException>(() => _payments.ReceivePaymentAsync("R-9999", 100m, "STAFF-C01"));
        await Assert.ThrowsAsync<PaymentRuleException>(() => _payments.CollectCreditAsync("BUY-1071", 100m, "STAFF-C01"));
        await using var db = await _factory.CreateDbContextAsync();
        Assert.Empty(await db.Payments.ToListAsync());
    }

    private static async Task<decimal> BalanceAsync(TerminalDbContext db, string receipt)
    {
        var sale = await db.Transactions.Include(x => x.Items).Include(x => x.Payments).SingleAsync(x => x.ReceiptNumber == receipt);
        return sale.Items.Sum(x => x.Amount) - sale.Payments.Sum(x => x.Amount);
    }

    private static async Task SeedAsync(TerminalDbContext db)
    {
        db.Customers.AddRange(new Customer { Id = "BUY-1042", Name = "Demo Buyer 1042", CreditVerified = true },
            new Customer { Id = "BUY-1058", Name = "Demo Buyer 1058", CreditVerified = true },
            new Customer { Id = "BUY-1071", Name = "Demo Buyer 1071" });
        db.Employees.AddRange(new Employee { Id = "STAFF-L01", Name = "Demo Lister", Role = "lister" },
            new Employee { Id = "STAFF-C01", Name = "Demo Cashier", Role = "cashier" });
        db.FishItems.AddRange(new FishItem { Id = "FISH-012", Name = "Bangus" }, new FishItem { Id = "FISH-018", Name = "Tilapia" });
        await db.SaveChangesAsync();
        db.Transactions.AddRange(
            Sale("R-1001", "BUY-1042", "wholesale", DateTime.Today.AddHours(1), 2m, "tub", 1900m),
            Sale("R-1002", "BUY-1042", "retail", DateTime.Today.AddHours(2), 20m, "kg", 190m),
            Sale("R-2001", "BUY-1058", "retail", DateTime.Today.AddHours(1), 4m, "kg", 200m),
            Sale("R-2002", "BUY-1058", "retail", DateTime.Today.AddHours(2), 2.5m, "kg", 200m),
            Sale("R-2003", "BUY-1058", "retail", DateTime.Today.AddHours(3), 6m, "kg", 200m));
        await db.SaveChangesAsync();
    }

    private static SaleTransaction Sale(string receipt, string buyer, string type, DateTime date, decimal quantity, string unit, decimal price)
        => new()
        {
            ReceiptNumber = receipt, CustomerId = buyer, ListerId = "STAFF-L01", SaleType = type, TransactionDate = date,
            Items = [new TransactionItem { FishItemId = "FISH-012", Quantity = quantity, Unit = unit, UnitPrice = price }]
        };

    private sealed class TestContextFactory(DbContextOptions<TerminalDbContext> options) : IDbContextFactory<TerminalDbContext>
    {
        public TerminalDbContext CreateDbContext() => new(options);
        public Task<TerminalDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new TerminalDbContext(options));
    }
}
