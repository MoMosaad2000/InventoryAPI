using FluentAssertions;
using InventoryAPI.Data;
using InventoryAPI.Models;
using InventoryAPI.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace InventoryAPI.Tests;

/// <summary>
/// Regression tests for the "deleted voucher corrupts dependent stock movements" class of bugs.
/// A stock-in receipt that was already consumed by a stock-out/transfer must not be deletable
/// until the dependent movement is reversed. Runs against real SQL (SQLite in memory) because
/// the service reads the opening-adjustments table with raw SQL.
/// </summary>
public sealed class VoucherDeletionIntegrityTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly InventoryDbContext _db;

    public VoucherDeletionIntegrityTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        using (var pragma = _connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA foreign_keys = OFF;";
            pragma.ExecuteNonQuery();
        }

        var options = new DbContextOptionsBuilder<InventoryDbContext>().UseSqlite(_connection).Options;
        _db = new InventoryDbContext(options);
        _db.Database.EnsureCreated();

        // This table is created by a raw-SQL migration, not by the EF model.
        using var create = _connection.CreateCommand();
        create.CommandText = @"CREATE TABLE IF NOT EXISTS StockFifoOpeningAdjustments (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            ProductId INTEGER NOT NULL,
            WarehouseId INTEGER NOT NULL,
            MovementBalance NUMERIC NOT NULL,
            StockBalance NUMERIC NOT NULL,
            AllocationsJson TEXT NOT NULL,
            CreatedAtUtc TEXT NOT NULL);";
        create.ExecuteNonQuery();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private StockInVoucherItem SeedReceipt(int voucherId, int productId, decimal qty, decimal price, DateTime date)
    {
        var item = new StockInVoucherItem
        {
            ProductId = productId, WarehouseId = 1, Quantity = qty, Price = price,
            TotalCost = qty * price, RemainingQuantity = qty, Unit = "pc", ColorCode = ""
        };
        _db.StockInVouchers.Add(new StockInVoucher
        {
            Id = voucherId, SequenceNumber = voucherId, TransferDate = date, Items = { item }
        });
        _db.SaveChanges();
        return item;
    }

    private StockOutVoucher SeedIssueAgainst(int voucherId, int productId, StockInVoucherItem receipt, decimal qty, DateTime date)
    {
        var allocations = WarehouseFifoLedger.Serialize(new()
        {
            new() { Source = $"R:{receipt.Id}", Quantity = qty, Price = receipt.Price }
        });
        var voucher = new StockOutVoucher
        {
            Id = voucherId, TransferDate = date,
            Items =
            {
                new StockOutVoucherItem
                {
                    ProductId = productId, WarehouseId = 1, Quantity = qty, Price = receipt.Price,
                    TotalCost = qty * receipt.Price, Unit = "pc", FifoAllocationsJson = allocations
                }
            }
        };
        _db.StockOutVouchers.Add(voucher);
        _db.SaveChanges();
        return voucher;
    }

    [Fact]
    public async Task Guard_AllowsChange_WhenReceiptWasNeverConsumed()
    {
        var receipt = SeedReceipt(1, 10, 10m, 5m, new DateTime(2025, 1, 1));
        _db.ChangeTracker.Clear();
        var items = await _db.StockInVoucherItems.Where(x => x.StockInVoucherId == 1).ToListAsync();

        var act = async () => await new WarehouseTransferFifoService(_db).GuardReceiptChangeAsync(items);

        await act.Should().NotThrowAsync();
        items.Single().RemainingQuantity.Should().Be(10m);
        receipt.Id.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Guard_BlocksChange_WhenReceiptWasPartlyConsumedByStockOut()
    {
        var receipt = SeedReceipt(1, 10, 10m, 5m, new DateTime(2025, 1, 1));
        SeedIssueAgainst(1, 10, receipt, 4m, new DateTime(2025, 1, 5));
        _db.ChangeTracker.Clear();
        var items = await _db.StockInVoucherItems.Where(x => x.StockInVoucherId == 1).ToListAsync();

        var act = async () => await new WarehouseTransferFifoService(_db).GuardReceiptChangeAsync(items);

        await act.Should().ThrowAsync<WarehouseFifoException>();
    }

    [Fact]
    public async Task Guard_AllowsChange_AfterTheDependentStockOutIsReversed()
    {
        var receipt = SeedReceipt(1, 10, 10m, 5m, new DateTime(2025, 1, 1));
        var issue = SeedIssueAgainst(1, 10, receipt, 4m, new DateTime(2025, 1, 5));

        _db.StockOutVoucherItems.RemoveRange(issue.Items);
        _db.StockOutVouchers.Remove(issue);
        _db.SaveChanges();
        _db.ChangeTracker.Clear();

        var items = await _db.StockInVoucherItems.Where(x => x.StockInVoucherId == 1).ToListAsync();
        var act = async () => await new WarehouseTransferFifoService(_db).GuardReceiptChangeAsync(items);

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Rebuild_RecomputesRemainingQuantityOfReceipts_AfterAnIssueIsReversed()
    {
        var receipt = SeedReceipt(1, 10, 10m, 5m, new DateTime(2025, 1, 1));
        SeedIssueAgainst(1, 10, receipt, 4m, new DateTime(2025, 1, 5));
        _db.ChangeTracker.Clear();

        await new WarehouseTransferFifoService(_db).RebuildAsync(new[] { 10 });

        var stored = await _db.StockInVoucherItems.AsNoTracking().SingleAsync();
        stored.RemainingQuantity.Should().Be(6m);   // 10 received - 4 issued
    }

    [Fact]
    public async Task Load_Fails_WhenAnIssueDependsOnAReceiptThatNoLongerExists()
    {
        // Simulates the historic corruption: receipt deleted, issue still points at it.
        var orphanAllocation = WarehouseFifoLedger.Serialize(new()
        {
            new() { Source = "R:999", Quantity = 4m, Price = 5m }
        });
        _db.StockOutVouchers.Add(new StockOutVoucher
        {
            Id = 1, TransferDate = new DateTime(2025, 1, 5),
            Items =
            {
                new StockOutVoucherItem
                {
                    ProductId = 10, WarehouseId = 1, Quantity = 4m, Price = 5m, TotalCost = 20m,
                    Unit = "pc", FifoAllocationsJson = orphanAllocation
                }
            }
        });
        _db.SaveChanges();
        _db.ChangeTracker.Clear();

        var act = async () => await new WarehouseTransferFifoService(_db).LoadAsync(10);

        await act.Should().ThrowAsync<WarehouseFifoException>();
    }
}
