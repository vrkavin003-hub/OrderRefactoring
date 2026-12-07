using OrderApi.Models;
using OrderApi.Repositories;
using OrderApi.Requests;
using OrderApi.Responses;
using OrderApi.Services.Shipping;

namespace OrderApi.Services;

public class OrderService(IOrderRepository repository, IEnumerable<IShippingStrategy> shippingStrategies) : IOrderService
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

    // The registered strategies decide which countries are supported, in registration order.
    private readonly IReadOnlyList<IShippingStrategy> shippingStrategies = shippingStrategies.ToList();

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
        var shippingStrategy = shippingStrategies.FirstOrDefault(strategy => strategy.Country == country);
        if (shippingStrategy is null)
        {
            return new OrderCreationResult.Invalid("country", $"Use {DescribeSupportedCountries()} as the shipping country.");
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
        var shipping = shippingStrategy.CalculateShipping(request.Express, subtotal);
        var order = new Order
        {
            Reference = reference,
            CustomerEmail = customerEmail,
            Country = shippingStrategy.Country,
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

    // Builds "IN, US, or GB" from the registered strategies.
    private string DescribeSupportedCountries()
    {
        var countries = shippingStrategies.Select(strategy => strategy.Country).ToList();
        return countries.Count switch
        {
            0 => "a supported country",
            1 => countries[0],
            2 => $"{countries[0]} or {countries[1]}",
            _ => $"{string.Join(", ", countries.Take(countries.Count - 1))}, or {countries[^1]}"
        };
    }

    private static decimal RoundMoney(decimal amount) => Math.Round(amount, MoneyDecimalPlaces, MidpointRounding.AwayFromZero);
}
