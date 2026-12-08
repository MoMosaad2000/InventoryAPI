using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using InventoryAPI.Data;
using InventoryAPI.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;
using System.Data.Common;

namespace InventoryAPI.Services
{
    // Request/transaction-scoped; instantiate inside the execution-strategy callback.
    // No DI registration and no change to the MaterialIssue pricing service.
    public sealed class WarehouseTransferFifoService
    {
        private readonly InventoryDbContext db;
        private readonly Dictionary<int, WarehouseFifoLedger> ledgers = new();
        private readonly Dictionary<int, List<StockInVoucherItem>> receipts = new();
        public WarehouseTransferFifoService(InventoryDbContext context) => db = context;
        private sealed class OpeningAdjustment
        {
            public int WarehouseId { get; set; }
            public decimal MovementBalance { get; set; }
            public decimal StockBalance { get; set; }
            public string Json { get; set; } = "";
        }
        private readonly Dictionary<int, List<OpeningAdjustment>> pendingAdjustments = new();
        private sealed class Movement
        {
            public DateTime Date { get; set; }
            public int Kind { get; set; }
            public int Id { get; set; }
            public string? Json { get; set; }
            public Action Run { get; set; } = null!;
        }
        public async Task<WarehouseFifoLedger> LoadAsync(int productId)
        {
            if (ledgers.TryGetValue(productId, out var cached)) return cached;
            var ledger = new WarehouseFifoLedger();
            var adjustments = await ReadAdjustmentsAsync(productId);
            var ins = await db.StockInVoucherItems.Include(x => x.StockInVoucher)
                .Where(x => x.ProductId == productId && (x.FinalProductId == null || x.FinalProductId == 0))
                .ToListAsync();
            var transfers = await db.StockTransferItems.AsNoTracking().Include(x => x.StockTransfer)
                .Where(x => x.ProductId == productId && (x.FinalProductId == null || x.FinalProductId == 0))
                .ToListAsync();
            var outs = await db.StockOutVoucherItems.AsNoTracking().Include(x => x.StockOutVoucher)
                .Where(x => x.ProductId == productId && (x.FinalProductId == null || x.FinalProductId == 0))
                .ToListAsync();
            var events = new List<Movement>();
            foreach (var row in ins)
            {
                if (row.StockInVoucher == null) throw new WarehouseFifoException($"سند إضافة البند {row.Id} غير موجود.");
                events.Add(new Movement { Date = row.StockInVoucher.TransferDate, Kind = 0, Id = row.Id,
                    Run = () => ledger.Receive($"R:{row.Id}", row.WarehouseId, row.StockInVoucher.TransferDate,
                        row.Quantity, row.Price, row.Unit, row.ColorCode) });
            }
            foreach (var row in transfers)
            {
                if (row.StockTransfer == null) throw new WarehouseFifoException($"سند تحويل البند {row.Id} غير موجود.");
                events.Add(new Movement { Date = row.StockTransfer.TransferDate, Kind = 1, Id = row.Id,
                    Json = row.FifoAllocationsJson,
                    Run = () => ledger.ReplayTransfer(row.Id, row.StockTransfer.FromWarehouseId,
                        row.StockTransfer.ToWarehouseId, row.StockTransfer.TransferDate, row.Quantity,
                        row.Price, row.Unit, row.ColorCode, row.FifoAllocationsJson) });
            }
            foreach (var row in outs)
            {
                if (row.StockOutVoucher == null) throw new WarehouseFifoException($"سند صرف البند {row.Id} غير موجود.");
                events.Add(new Movement { Date = row.StockOutVoucher.TransferDate, Kind = 2, Id = row.Id,
                    Json = row.FifoAllocationsJson,
                    Run = () => {
                        if (string.IsNullOrWhiteSpace(row.FifoAllocationsJson))
                            ledger.ConsumeLegacy(row.WarehouseId, row.StockOutVoucher.TransferDate, row.Quantity, $"بند صرف {row.Id}");
                        else ledger.ConsumeRecorded(row.FifoAllocationsJson, row.WarehouseId, row.Quantity, $"بند صرف {row.Id}");
                    } });
            }
            foreach (var movement in events) ledger.ReserveRecorded(movement.Json);
            foreach (var adjustment in adjustments) ledger.ReserveRecorded(adjustment.Json);

            // Voucher date is documentary. Recorded dependencies, not that date,
            // decide when a saved movement can be replayed. Reservations keep
            // its exact quantities and prices unavailable to legacy movements.
            var pending = events.OrderBy(x => x.Date.Date).ThenBy(x => x.Kind)
                .ThenBy(x => x.Date).ThenBy(x => x.Id).ToList();
            while (pending.Count > 0)
            {
                var next = pending.FirstOrDefault(x => SourcesExist(x.Json, ledger));
                if (next == null)
                    throw new WarehouseFifoException("تخصيص محفوظ يعتمد على دفعة محذوفة أو ارتباط دائري؛ لم يتم الحفظ.");
                next.Run();
                pending.Remove(next);
            }
            foreach (var adjustment in adjustments)
                ledger.ConsumeRecorded(adjustment.Json, adjustment.WarehouseId,
                    adjustment.MovementBalance - adjustment.StockBalance, "تسوية فرق الرصيد الافتتاحي");

            // Loading/rebuilding a ledger must never manufacture inventory movements.
            // A balance difference requires a separately reviewed repair; tracking state
            // during a save is not evidence of a historical opening adjustment.
            pendingAdjustments[productId] = new List<OpeningAdjustment>();
            ledgers[productId] = ledger;
            receipts[productId] = ins;
            return ledger;
        }
        public object OpeningAdjustmentPreview(int productId)
            => pendingAdjustments.TryGetValue(productId, out var plans)
                ? plans.Select(x => new { x.WarehouseId, x.MovementBalance, x.StockBalance,
                    excludedQuantity = x.MovementBalance - x.StockBalance,
                    allocations = WarehouseFifoLedger.ReadAllocations(x.Json) }).ToArray()
                : Array.Empty<object>();
        private static bool SourcesExist(string? json, WarehouseFifoLedger ledger)
        {
            if (string.IsNullOrWhiteSpace(json)) return true;
            try
            {
                var parts = System.Text.Json.JsonSerializer.Deserialize<List<WarehouseFifoLedger.Allocation>>(json);
                return parts != null && parts.All(x => ledger.Lots.Any(l => l.Key == x.Source));
            }
            catch (System.Text.Json.JsonException) { throw new WarehouseFifoException("تفاصيل تخصيص الدفعات تالفة؛ لم يتم الحفظ."); }
        }
        public async Task PriceTransferAsync(StockTransferItem item, int warehouseId, DateTime date)
        {
            var ledger = await LoadAsync(item.ProductId!.Value);
            await CheckCurrentStockAsync(item.ProductId.Value, warehouseId, item.Quantity, ledger);
            var parts = ledger.Take(ledger.AvailableNow(warehouseId, item.Unit, item.ColorCode, true), item.Quantity, true);
            await PersistAdjustmentsAsync(item.ProductId.Value);
            item.FifoAllocationsJson = WarehouseFifoLedger.Serialize(parts);
            item.FifoTotalCost = WarehouseFifoLedger.Cost(parts);
            item.Price = Math.Round(parts.Sum(x => x.Quantity * x.Price) / item.Quantity, 2, MidpointRounding.AwayFromZero);
            SyncReceipts(item.ProductId.Value);
        }
        public async Task<List<WarehouseFifoLedger.Allocation>> TryConsumeOutAsync(int productId, int warehouseId,
            DateTime date, decimal quantity)
        {
            var ledger = await LoadAsync(productId);
            await CheckCurrentStockAsync(productId, warehouseId, quantity, ledger);
            // Raw-material out must use exact FIFO layers; no latest-price fallback.
            var parts = ledger.Take(ledger.AvailableNow(warehouseId), quantity, true);
            await PersistAdjustmentsAsync(productId);
            SyncReceipts(productId);
            return parts;
        }
        private async Task CheckCurrentStockAsync(int productId, int warehouseId, decimal quantity, WarehouseFifoLedger ledger)
        {
            var rows = await db.WarehouseStocks.Where(x => x.ProductId == productId &&
                x.WarehouseId == warehouseId && (x.FinalProductId == null || x.FinalProductId == 0)).ToListAsync();
            var stock = rows.Sum(x => x.Quantity);
            if (quantity <= 0 || stock < quantity)
                throw new WarehouseFifoException($"رصيد المستودع الحالي {stock} لا يكفي للكمية {quantity}.");
            // A positive uncosted surplus cannot be converted into invented prices.
            if (ledger.Balance(warehouseId) != stock)
                throw new WarehouseFifoException($"الصنف {productId}، المستودع {warehouseId}: الرصيد {stock:0.######} ورصيد الحركات والدفعات {ledger.Balance(warehouseId):0.######}. الفرق {stock - ledger.Balance(warehouseId):0.######} يحتاج مراجعة حركة أو تسوية؛ لا يعني بالضرورة أن سعر الصنف ناقص.");
        }
        public async Task EnsureBaselineAsync(IEnumerable<int> productIds)
        {
            foreach (var productId in productIds.Distinct())
            {
                await LoadAsync(productId);
                await PersistAdjustmentsAsync(productId);
            }
        }
        private async Task<List<OpeningAdjustment>> ReadAdjustmentsAsync(int productId)
        {
            var connection = db.Database.GetDbConnection();
            var openedHere = connection.State != ConnectionState.Open;
            if (openedHere) await connection.OpenAsync();
            try
            {
                using var command = connection.CreateCommand();
                command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
                command.CommandText = "SELECT WarehouseId, MovementBalance, StockBalance, AllocationsJson FROM StockFifoOpeningAdjustments WHERE ProductId = @productId";
                AddParameter(command, "@productId", productId);
                var result = new List<OpeningAdjustment>();
                using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync()) result.Add(new OpeningAdjustment {
                    WarehouseId = reader.GetInt32(0), MovementBalance = reader.GetDecimal(1),
                    StockBalance = reader.GetDecimal(2), Json = reader.GetString(3) });
                return result;
            }
            finally { if (openedHere) await connection.CloseAsync(); }
        }
        private async Task PersistAdjustmentsAsync(int productId)
        {
            if (!pendingAdjustments.TryGetValue(productId, out var plans) || plans.Count == 0) return;
            if (db.Database.CurrentTransaction == null)
                throw new WarehouseFifoException("تثبيت فرق الرصيد يحتاج نفس معاملة حفظ السند؛ لم يتم تعديل البيانات.");
            foreach (var plan in plans)
            {
                using var command = db.Database.GetDbConnection().CreateCommand();
                command.Transaction = db.Database.CurrentTransaction.GetDbTransaction();
                command.CommandText = @"INSERT INTO StockFifoOpeningAdjustments
                    (ProductId, WarehouseId, MovementBalance, StockBalance, AllocationsJson, CreatedAtUtc)
                    VALUES (@productId, @warehouseId, @movement, @stock, @json, @created)";
                AddParameter(command, "@productId", productId);
                AddParameter(command, "@warehouseId", plan.WarehouseId);
                AddParameter(command, "@movement", plan.MovementBalance);
                AddParameter(command, "@stock", plan.StockBalance);
                AddParameter(command, "@json", plan.Json);
                AddParameter(command, "@created", DateTime.UtcNow);
                await command.ExecuteNonQueryAsync();
            }
            plans.Clear();
        }
        private static void AddParameter(DbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name; parameter.Value = value;
            command.Parameters.Add(parameter);
        }
        private void SyncReceipts(int productId)
        {
            foreach (var row in receipts[productId])
                row.RemainingQuantity = ledgers[productId].Lots.Single(x => x.Key == $"R:{row.Id}").Remaining;
        }
        public async Task RebuildAsync(IEnumerable<int> productIds, bool requireCompleteHistory = false)
        {
            foreach (var id in productIds.Distinct())
            {
                ledgers.Remove(id);
                var ledger = await LoadAsync(id);
                // Saved allocation validation already protects used sources.
                // Unrelated historical shortages must not block this operation.
                if (pendingAdjustments[id].Count > 0) await PersistAdjustmentsAsync(id);
                SyncReceipts(id);
            }
            await db.SaveChangesAsync();
        }
        public async Task GuardReceiptChangeAsync(IEnumerable<StockInVoucherItem> items)
        {
            foreach (var row in items.Where(x => x.ProductId.HasValue && (!x.FinalProductId.HasValue || x.FinalProductId == 0)))
            {
                var ledger = await LoadAsync(row.ProductId!.Value);
                var lot = ledger.Lots.Single(x => x.Key == $"R:{row.Id}");
                if (lot.Remaining != row.Quantity)
                    throw new WarehouseFifoException($"بند الإضافة {row.Id} مستخدم في صرف أو تحويل؛ لا يمكن تغييره قبل عكس الحركات المرتبطة.");
                row.RemainingQuantity = lot.Remaining;
            }
        }
    }
}
