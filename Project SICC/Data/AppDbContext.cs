using Microsoft.EntityFrameworkCore;

namespace Project_SICC.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext() { }
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Client> Clients { get; set; }  // keep this for your code usage

        public DbSet<Contractor> Contractors { get; set; }
        public DbSet<Contract> Contracts { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<ContractAuditEntry> ContractAuditEntries { get; set; }
        public DbSet<SimplifiedSale> SimplifiedSales { get; set; }
        public DbSet<SimplifiedPayment> SimplifiedPayments { get; set; }
        public DbSet<SimplifiedSaleAudit> SimplifiedSaleAuditEntries { get; set; }
        public DbSet<QuarterlyRevenueLimit> QuarterlyRevenueLimits { get; set; }
        public DbSet<Invoice> Invoices { get; set; }
        public DbSet<InvoiceLine> InvoiceLines { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            if (optionsBuilder.IsConfigured) return;
            optionsBuilder.UseNpgsql("Host=localhost;Port=5432;Database=clientdb;Username=postgres;Password=1215");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Keep Clients table excluded from future migrations since it already exists
            modelBuilder.Entity<Client>(entity =>
            {
                entity.ToTable("Clients");
                entity.HasAnnotation("Relational:IsTableExcludedFromMigrations", true);
            });

            modelBuilder.Entity<Contractor>().ToTable("Contractors");
            modelBuilder.Entity<Contractor>().Property(c => c.IssuerLimitsJson).HasColumnType("jsonb");
            modelBuilder.Entity<Contract>().ToTable("Contracts");
            modelBuilder.Entity<Product>().ToTable("Products");
            modelBuilder.Entity<ContractAuditEntry>().ToTable("ContractAuditEntries");
            modelBuilder.Entity<ContractAuditEntry>().HasIndex(e => e.ContractID);
            modelBuilder.Entity<ContractAuditEntry>().HasIndex(e => e.OccurredAt);

            modelBuilder.Entity<Contract>()
                .HasOne(c => c.Contractor)
                .WithMany(ct => ct.Contracts)
                .HasForeignKey(c => c.ContractorID)
                .OnDelete(DeleteBehavior.Restrict);

            SimplifiedLedgerModel.Configure(modelBuilder);
            InvoiceModel.Configure(modelBuilder);
        }
    }
}
