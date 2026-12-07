using Microsoft.AspNetCore.Mvc;
using OrderApi.Controllers;
using OrderApi.Models;
using OrderApi.Repositories;
using OrderApi.Requests;
using OrderApi.Services;
using OrderApi.Services.Shipping;
using Xunit;

namespace OrderApi.Tests;

public class OrderServiceTests
{
    private static readonly IShippingStrategy[] ShippingStrategies =
    [
        new IndiaShippingStrategy(),
        new UnitedStatesShippingStrategy(),
        new GreatBritainShippingStrategy()
    ];

    [Fact]
    public async Task Create_IncludesBothItemsInSubtotalAndTotal()
    {
        var repository = new FakeOrderRepository();
        var service = new OrderService(repository, ShippingStrategies);

        var result = await service.CreateAsync(OrderRequests.StandardIndiaOrder(), TestContext.Current.CancellationToken);

        var order = Assert.IsType<OrderCreationResult.Created>(result).Order;
        Assert.Equal((170m, 170m, 2), (order.Subtotal, order.Total, order.Items.Count));
        Assert.Equal(2, Assert.Single(repository.SavedOrders).Lines.Count);
    }
    [Fact]
    public async Task Create_NegativeQuantityOnSecondItem_ReturnsValidationErrorWithoutSaving()
    {
        var repository = new FakeOrderRepository();
        var request = OrderRequests.StandardIndiaOrder();
        request.Items![1]!.Quantity = -5;

        var result = await new OrderService(repository, ShippingStrategies).CreateAsync(request, TestContext.Current.CancellationToken);

        Assert.Empty(repository.SavedOrders);
        var invalid = Assert.IsType<OrderCreationResult.Invalid>(result);
        Assert.Equal("items[1].quantity", invalid.Field);
        Assert.Equal("Quantity must be between 1 and 100.", invalid.Message);
    }

    [Fact]
    public async Task Create_UnsupportedCountry_ReturnsValidationErrorWithoutTouchingRepository()
    {
        var repository = new FakeOrderRepository();
        var request = OrderRequests.StandardIndiaOrder();
        request.Country = "FR";

        var result = await new OrderService(repository, ShippingStrategies).CreateAsync(request, TestContext.Current.CancellationToken);

        var invalid = Assert.IsType<OrderCreationResult.Invalid>(result);
        Assert.Equal("country", invalid.Field);
        Assert.Equal("Use IN, US, or GB as the shipping country.", invalid.Message);
        Assert.Empty(repository.Tokens);
        Assert.Empty(repository.SavedOrders);
    }

    [Fact]
    public async Task Create_CountryWithoutRegisteredStrategy_IsRejectedUsingOnlyRegisteredCountries()
    {
        var repository = new FakeOrderRepository();
        var request = OrderRequests.StandardIndiaOrder();
        request.Country = "US";

        var result = await new OrderService(repository, [new IndiaShippingStrategy()]).CreateAsync(request, TestContext.Current.CancellationToken);

        var invalid = Assert.IsType<OrderCreationResult.Invalid>(result);
        Assert.Equal("country", invalid.Field);
        Assert.Equal("Use IN as the shipping country.", invalid.Message);
        Assert.Empty(repository.SavedOrders);
    }

    [Fact]
    public async Task Create_NullCustomerEmail_ReturnsValidationErrorWithoutSaving()
    {
        var repository = new FakeOrderRepository();
        var service = new OrderService(repository, ShippingStrategies);

        var result = await service.CreateAsync(OrderRequests.StandardIndiaOrder(email: null), TestContext.Current.CancellationToken);

        Assert.Empty(repository.SavedOrders);
        var invalid = Assert.IsType<OrderCreationResult.Invalid>(result);
        Assert.Equal("customerEmail", invalid.Field);
        Assert.Equal("Enter a customer email address.", invalid.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    [InlineData(-1)]
    public async Task Create_OutOfRangeQuantityOnFirstItem_ReturnsValidationErrorWithoutSaving(int quantity)
    {
        var repository = new FakeOrderRepository();
        var service = new OrderService(repository, ShippingStrategies);

        var result = await service.CreateAsync(OrderRequests.StandardIndiaOrder(firstQuantity: quantity), TestContext.Current.CancellationToken);

        Assert.Empty(repository.SavedOrders);
        var invalid = Assert.IsType<OrderCreationResult.Invalid>(result);
        Assert.Equal("items[0].quantity", invalid.Field);
        Assert.Equal("Quantity must be between 1 and 100.", invalid.Message);
    }

    [Theory]
    [InlineData(1, 120)]
    [InlineData(100, 12000)]
    public async Task Create_SingleItemAtQuantityBoundary_IncludesTheItem(int quantity, int expectedSubtotal)
    {
        var repository = new FakeOrderRepository();
        var service = new OrderService(repository, ShippingStrategies);
        var request = OrderRequests.StandardIndiaOrder(firstQuantity: quantity);
        request.Items!.RemoveAt(1);

        var result = await service.CreateAsync(request, TestContext.Current.CancellationToken);

        var order = Assert.IsType<OrderCreationResult.Created>(result).Order;
        Assert.Equal((decimal)expectedSubtotal, order.Subtotal);
        Assert.Equal(quantity, Assert.Single(order.Items).Quantity);
        Assert.Equal(quantity, Assert.Single(Assert.Single(repository.SavedOrders).Lines).Quantity);
    }

    [Fact]
    public async Task Post_ForwardsRequestCancellationTokenToEveryRepositoryCall()
    {
        var repository = new FakeOrderRepository();
        var controller = new OrderController(new OrderService(repository, ShippingStrategies));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var result = await controller.Post(OrderRequests.StandardIndiaOrder(), cancellation.Token);

        Assert.Equal(201, Assert.IsType<ObjectResult>(result.Result).StatusCode);
        Assert.Equal(new[] { cancellation.Token, cancellation.Token, cancellation.Token }, repository.Tokens);
    }

    [Theory]
    [InlineData("IN", 49999, 3, 0)]
    [InlineData("IN", 50000, 2, 2500)]
    [InlineData("IN", 50000, 3, 5000)]
    [InlineData("US", 50000, 2, 2500)]
    [InlineData("US", 50000, 3, 5000)]
    [InlineData("GB", 50010, 2, 2501)]
    public async Task Create_PreservesDiscountAndRounding(string country, int subtotalCents, int previousOrders, int discountCents)
    {
        var repository = new FakeOrderRepository { PreviousOrders = previousOrders };
        var request = OrderRequests.StandardIndiaOrder(email: "  Student@Example.com  ");
        request.Country = country;
        request.Items = [new CreateOrderLineRequest { Sku = "BOOK", Quantity = 1, UnitPrice = subtotalCents / 100m }];

        var result = await new OrderService(repository, ShippingStrategies).CreateAsync(request, TestContext.Current.CancellationToken);

        var order = Assert.IsType<OrderCreationResult.Created>(result).Order;
        Assert.Equal(discountCents / 100m, order.Discount);
        Assert.Equal(order.Subtotal - order.Discount + order.Shipping, order.Total);
        Assert.Equal("student@example.com", repository.HistoryEmail);
        Assert.Equal("student@example.com", order.CustomerEmail);
    }

    [Theory]
    [InlineData("IN", false, 9999, 20)]
    [InlineData("IN", false, 10000, 0)]
    [InlineData("IN", true, 10000, 60)]
    [InlineData("US", false, 100000, 55)]
    [InlineData("US", true, 99999, 120)]
    [InlineData("US", true, 100000, 80)]
    [InlineData("GB", false, 100000, 50)]
    [InlineData("GB", true, 99999, 110)]
    [InlineData("GB", true, 100000, 75)]
    public async Task Create_PreservesShippingRules(string country, bool express, int subtotalCents, int expectedFee)
    {
        var request = OrderRequests.StandardIndiaOrder();
        request.Country = country;
        request.Express = express;
        request.Items = [new CreateOrderLineRequest { Sku = "BOOK", Quantity = 1, UnitPrice = subtotalCents / 100m }];
        var service = new OrderService(new FakeOrderRepository(), ShippingStrategies);

        var result = await service.CreateAsync(request, TestContext.Current.CancellationToken);

        var order = Assert.IsType<OrderCreationResult.Created>(result).Order;
        Assert.Equal((decimal)expectedFee, order.Shipping);
    }

    [Fact]
    public async Task Create_RoundsEachLineBeforeAddingTheSubtotal()
    {
        var request = OrderRequests.StandardIndiaOrder();
        request.Items =
        [
            new CreateOrderLineRequest { Sku = "BOOK", Quantity = 1, UnitPrice = 1.005m },
            new CreateOrderLineRequest { Sku = "PEN", Quantity = 1, UnitPrice = 1.005m }
        ];
        var service = new OrderService(new FakeOrderRepository(), ShippingStrategies);

        var result = await service.CreateAsync(request, TestContext.Current.CancellationToken);

        var order = Assert.IsType<OrderCreationResult.Created>(result).Order;
        Assert.All(order.Items, item => Assert.Equal(1.01m, item.LineTotal));
        Assert.Equal(2.02m, order.Subtotal);
    }

    private sealed class FakeOrderRepository : IOrderRepository
    {
        public List<Order> SavedOrders { get; } = [];
        public List<CancellationToken> Tokens { get; } = [];
        public int PreviousOrders { get; init; }
        public string? HistoryEmail { get; private set; }

        public Task<bool> ReferenceExistsAsync(string reference, CancellationToken cancellationToken)
        {
            Tokens.Add(cancellationToken);
            return Task.FromResult(SavedOrders.Any(order => order.Reference == reference));
        }

        public Task<int> CountOrdersForEmailAsync(string email, CancellationToken cancellationToken)
        {
            Tokens.Add(cancellationToken);
            HistoryEmail = email;
            return Task.FromResult(PreviousOrders);
        }

        public Task<bool> TryAddAsync(Order order, CancellationToken cancellationToken)
        {
            Tokens.Add(cancellationToken);
            order.Id = SavedOrders.Count + 1;
            SavedOrders.Add(order);
            return Task.FromResult(true);
        }
    }
}
