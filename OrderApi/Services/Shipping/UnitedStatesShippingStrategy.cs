namespace OrderApi.Services.Shipping;

public class UnitedStatesShippingStrategy : IShippingStrategy
{
    private const decimal ReducedExpressShippingThreshold = 1000m;
    private const decimal StandardFee = 55m;
    private const decimal ExpressFee = 120m;
    private const decimal ReducedExpressFee = 80m;

    public string Country => "US";

    public decimal CalculateShipping(bool express, decimal subtotal)
    {
        if (!express)
        {
            return StandardFee;
        }

        return subtotal < ReducedExpressShippingThreshold ? ExpressFee : ReducedExpressFee;
    }
}
