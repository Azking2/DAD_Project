using ListLink.Desktop.Domain;
using Microsoft.EntityFrameworkCore;

namespace ListLink.Desktop.Data;

public sealed class TerminalDbContext(DbContextOptions<TerminalDbContext> options) : DbContext(options)
{
    public DbSet<Correction> Corrections => Set<Correction>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<FishItem> FishItems => Set<FishItem>();
    public DbSet<SaleTransaction> Transactions => Set<SaleTransaction>();
    public DbSet<TransactionItem> TransactionItems => Set<TransactionItem>();
    public DbSet<PaymentRecord> Payments => Set<PaymentRecord>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Customer>().HasKey(x => x.Id);
        model.Entity<Employee>().HasKey(x => x.Id);
        model.Entity<FishItem>().HasKey(x => x.Id);

        model.Entity<SaleTransaction>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.ReceiptNumber).IsUnique();
            entity.HasIndex(x => x.ClientTransactionId).IsUnique();
            entity.Property(x => x.ReceiptNumber).HasMaxLength(48).IsRequired();
            entity.Property(x => x.SaleType).HasMaxLength(16).IsRequired();
            entity.Property(x => x.RequestedPaymentType).HasMaxLength(16);
            entity.Property(x => x.CashierDecision).HasMaxLength(16);
            entity.Property(x => x.SellerSource).HasMaxLength(24).IsRequired();
            entity.Property(x => x.ByahedorId).HasMaxLength(80);
            entity.HasOne(x => x.Customer).WithMany(x => x.Transactions).HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Lister).WithMany().HasForeignKey(x => x.ListerId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<TransactionItem>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Quantity).HasPrecision(12, 3);
            entity.Property(x => x.UnitPrice).HasPrecision(12, 2);
            entity.Property(x => x.Unit).HasMaxLength(12).IsRequired();
            entity.HasOne(x => x.Transaction).WithMany(x => x.Items).HasForeignKey(x => x.TransactionId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.FishItem).WithMany().HasForeignKey(x => x.FishItemId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<PaymentRecord>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Amount).HasPrecision(12, 2);
            entity.Property(x => x.PaymentReference).HasMaxLength(48).IsRequired();
            entity.HasIndex(x => x.PaymentReference);
            entity.HasOne(x => x.Transaction).WithMany(x => x.Payments).HasForeignKey(x => x.TransactionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Cashier).WithMany().HasForeignKey(x => x.CashierId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
