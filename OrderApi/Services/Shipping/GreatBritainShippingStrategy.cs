namespace OrderApi.Services.Shipping;

public class GreatBritainShippingStrategy : IShippingStrategy
{
    private const decimal ReducedExpressShippingThreshold = 1000m;
    private const decimal StandardFee = 50m;
    private const decimal ExpressFee = 110m;
    private const decimal ReducedExpressFee = 75m;

    public string Country => "GB";

    public decimal CalculateShipping(bool express, decimal subtotal)
    {
        if (!express)
        {
            return StandardFee;
        }

        return subtotal < ReducedExpressShippingThreshold ? ExpressFee : ReducedExpressFee;
    }
}
