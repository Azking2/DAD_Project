using ListLink.Desktop.Domain;
using Microsoft.EntityFrameworkCore;

namespace ListLink.Desktop.Data;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(TerminalDbContext db, CancellationToken cancellationToken = default)
    {
        await db.Database.MigrateAsync(cancellationToken);
        var fish = new[]
        {
            new FishItem { Id = "FISH-012", Name = "Bangus", DefaultPricePerKg = 185m, DefaultPricePerTub = 1850m },
            new FishItem { Id = "FISH-018", Name = "Tilapia", DefaultPricePerKg = 145m, DefaultPricePerTub = 1450m },
            new FishItem { Id = "FISH-021", Name = "Tamban", DefaultPricePerKg = 120m, DefaultPricePerTub = 1200m },
            new FishItem { Id = "FISH-022", Name = "Matambaka" },
            new FishItem { Id = "FISH-023", Name = "Pusit" },
            new FishItem { Id = "FISH-024", Name = "Marot" },
            new FishItem { Id = "FISH-025", Name = "Hito" },
            new FishItem { Id = "FISH-026", Name = "Budlisan" },
            new FishItem { Id = "FISH-027", Name = "Lapu-lapu" },
            new FishItem { Id = "FISH-028", Name = "Pirit" },
            new FishItem { Id = "FISH-029", Name = "Sapsap" },
            new FishItem { Id = "FISH-030", Name = "Dalagang bukid" },
            new FishItem { Id = "FISH-031", Name = "Tuna" },
            new FishItem { Id = "FISH-032", Name = "Mackerel" },
            new FishItem { Id = "FISH-033", Name = "Galunggong" },
            new FishItem { Id = "FISH-034", Name = "Shrimp" },
        };
        var existingFishIds = await db.FishItems.Select(f => f.Id).ToListAsync(cancellationToken);
        db.FishItems.AddRange(fish.Where(f => !existingFishIds.Contains(f.Id)));
        var staff = new[]
        {
            new Employee { Id = "STAFF-L01", Name = "Demo Lister 01", Role = "lister" },
            new Employee { Id = "STAFF-L02", Name = "Demo Lister 02", Role = "lister" },
            new Employee { Id = "STAFF-L03", Name = "Demo Lister 03", Role = "lister" },
            new Employee { Id = "STAFF-C01", Name = "Demo Cashier 01", Role = "cashier" },
        };
        var existingStaffIds = await db.Employees.Select(e => e.Id).ToListAsync(cancellationToken);
        db.Employees.AddRange(staff.Where(e => !existingStaffIds.Contains(e.Id)));
        await db.SaveChangesAsync(cancellationToken);
        if (await db.Customers.AnyAsync(cancellationToken)) return;

        var buyers = new[]
        {
            new Customer { Id = "BUY-1042", Name = "Demo Buyer 1042", Address = "Bagontaas", ContactNumber = "", CreditVerified = true },
            new Customer { Id = "BUY-1058", Name = "Demo Buyer 1058", Address = "Valencia City", ContactNumber = "", CreditVerified = true },
            new Customer { Id = "BUY-1071", Name = "Demo Buyer 1071", Address = "Valencia City", ContactNumber = "", CreditVerified = false },
        };
        db.AddRange(buyers);
        await db.SaveChangesAsync(cancellationToken);

        var today = DateTime.Today;
        SaleTransaction Sale(string receipt, string buyer, string type, DateTime at, string fishId, decimal qty, string unit, decimal price) => new()
        {
            ReceiptNumber = receipt, CustomerId = buyer, ListerId = "STAFF-L01", SaleType = type, TransactionDate = at,
            Items = [new TransactionItem { FishItemId = fishId, Quantity = qty, Unit = unit, UnitPrice = price }]
        };

        var full = Sale("CF-20261208-1001", "BUY-1042", "wholesale", today.AddHours(2), "FISH-012", 2, "tub", 1900m);
        var partial = Sale("CF-20261208-1002", "BUY-1042", "retail", today.AddHours(3), "FISH-018", 20, "kg", 190m);
        partial.Payments.Add(new PaymentRecord { CashierId = "STAFF-C01", Amount = 3000m, PaidAt = today.AddHours(3).AddMinutes(10), PaymentReference = "DEMO-PAY-1002" });
        var older = Sale("CF-20261207-0998", "BUY-1058", "retail", today.AddDays(-1).AddHours(1), "FISH-012", 4, "kg", 200m);
        var newer = Sale("CF-20261208-0999", "BUY-1058", "wholesale", today.AddHours(1), "FISH-021", 0.5m, "tub", 2400m);
        var latest = Sale("CF-20261208-1000", "BUY-1058", "retail", today.AddHours(1).AddMinutes(20), "FISH-018", 10, "kg", 120m);
        foreach (var credit in new[] { older, newer, latest })
        {
            credit.HandledAt = credit.TransactionDate;
            credit.HandledBy = "STAFF-C01";
        }
        db.Transactions.AddRange(full, partial, older, newer, latest);
        await db.SaveChangesAsync(cancellationToken);
        partial.HandledAt = partial.TransactionDate.AddMinutes(10);
        partial.HandledBy = "STAFF-C01";
        await db.SaveChangesAsync(cancellationToken);
    }
}
