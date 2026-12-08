using FluentAssertions;
using InventoryAPI.Services;
using Xunit;

namespace InventoryAPI.Tests;

/// <summary>
/// WarehouseFifoLedger is the pure domain core of stock costing:
/// no database, no framework, so it can be tested exhaustively and fast.
/// </summary>
public class WarehouseFifoLedgerTests
{
    private static readonly DateTime D1 = new(2025, 1, 1);
    private static readonly DateTime D2 = new(2025, 2, 1);
    private static readonly DateTime D3 = new(2025, 3, 1);

    private static WarehouseFifoLedger LedgerWithTwoLots()
    {
        var ledger = new WarehouseFifoLedger();
        ledger.Receive("R:1", 1, D1, 10m, 5m, "pc", null);   // oldest, cheaper
        ledger.Receive("R:2", 1, D2, 10m, 8m, "pc", null);   // newer, more expensive
        return ledger;
    }

    private static string Json(params (string source, decimal qty, decimal price)[] parts) =>
        WarehouseFifoLedger.Serialize(parts.Select(p => new WarehouseFifoLedger.Allocation
        {
            Source = p.source, Quantity = p.qty, Price = p.price
        }).ToList());

    [Fact]
    public void Take_ConsumesOldestLotFirst()
    {
        var ledger = LedgerWithTwoLots();

        var parts = ledger.Take(ledger.AvailableNow(1), 4m, positivePrice: true);

        parts.Should().ContainSingle();
        parts[0].Source.Should().Be("R:1");
        parts[0].Price.Should().Be(5m);
        ledger.Lots.Single(x => x.Key == "R:1").Remaining.Should().Be(6m);
        ledger.Lots.Single(x => x.Key == "R:2").Remaining.Should().Be(10m);
    }

    [Fact]
    public void Take_SpansMultipleLots_AndCostsEachLotAtItsOwnPrice()
    {
        var ledger = LedgerWithTwoLots();

        var parts = ledger.Take(ledger.AvailableNow(1), 15m, positivePrice: true);

        parts.Should().HaveCount(2);
        parts[0].Quantity.Should().Be(10m);
        parts[1].Quantity.Should().Be(5m);
        WarehouseFifoLedger.Cost(parts).Should().Be(90m); // 10*5 + 5*8
    }

    [Fact]
    public void Take_Throws_WhenQuantityExceedsAvailable_AndDoesNotMutateLots()
    {
        var ledger = LedgerWithTwoLots();

        var act = () => ledger.Take(ledger.AvailableNow(1), 25m, positivePrice: true);

        act.Should().Throw<WarehouseFifoException>();
        ledger.Lots.Sum(x => x.Remaining).Should().Be(20m);
    }

    [Fact]
    public void Take_Throws_WhenOldestLotHasNoPositiveCost_InsteadOfSkippingIt()
    {
        var ledger = new WarehouseFifoLedger();
        ledger.Receive("R:1", 1, D1, 5m, 0m, "pc", null);    // unpriced oldest lot
        ledger.Receive("R:2", 1, D2, 5m, 9m, "pc", null);

        var act = () => ledger.Take(ledger.AvailableNow(1), 3m, positivePrice: true);

        act.Should().Throw<WarehouseFifoException>();
        ledger.Lots.Sum(x => x.Remaining).Should().Be(10m);
    }

    [Fact]
    public void Eligible_IgnoresLotsReceivedAfterTheMovementDate()
    {
        var ledger = LedgerWithTwoLots();

        ledger.Eligible(1, D1).Should().ContainSingle(x => x.Key == "R:1");
    }

    [Fact]
    public void Balance_IsTrackedPerWarehouse()
    {
        var ledger = LedgerWithTwoLots();
        ledger.Receive("R:3", 2, D1, 7m, 6m, "pc", null);

        ledger.AvailableNow(2).Should().ContainSingle(x => x.Key == "R:3");
        ledger.Balance(1).Should().Be(20m);
        ledger.Balance(2).Should().Be(7m);
    }

    [Theory]
    [InlineData("متر", "m")]
    [InlineData("Meter", "m")]
    [InlineData("حبة", "pc")]
    [InlineData("قطعه", "pc")]
    [InlineData("لوح", "sheet")]
    [InlineData("كجم", "kg")]
    public void NormalizeUnit_MapsArabicAndEnglishAliases(string input, string expected)
    {
        WarehouseFifoLedger.NormalizeUnit(input).Should().Be(expected);
    }

    [Fact]
    public void Eligible_WithUnitMatching_SkipsLotsOfAnotherUnit()
    {
        var ledger = new WarehouseFifoLedger();
        ledger.Receive("R:1", 1, D1, 10m, 5m, "متر", null);
        ledger.Receive("R:2", 1, D1, 10m, 5m, "حبة", null);

        ledger.Eligible(1, D3, unit: "m", matchUnit: true)
            .Should().ContainSingle(x => x.Key == "R:1");
    }

    [Fact]
    public void Receive_Throws_OnDuplicateLotKey()
    {
        var ledger = LedgerWithTwoLots();

        var act = () => ledger.Receive("R:1", 1, D3, 1m, 1m, "pc", null);

        act.Should().Throw<WarehouseFifoException>();
    }

    [Fact]
    public void Cost_RoundsToTwoDecimals_AwayFromZero()
    {
        var parts = new List<WarehouseFifoLedger.Allocation>
        {
            new() { Source = "R:1", Quantity = 1m, Price = 0.005m }
        };

        WarehouseFifoLedger.Cost(parts).Should().Be(0.01m);
    }

    // ---------- Integrity: saved allocations are authoritative ----------

    [Fact]
    public void ConsumeRecorded_ReplaysSavedAllocation_AndDecrementsLot()
    {
        var ledger = LedgerWithTwoLots();

        ledger.ConsumeRecorded(Json(("R:1", 4m, 5m)), 1, 4m, "out-1");

        ledger.Lots.Single(x => x.Key == "R:1").Remaining.Should().Be(6m);
    }

    [Fact]
    public void ConsumeRecorded_Throws_WhenLotPriceChangedAfterIssue()
    {
        var ledger = new WarehouseFifoLedger();
        ledger.Receive("R:1", 1, D1, 10m, 6m, "pc", null);   // price edited from 5 to 6

        var act = () => ledger.ConsumeRecorded(Json(("R:1", 4m, 5m)), 1, 4m, "out-1");

        act.Should().Throw<WarehouseFifoException>();
    }

    [Fact]
    public void ConsumeRecorded_Throws_WhenSourceLotWasDeleted()
    {
        var ledger = new WarehouseFifoLedger();

        var act = () => ledger.ConsumeRecorded(Json(("R:99", 4m, 5m)), 1, 4m, "out-1");

        act.Should().Throw<WarehouseFifoException>();
    }

    [Fact]
    public void ConsumeRecorded_Throws_WhenAllocationQuantityDoesNotMatchMovement()
    {
        var ledger = LedgerWithTwoLots();

        var act = () => ledger.ConsumeRecorded(Json(("R:1", 3m, 5m)), 1, 4m, "out-1");

        act.Should().Throw<WarehouseFifoException>();
    }

    [Fact]
    public void Receive_Throws_WhenReducingLotBelowQuantityAlreadyAllocated()
    {
        var ledger = new WarehouseFifoLedger();
        ledger.ReserveRecorded(Json(("R:1", 8m, 5m)));

        // Editing the receipt down to 5 units would orphan 8 already-issued units.
        var act = () => ledger.Receive("R:1", 1, D1, 5m, 5m, "pc", null);

        act.Should().Throw<WarehouseFifoException>();
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("[{\"Source\":\"\",\"Quantity\":1,\"Price\":1}]")]
    [InlineData("[{\"Source\":\"R:1\",\"Quantity\":0,\"Price\":1}]")]
    [InlineData("[{\"Source\":\"R:1\",\"Quantity\":1,\"Price\":1},{\"Source\":\"R:1\",\"Quantity\":1,\"Price\":1}]")]
    public void ReadAllocations_RejectsCorruptOrIncompleteJson(string json)
    {
        var act = () => WarehouseFifoLedger.ReadAllocations(json);

        act.Should().Throw<WarehouseFifoException>();
    }

    // ---------- Legacy data: never resurrect already-consumed stock ----------

    [Fact]
    public void ConsumeLegacy_WithoutEnoughLots_RecordsDebt_AndLaterReceiptSettlesIt()
    {
        var ledger = new WarehouseFifoLedger();

        ledger.ConsumeLegacy(1, D1, 6m, "legacy-out");
        ledger.OutstandingDebt(1).Should().Be(6m);
        ledger.HistoricalIssues.Should().ContainSingle();

        ledger.Receive("R:1", 1, D2, 10m, 5m, "pc", null);

        ledger.OutstandingDebt(1).Should().Be(0m);
        ledger.Lots.Single().Remaining.Should().Be(4m);   // 10 received - 6 already consumed
    }

    // ---------- Transfers ----------

    [Fact]
    public void ReplayTransfer_WithAllocations_PreservesOriginalLotPricesInTargetWarehouse()
    {
        var ledger = LedgerWithTwoLots();
        var json = Json(("R:1", 10m, 5m), ("R:2", 2m, 8m));

        ledger.ReplayTransfer(7, 1, 2, D3, 12m, 0m, "pc", null, json);

        var target = ledger.Lots.Where(x => x.WarehouseId == 2).OrderBy(x => x.Order).ToList();
        target.Should().HaveCount(2);
        target[0].Price.Should().Be(5m);
        target[1].Price.Should().Be(8m);
        ledger.Balance(1).Should().Be(8m);
        ledger.Balance(2).Should().Be(12m);
    }

    [Fact]
    public void ReplayTransfer_WithoutAllocations_UsesSavedPriceSnapshot()
    {
        var ledger = LedgerWithTwoLots();

        ledger.ReplayTransfer(7, 1, 2, D3, 3m, 5.5m, "pc", null, null);

        var moved = ledger.Lots.Single(x => x.WarehouseId == 2);
        moved.Price.Should().Be(5.5m);
        moved.Remaining.Should().Be(3m);
    }
}
