using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using OrderApi.Controllers;
using OrderApi.Data;
using OrderApi.Models;
using Xunit;

namespace OrderApi.Tests;

public class OrderControllerTests
{
    [Fact]
    public async Task Post_IncludesBothItemsInSubtotalAndTotal()
    {
        var controller = new OrderController(new FakeOrderData());

        var result = Assert.IsAssignableFrom<ObjectResult>(await controller.Post(OrderRequests.StandardIndiaOrder()));
        Assert.Equal(201, result.StatusCode);
        var body = JsonSerializer.SerializeToElement(result.Value);

        var actual = (
            body.GetProperty("subtotal").GetDecimal(),
            body.GetProperty("total").GetDecimal(),
            body.GetProperty("items").GetArrayLength());
        Assert.Equal((170m, 170m, 2), actual);
    }

    [Fact]
    public async Task Post_NullCustomerEmail_ReturnsValidationErrorWithoutSaving()
    {
        var data = new FakeOrderData();
        var controller = new OrderController(data);
        object? result = null;

        var error = await Record.ExceptionAsync(async () =>
        {
            result = await controller.Post(OrderRequests.StandardIndiaOrder(email: null));
        });

        Assert.Empty(data.SavedOrders);
        Assert.Null(error);
        var response = Assert.IsAssignableFrom<ObjectResult>(result);
        Assert.Equal(400, response.StatusCode);
        var body = JsonSerializer.SerializeToElement(response.Value);
        Assert.Equal("customerEmail", body.GetProperty("field").GetString());
    }

    [Fact]
    public async Task Post_ZeroQuantityOnFirstItem_ReturnsValidationErrorWithoutSaving()
    {
        var data = new FakeOrderData();
        var controller = new OrderController(data);

        var result = await controller.Post(OrderRequests.StandardIndiaOrder(firstQuantity: 0));

        var response = Assert.IsAssignableFrom<ObjectResult>(result);
        Assert.Equal((400, 0), (response.StatusCode.GetValueOrDefault(), data.SavedOrders.Count));
        var body = JsonSerializer.SerializeToElement(response.Value);
        Assert.Equal("items[0].quantity", body.GetProperty("field").GetString());
        Assert.Equal("Quantity must be between 1 and 100.", body.GetProperty("message").GetString());
    }

    private sealed class FakeOrderData : ILegacyOrderData
    {
        public List<Order> SavedOrders { get; } = [];

        public bool ReferenceExists(string reference) => SavedOrders.Any(order => order.Reference == reference);

        public int CountOrdersForEmail(string email) => SavedOrders.Count(order => order.CustomerEmail == email);

        public void Save(Order order)
        {
            order.Id = SavedOrders.Count + 1;
            SavedOrders.Add(order);
        }

        public Order? FindWithLines(int id) => SavedOrders.SingleOrDefault(order => order.Id == id);
    }
}
