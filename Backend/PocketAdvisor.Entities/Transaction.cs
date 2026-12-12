using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace PocketAdvisor.Entities;

/// <summary>
/// The database entity representing a transaction in the system.
/// </summary>
public class Transaction
{
    /// <summary>
    /// The unique identifier of the transaction.
    /// </summary>
    [Key]
    public Guid Id { get; set; }

    /// <summary>
    /// The occurrence date and time of the transaction.
    /// </summary>
    public required DateTime OccurredAt { get; set; }

    /// <summary>
    /// The identifier of the category to which the transaction belongs.
    /// </summary>
    public required Guid CategoryId { get; set; }

    /// <summary>
    /// The identifier of the account from which the transaction originated.<br />
    /// If <see langword="null" />, the transaction is considered as an income.
    /// </summary>
    public required Guid? FromAccountId { get; set; }

    /// <summary>
    /// The identifier of the account to which the transaction is directed.<br />
    /// If <see langword="null" />, the transaction is considered as an expense.
    /// </summary>
    public required Guid? ToAccountId { get; set; }

    /// <summary>
    /// The number of destination account currency units worth one unit of the source account currency.<br />
    /// If <see langword="null" />, the amount is not converted, because the transaction is not a transfer
    /// between accounts of different currencies.
    /// </summary>
    [Precision(18, 10)]
    public decimal? ExchangeRate { get; set; }

    /// <summary>
    /// The navigational property of the category to which the transaction belongs.
    /// </summary>
    public virtual Category? Category { get; set; }

    /// <summary>
    /// The navigational property of the account from which the transaction originated.
    /// </summary>
    public virtual Account? FromAccount { get; set; }

    /// <summary>
    /// The navigational property of the account to which the transaction is directed.
    /// </summary>
    public virtual Account? ToAccount { get; set; }

    /// <summary>
    /// The navigational property of the connection entities linking this transaction to its items.
    /// </summary>
    public virtual List<TransactionItem>? TransactionItems { get; set; }
}
