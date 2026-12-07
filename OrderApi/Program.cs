using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Repositories;
using OrderApi.Services;
using OrderApi.Services.Shipping;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddScoped<IOrderService, OrderService>();
// Registration order sets the country order in the validation message: IN, US, GB.
builder.Services.AddSingleton<IShippingStrategy, IndiaShippingStrategy>();
builder.Services.AddSingleton<IShippingStrategy, UnitedStatesShippingStrategy>();
builder.Services.AddSingleton<IShippingStrategy, GreatBritainShippingStrategy>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddDbContext<OrderDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Orders")));

var app = builder.Build();
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    ExceptionHandler = context => Results.Problem(statusCode: StatusCodes.Status500InternalServerError).ExecuteAsync(context)
});

// This assignment starts with a fresh local SQLite database.
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
    await db.Database.EnsureCreatedAsync();
}

app.MapControllers();
await app.RunAsync();

public partial class Program { }
