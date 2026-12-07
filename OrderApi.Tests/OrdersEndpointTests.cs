using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderApi.Data;
using Xunit;

namespace OrderApi.Tests;

public class OrdersEndpointTests
{
    [Fact]
    public async Task Post_ReturnsCreatedAndPersistsBothItems()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        // Keeping this private connection open preserves the in-memory database for the host and verification.
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken);

        await using var factory = new WebApplicationFactory<Program>();
        await using var testApp = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<OrderDbContext>>();
            services.AddDbContext<OrderDbContext>(options => options.UseSqlite(connection));
        }));
        using var client = testApp.CreateClient();
        var request = OrderRequests.StandardIndiaOrder();

        using var response = await client.PostAsJsonAsync("/api/orders", request, cancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);

        await using var scope = testApp.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
        Assert.Same(connection, db.Database.GetDbConnection());
        var savedOrder = await db.Orders.AsNoTracking().Include(order => order.Lines)
            .SingleAsync(order => order.Reference == request.Reference, cancellationToken);

        var actual = (
            body.GetProperty("total").GetDecimal(),
            body.GetProperty("items").GetArrayLength(),
            savedOrder.Total,
            savedOrder.Lines.Count);
        Assert.Equal((170m, 2, 170m, 2), actual);
        Assert.Equal(new[] { "BOOK", "PEN" }, savedOrder.Lines.Select(line => line.Sku).OrderBy(sku => sku));
    }
}
