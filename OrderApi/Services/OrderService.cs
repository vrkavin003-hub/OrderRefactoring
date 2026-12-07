using OrderApi.Models;
using OrderApi.Repositories;
using OrderApi.Requests;
using OrderApi.Responses;

namespace OrderApi.Services;

public class OrderService(IOrderRepository repository) : IOrderService
{
    private const int MaxReferenceLength = 30;
    private const int MaxItems = 25;
    private const int MinQuantity = 1;
    private const int MaxQuantity = 100;
    private const decimal MaxUnitPrice = 10000m;
    private const int MoneyDecimalPlaces = 2;

    private const decimal DiscountThreshold = 500m;
    private const int LoyaltyOrderCount = 3;
    private const decimal StandardDiscountRate = 0.05m;
    private const decimal LoyaltyDiscountRate = 0.10m;

    private const string India = "IN";
    private const string UnitedStates = "US";
    private const string GreatBritain = "GB";
    private const decimal IndiaFreeStandardShippingThreshold = 100m;
    private const decimal ReducedExpressShippingThreshold = 1000m;
    private const decimal IndiaStandardFee = 20m;
    private const decimal IndiaExpressFee = 60m;
    private const decimal UnitedStatesStandardFee = 55m;
    private const decimal UnitedStatesExpressFee = 120m;
    private const decimal UnitedStatesReducedExpressFee = 80m;
    private const decimal GreatBritainStandardFee = 50m;
    private const decimal GreatBritainExpressFee = 110m;
    private const decimal GreatBritainReducedExpressFee = 75m;

    public async Task<OrderCreationResult> CreateAsync(CreateOrderRequest? request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return new OrderCreationResult.Invalid("body", "An order is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Reference))
        {
            return new OrderCreationResult.Invalid("reference", "A reference is required.");
        }

        var reference = request.Reference.Trim().ToUpperInvariant();
        if (reference.Length > MaxReferenceLength)
        {
            return new OrderCreationResult.Invalid("reference", $"The reference cannot exceed {MaxReferenceLength} characters.");
        }

        if (string.IsNullOrWhiteSpace(request.CustomerEmail) || !request.CustomerEmail.Contains('@'))
        {
            return new OrderCreationResult.Invalid("customerEmail", "Enter a customer email address.");
        }

        var customerEmail = request.CustomerEmail.Trim().ToLowerInvariant();
        var country = request.Country?.Trim().ToUpperInvariant();
        if (country is not (India or UnitedStates or GreatBritain))
        {
            return new OrderCreationResult.Invalid("country", "Use IN, US, or GB as the shipping country.");
        }

        var items = request.Items;
        if (items is null || items.Count == 0)
        {
            return new OrderCreationResult.Invalid("items", "Add at least one item.");
        }

        if (items.Count > MaxItems)
        {
            return new OrderCreationResult.Invalid("items", $"An order can have at most {MaxItems} items.");
        }

        if (await repository.ReferenceExistsAsync(reference, cancellationToken))
        {
            return new OrderCreationResult.DuplicateReference();
        }

        var lines = new List<OrderLine>(items.Count);
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (item is null || string.IsNullOrWhiteSpace(item.Sku))
            {
                return new OrderCreationResult.Invalid($"items[{index}].sku", "Each item needs a SKU.");
            }

            if (item.Quantity < MinQuantity || item.Quantity > MaxQuantity)
            {
                return new OrderCreationResult.Invalid($"items[{index}].quantity", $"Quantity must be between {MinQuantity} and {MaxQuantity}.");
            }

            if (item.UnitPrice <= 0 || item.UnitPrice > MaxUnitPrice)
            {
                return new OrderCreationResult.Invalid($"items[{index}].unitPrice", $"Enter a unit price greater than 0 and at most {MaxUnitPrice}.");
            }

            lines.Add(new OrderLine
            {
                Sku = item.Sku.Trim().ToUpperInvariant(),
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                LineTotal = RoundMoney(item.UnitPrice * item.Quantity)
            });
        }

        var previousOrderCount = await repository.CountOrdersForEmailAsync(customerEmail, cancellationToken);
        var subtotal = lines.Sum(line => line.LineTotal);
        var discount = CalculateDiscount(subtotal, previousOrderCount);
        var shipping = CalculateShipping(country, request.Express, subtotal);
        var order = new Order
        {
            Reference = reference,
            CustomerEmail = customerEmail,
            Country = country,
            Express = request.Express,
            Subtotal = subtotal,
            Discount = discount,
            Shipping = shipping,
            Total = subtotal - discount + shipping,
            CreatedAtUtc = DateTime.UtcNow,
            Lines = lines
        };

        if (!await repository.TryAddAsync(order, cancellationToken))
        {
            return new OrderCreationResult.DuplicateReference();
        }

        var responseItems = order.Lines.Select(line =>
            new OrderLineResponse(line.Sku, line.Quantity, line.UnitPrice, line.LineTotal)).ToArray();

        return new OrderCreationResult.Created(new OrderResponse(
            order.Id, order.Reference, order.CustomerEmail, order.Country, order.Express,
            order.Subtotal, order.Discount, order.Shipping, order.Total, order.CreatedAtUtc, responseItems));
    }

    private static decimal CalculateDiscount(decimal subtotal, int previousOrderCount)
    {
        if (subtotal < DiscountThreshold)
        {
            return 0m;
        }

        var rate = previousOrderCount >= LoyaltyOrderCount ? LoyaltyDiscountRate : StandardDiscountRate;
        return RoundMoney(subtotal * rate);
    }

    private static decimal CalculateShipping(string country, bool express, decimal subtotal) => (country, express) switch
    {
        (India, false) => subtotal < IndiaFreeStandardShippingThreshold ? IndiaStandardFee : 0m,
        (India, true) => IndiaExpressFee,
        (UnitedStates, false) => UnitedStatesStandardFee,
        (UnitedStates, true) => subtotal < ReducedExpressShippingThreshold ? UnitedStatesExpressFee : UnitedStatesReducedExpressFee,
        (GreatBritain, false) => GreatBritainStandardFee,
        (GreatBritain, true) => subtotal < ReducedExpressShippingThreshold ? GreatBritainExpressFee : GreatBritainReducedExpressFee,
        _ => throw new ArgumentOutOfRangeException(nameof(country))
    };

    private static decimal RoundMoney(decimal amount) => Math.Round(amount, MoneyDecimalPlaces, MidpointRounding.AwayFromZero);
}
