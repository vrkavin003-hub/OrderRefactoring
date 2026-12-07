namespace OrderApi.Services.Shipping;

public interface IShippingStrategy
{
    // The uppercase country code this strategy handles, such as "IN".
    string Country { get; }

    decimal CalculateShipping(bool express, decimal subtotal);
}
