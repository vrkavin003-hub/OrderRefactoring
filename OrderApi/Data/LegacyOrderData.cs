using Microsoft.EntityFrameworkCore;
using OrderApi.Models;

namespace OrderApi.Data;

internal interface ILegacyOrderData
{
    bool ReferenceExists(string reference);
    int CountOrdersForEmail(string email);
    void Save(Order order);
    Order? FindWithLines(int id);
}

internal sealed class LegacyOrderData(OrderDbContext db) : ILegacyOrderData
{
    public bool ReferenceExists(string reference) => db.Orders.Any(order => order.Reference == reference);

    public int CountOrdersForEmail(string email) => db.Orders.Count(order => order.CustomerEmail == email);

    public void Save(Order order)
    {
        db.Orders.Add(order);
        db.SaveChanges();
    }

    public Order? FindWithLines(int id) => db.Orders.AsNoTracking()
        .Include(order => order.Lines)
        .FirstOrDefault(order => order.Id == id);
}
