using Microsoft.EntityFrameworkCore;
using PocketAdvisor.Entities;
using PocketAdvisor.Entities.ValueObjects;

namespace PocketAdvisor.DbContexts;

/// <summary>
/// The database context for the project.
/// </summary>
public sealed class PocketAdvisorDbContext
    : DbContext
{
    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="PocketAdvisorDbContext" /> class,
    /// using the specified options.
    /// </summary>
    /// <param name="options">The options to be used by the context.</param>
    public PocketAdvisorDbContext(DbContextOptions<PocketAdvisorDbContext> options) : base(options) { }

    #endregion

    #region DbSets

    /// <summary>
    /// The database table for the account entities.
    /// </summary>
    public DbSet<Account> Accounts => Set<Account>();

    /// <summary>
    /// The database table for the category entities.
    /// </summary>
    public DbSet<Category> Categories => Set<Category>();

    /// <summary>
    /// The database table for the exchange rate entities.
    /// </summary>
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();

    /// <summary>
    /// The database table for the item entities.
    /// </summary>
    public DbSet<Item> Items => Set<Item>();

    /// <summary>
    /// The database table for the token entities.
    /// </summary>
    public DbSet<Token> Tokens => Set<Token>();

    /// <summary>
    /// The database table for the transaction entities.
    /// </summary>
    public DbSet<Transaction> Transactions => Set<Transaction>();

    /// <summary>
    /// The database table for the transaction and item connection entities.
    /// </summary>
    public DbSet<TransactionItem> TransactionItems => Set<TransactionItem>();

    /// <summary>
    /// The database table for the user entities.
    /// </summary>
    public DbSet<User> Users => Set<User>();

    #endregion

    #region OnModelCreating

    /// <summary>
    /// Configures the model that was discovered by convention from the entity types
    /// exposed in <see cref="DbSet{TEntity}" /> properties on your derived context.
    /// </summary>
    /// <param name="modelBuilder">The builder being used to construct the model for this context.</param>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Account>(entity =>
        {
            entity.HasIndex(a => new { a.Name, a.UserId }).IsUnique();
            entity.HasOne(a => a.User)
                .WithMany(u => u.Accounts)
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasIndex(c => new { c.Name, c.UserId })
                .IsUnique()
                .AreNullsDistinct(false);
            entity.HasOne(c => c.User)
                .WithMany(u => u.Categories)
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExchangeRate>(entity =>
        {
            entity.HasKey(er => new { er.Base, er.Target, er.Date });
        });

        modelBuilder.Entity<Item>(entity =>
        {
            entity.HasIndex(i => new { i.Name, i.UserId }).IsUnique();
            entity.HasOne(i => i.User)
                .WithMany(u => u.Items)
                .HasForeignKey(i => i.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Token>(entity =>
        {
            entity.HasIndex(t => t.Hash).IsUnique();
            entity.HasOne(t => t.User)
                .WithMany(u => u.Tokens)
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Transaction>(entity =>
        {
            entity.HasOne(t => t.Category)
                .WithMany(c => c.Transactions)
                .HasForeignKey(t => t.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(t => t.FromAccount)
                .WithMany(a => a.OutgoingTransactions)
                .HasForeignKey(t => t.FromAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(t => t.ToAccount)
                .WithMany(a => a.IncomingTransactions)
                .HasForeignKey(t => t.ToAccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TransactionItem>(entity =>
        {
            entity.HasKey(ti => new { ti.TransactionId, ti.ItemId });
            entity.HasOne(ti => ti.Transaction)
                .WithMany(t => t.TransactionItems)
                .HasForeignKey(ti => ti.TransactionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(ti => ti.Item)
                .WithMany(i => i.TransactionItems)
                .HasForeignKey(ti => ti.ItemId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.OwnsOne(ti => ti.Amount, ti =>
            {
                ti.Property(a => a.Value).HasColumnName(
                    nameof(TransactionItem.Amount) + nameof(Quantity.Value)
                );

                ti.Property(a => a.Unit).HasColumnName(
                    nameof(TransactionItem.Amount) + nameof(Quantity.Unit)
                );
            });
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.Email).IsUnique();
        });
    }

    #endregion
}
