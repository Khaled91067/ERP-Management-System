namespace ERP.Domain.Shared.ValueObjects;

using System.Globalization;

using ERP.Domain.Shared.Constants;

public class Money : ValueObject
{
    public const string DefaultCurrency = CurrencyConstants.DefaultCurrency;

    public decimal Amount { get; }
    public string Currency { get; } = DefaultCurrency;

    public Money(decimal amount)
    {
        if (amount < 0)
            throw new BusinessRuleValidationException("Money amount cannot be negative.");

        Amount = amount;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Amount;
    }

    public override string ToString() => Amount.ToString("G", CultureInfo.InvariantCulture);

    public static Money operator +(Money left, Money right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        return new Money(left.Amount + right.Amount);
    }

    public static Money operator -(Money left, Money right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        return new Money(left.Amount - right.Amount);
    }

    public static Money operator *(Money left, decimal multiplier)
    {
        ArgumentNullException.ThrowIfNull(left);

        return new Money(left.Amount * multiplier);
    }

    public static Money operator *(decimal multiplier, Money right)
    {
        ArgumentNullException.ThrowIfNull(right);

        return new Money(multiplier * right.Amount);
    }
}
