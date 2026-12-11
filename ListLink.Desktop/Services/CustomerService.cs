using ListLink.Desktop.Data;
using ListLink.Desktop.Domain;
using Microsoft.EntityFrameworkCore;

namespace ListLink.Desktop.Services;

public sealed class CustomerService(IDbContextFactory<TerminalDbContext> contextFactory)
{
    public async Task<Customer> CreateAsync(string name, string address, string contactNumber, bool creditVerified,
        CancellationToken cancellationToken = default)
    {
        Validate(name, address, contactNumber);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var ids = await db.Customers.AsNoTracking().Select(x => x.Id).ToListAsync(cancellationToken);
        var nextId = ids.Select(ParseSequence).DefaultIfEmpty(1000).Max() + 1;
        string id;
        do { id = $"BUY-{nextId++:D4}"; }
        while (ids.Contains(id, StringComparer.OrdinalIgnoreCase));

        var customer = new Customer
        {
            Id = id,
            Name = name.Trim(),
            Address = address.Trim(),
            ContactNumber = contactNumber.Trim(),
            CreditVerified = creditVerified
        };
        db.Customers.Add(customer);
        await db.SaveChangesAsync(cancellationToken);
        return customer;
    }

    public async Task<Customer> UpdateAsync(string id, string name, string address, string contactNumber, bool creditVerified,
        CancellationToken cancellationToken = default)
    {
        Validate(name, address, contactNumber);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new InvalidOperationException("Customer no longer exists. Refresh the list and try again.");
        customer.Name = name.Trim();
        customer.Address = address.Trim();
        customer.ContactNumber = contactNumber.Trim();
        customer.CreditVerified = creditVerified;
        await db.SaveChangesAsync(cancellationToken);
        return customer;
    }

    private static int ParseSequence(string id)
        => id.StartsWith("BUY-", StringComparison.OrdinalIgnoreCase)
           && int.TryParse(id.AsSpan(4), out var number) ? number : 1000;

    private static void Validate(string name, string address, string contactNumber)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Enter the customer's name.");
        if (name.Trim().Length > 120) throw new ArgumentException("Customer name must be 120 characters or fewer.");
        if (address.Trim().Length > 200) throw new ArgumentException("Address must be 200 characters or fewer.");
        if (contactNumber.Trim().Length > 32) throw new ArgumentException("Contact number must be 32 characters or fewer.");
    }
}
