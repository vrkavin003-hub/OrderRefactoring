namespace OrderApi.Services.Shipping;

public class IndiaShippingStrategy : IShippingStrategy
{
    private const decimal FreeStandardShippingThreshold = 100m;
    private const decimal StandardFee = 20m;
    private const decimal ExpressFee = 60m;

    public string Country => "IN";

    public decimal CalculateShipping(bool express, decimal subtotal)
    {
        if (express)
        {
            return ExpressFee;
        }

        return subtotal < FreeStandardShippingThreshold ? StandardFee : 0m;
    }
}
