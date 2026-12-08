using FluentAssertions;
using InventoryAPI.Data;
using InventoryAPI.Models;
using InventoryAPI.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace InventoryAPI.Tests;

/// <summary>FifoPricingService prices raw-material issues from purchase invoices (oldest first).</summary>
public class FifoPricingServiceTests
{
    private static InventoryDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new InventoryDbContext(options);
    }

    private static void AddInvoice(InventoryDbContext db, int id, DateTime date, int productId, decimal qty, decimal price)
    {
        db.PurchaseInvoices.Add(new PurchaseInvoice
        {
            Id = id,
            SupplierId = 1,
            InvoiceDate = date,
            Items = { new PurchaseInvoiceItem { ProductId = productId, Quantity = qty, Price = price } }
        });
    }

    [Fact]
    public async Task ReturnsZero_WhenProductHasNoPurchaseInvoices()
    {
        using var db = NewContext();
        var sut = new FifoPricingService(db);

        (await sut.GetFifoUnitPriceAsync(1, 5m)).Should().Be(0m);
    }

    [Fact]
    public async Task UsesOldestInvoicePrice_WhenQuantityFitsInFirstLot()
    {
        using var db = NewContext();
        AddInvoice(db, 1, new DateTime(2025, 1, 1), 1, 10m, 5m);
        AddInvoice(db, 2, new DateTime(2025, 2, 1), 1, 10m, 8m);
        await db.SaveChangesAsync();

        var price = await new FifoPricingService(db).GetFifoUnitPriceAsync(1, 4m);

        price.Should().Be(5m);
    }

    [Fact]
    public async Task ReturnsWeightedAverage_WhenIssueSpansTwoLots()
    {
        using var db = NewContext();
        AddInvoice(db, 1, new DateTime(2025, 1, 1), 1, 10m, 5m);
        AddInvoice(db, 2, new DateTime(2025, 2, 1), 1, 10m, 8m);
        await db.SaveChangesAsync();

        var price = await new FifoPricingService(db).GetFifoUnitPriceAsync(1, 15m);

        price.Should().Be(6m); // (10*5 + 5*8) / 15
    }

    [Fact]
    public async Task SkipsQuantityAlreadyIssued_BeforePricing()
    {
        using var db = NewContext();
        AddInvoice(db, 1, new DateTime(2025, 1, 1), 1, 10m, 5m);
        AddInvoice(db, 2, new DateTime(2025, 2, 1), 1, 10m, 8m);
        db.MaterialIssueLines.Add(new MaterialIssueLine { ProductId = 1, RequestedQty = 10m });
        await db.SaveChangesAsync();

        // First lot is fully consumed by an earlier issue, so the next issue is priced from lot 2.
        var price = await new FifoPricingService(db).GetFifoUnitPriceAsync(1, 3m);

        price.Should().Be(8m);
    }

    [Fact]
    public async Task OrdersLotsByInvoiceDate_NotByInsertionOrder()
    {
        using var db = NewContext();
        AddInvoice(db, 1, new DateTime(2025, 3, 1), 1, 10m, 9m); // inserted first, but newest
        AddInvoice(db, 2, new DateTime(2025, 1, 1), 1, 10m, 4m); // oldest
        await db.SaveChangesAsync();

        var price = await new FifoPricingService(db).GetFifoUnitPriceAsync(1, 2m);

        price.Should().Be(4m);
    }

    [Fact]
    public async Task OnlyConsidersTheRequestedProduct()
    {
        using var db = NewContext();
        AddInvoice(db, 1, new DateTime(2025, 1, 1), 1, 10m, 5m);
        AddInvoice(db, 2, new DateTime(2025, 1, 2), 2, 10m, 99m);
        await db.SaveChangesAsync();

        var price = await new FifoPricingService(db).GetFifoUnitPriceAsync(1, 3m);

        price.Should().Be(5m);
    }
}
