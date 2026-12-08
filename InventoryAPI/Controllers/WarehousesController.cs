using InventoryAPI.Data;
using InventoryAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryAPI.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class WarehousesController : ControllerBase
    {
        private readonly InventoryDbContext _context;

        public WarehousesController(InventoryDbContext context)
        {
            _context = context;
        }

        // جلب جميع المستودعات مع أرصدة الخامات والمنتجات التامة
        [HttpGet]
        public async Task<IActionResult> GetWarehouses()
        {
            var warehouses = await _context.Warehouses
                .Include(w => w.Stocks)
                    .ThenInclude(s => s.Product)
                .Include(w => w.Stocks)
                    .ThenInclude(s => s.FinalProduct)
                .AsNoTracking()
                .Select(w => new
                {
                    w.Id,
                    w.Name,
                    Stocks = w.Stocks.Select(s => new
                    {
                        s.Id,
                        s.WarehouseId,
                        ItemType = !string.IsNullOrWhiteSpace(s.ItemType)
                            ? s.ItemType
                            : (s.FinalProductId.HasValue ? "FinalProduct" : "Product"),
                        s.ProductId,
                        Product = s.Product == null ? null : new
                        {
                            s.Product.Id,
                            s.Product.Name,
                            s.Product.Code,
                            s.Product.Unit,
                            s.Product.ColorCode,
                            s.Product.Price
                        },
                        s.FinalProductId,
                        FinalProduct = s.FinalProduct == null ? null : new
                        {
                            s.FinalProduct.Id,
                            s.FinalProduct.Name,
                            s.FinalProduct.Code,
                            s.FinalProduct.Unit,
                            s.FinalProduct.WarehouseId,
                            s.FinalProduct.TotalIndustrialCost
                        },
                        s.Quantity
                    }).ToList()
                })
                .ToListAsync();

            return Ok(warehouses);
        }

        // جلب مستودع واحد بالـ ID
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetWarehouse(int id)
        {
            var warehouse = await _context.Warehouses
                .Where(w => w.Id == id)
                .Include(w => w.Stocks)
                    .ThenInclude(ws => ws.Product)
                .Include(w => w.Stocks)
                    .ThenInclude(ws => ws.FinalProduct)
                .AsNoTracking()
                .Select(w => new
                {
                    w.Id,
                    w.Name,
                    Stocks = w.Stocks.Select(s => new
                    {
                        s.Id,
                        s.WarehouseId,
                        ItemType = !string.IsNullOrWhiteSpace(s.ItemType)
                            ? s.ItemType
                            : (s.FinalProductId.HasValue ? "FinalProduct" : "Product"),
                        s.ProductId,
                        Product = s.Product == null ? null : new
                        {
                            s.Product.Id,
                            s.Product.Name,
                            s.Product.Code,
                            s.Product.Unit,
                            s.Product.ColorCode,
                            s.Product.Price
                        },
                        s.FinalProductId,
                        FinalProduct = s.FinalProduct == null ? null : new
                        {
                            s.FinalProduct.Id,
                            s.FinalProduct.Name,
                            s.FinalProduct.Code,
                            s.FinalProduct.Unit,
                            s.FinalProduct.WarehouseId,
                            s.FinalProduct.TotalIndustrialCost
                        },
                        s.Quantity
                    }).ToList()
                })
                .FirstOrDefaultAsync();

            if (warehouse == null)
                return NotFound($"لا يوجد مستودع بالرقم {id}");

            return Ok(warehouse);
        }

        // المزامنة الذكية وتصحيح الأرصدة تلقائياً
        [HttpPost("sync-stocks")]
        public async Task<IActionResult> SyncStocks()
        {
            var strategy = _context.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync<IActionResult>(async () =>
            {
                await using var tx = await _context.Database.BeginTransactionAsync();

                try
                {
                    var calculatedMap = await CalculateStocksFromTransactionsAsync();
                    var existingStocks = await _context.WarehouseStocks.ToListAsync();

                    foreach (var stock in existingStocks)
                    {
                        bool isFinal = string.Equals(stock.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase) || stock.FinalProductId.HasValue;
                        int itemId = isFinal ? stock.FinalProductId.GetValueOrDefault() : stock.ProductId.GetValueOrDefault();
                        var key = (stock.WarehouseId, isFinal, itemId);

                        if (calculatedMap.TryGetValue(key, out decimal actualQty))
                        {
                            stock.Quantity = actualQty;
                            calculatedMap.Remove(key);
                        }
                        else
                        {
                            stock.Quantity = 0;
                        }
                    }

                    foreach (var kvp in calculatedMap)
                    {
                        _context.WarehouseStocks.Add(new WarehouseStock
                        {
                            WarehouseId = kvp.Key.WarehouseId,
                            ItemType = kvp.Key.IsFinal ? "FinalProduct" : "Product",
                            ProductId = kvp.Key.IsFinal ? null : kvp.Key.ItemId,
                            FinalProductId = kvp.Key.IsFinal ? kvp.Key.ItemId : null,
                            Quantity = kvp.Value
                        });
                    }

                    await _context.SaveChangesAsync();
                    await tx.CommitAsync();

                    return Ok(new
                    {
                        success = true,
                        message = "✅ تم مزامنة وإعادة احتساب جميع أرصدة المستودعات بنجاح وتصحيح الفروقات تلقائياً."
                    });
                }
                catch (Exception ex)
                {
                    await tx.RollbackAsync();
                    return StatusCode(500, new { success = false, message = $"❌ خطأ أثناء المزامنة المباشرة: {ex.InnerException?.Message ?? ex.Message}" });
                }
            });
        }

        // زر المزامنة وإعادة احتساب الأرصدة تلقائياً
        [HttpPost("recalculate-all-stocks")]
        public async Task<IActionResult> RecalculateAllStocks()
        {
            var strategy = _context.Database.CreateExecutionStrategy();

            try
            {
                return await strategy.ExecuteAsync<IActionResult>(async () =>
                {
                    var stockMap = await CalculateStocksFromTransactionsAsync();
                    var existingStocks = await _context.WarehouseStocks.ToListAsync();
                    bool hasDiscrepancies = false;

                    foreach (var stock in existingStocks)
                    {
                        bool isFinal = string.Equals(stock.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase) || stock.FinalProductId.HasValue;
                        int itemId = isFinal ? stock.FinalProductId.GetValueOrDefault() : stock.ProductId.GetValueOrDefault();
                        var key = (stock.WarehouseId, isFinal, itemId);

                        decimal calculatedQty = stockMap.GetValueOrDefault(key, 0m);
                        if (stock.Quantity != calculatedQty)
                        {
                            hasDiscrepancies = true;
                            break;
                        }
                    }

                    if (!hasDiscrepancies)
                    {
                        foreach (var kvp in stockMap)
                        {
                            if (kvp.Value == 0) continue;
                            bool exists = existingStocks.Any(s =>
                                s.WarehouseId == kvp.Key.WarehouseId &&
                                (string.Equals(s.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase) || s.FinalProductId.HasValue) == kvp.Key.IsFinal &&
                                (kvp.Key.IsFinal ? s.FinalProductId == kvp.Key.ItemId : s.ProductId == kvp.Key.ItemId)
                            );

                            if (!exists)
                            {
                                hasDiscrepancies = true;
                                break;
                            }
                        }
                    }

                    if (!hasDiscrepancies)
                    {
                        return Ok(new
                        {
                            success = true,
                            updated = false,
                            message = "الكميات في المستودع محدثة بالفعل وفق كافة الحركات التي تمت."
                        });
                    }

                    await using var tx = await _context.Database.BeginTransactionAsync();
                    try
                    {
                        foreach (var stock in existingStocks)
                        {
                            bool isFinal = string.Equals(stock.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase) || stock.FinalProductId.HasValue;
                            int itemId = isFinal ? stock.FinalProductId.GetValueOrDefault() : stock.ProductId.GetValueOrDefault();
                            var key = (stock.WarehouseId, isFinal, itemId);

                            if (stockMap.TryGetValue(key, out decimal actualQty))
                            {
                                stock.Quantity = actualQty;
                                stockMap.Remove(key);
                            }
                            else
                            {
                                stock.Quantity = 0;
                            }
                        }

                        foreach (var kvp in stockMap)
                        {
                            if (kvp.Value == 0) continue;

                            _context.WarehouseStocks.Add(new WarehouseStock
                            {
                                WarehouseId = kvp.Key.WarehouseId,
                                ItemType = kvp.Key.IsFinal ? "FinalProduct" : "Product",
                                ProductId = kvp.Key.IsFinal ? null : kvp.Key.ItemId,
                                FinalProductId = kvp.Key.IsFinal ? kvp.Key.ItemId : null,
                                Quantity = kvp.Value
                            });
                        }

                        await _context.SaveChangesAsync();
                        await tx.CommitAsync();

                        return Ok(new
                        {
                            success = true,
                            updated = true,
                            message = "✅ تم إعادة احتساب وتعديل أرصدة المستودعات بنجاح بناءً على الحركات الفعلية."
                        });
                    }
                    catch (Exception)
                    {
                        await tx.RollbackAsync();
                        throw;
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"❌ خطأ أثناء إعادة الاحتساب: {ex.InnerException?.Message ?? ex.Message}" });
            }
        }

        // فحص واكتشاف الفروقات بسرعة عالية بدون N+1 Database Queries
        [HttpGet("check-discrepancies")]
        public async Task<IActionResult> CheckDiscrepancies()
        {
            var calculatedMap = await CalculateStocksFromTransactionsAsync();
            var stocks = await _context.WarehouseStocks
                .Include(s => s.Product)
                .Include(s => s.FinalProduct)
                .Include(s => s.Warehouse)
                .AsNoTracking()
                .ToListAsync();

            var discrepancies = new List<object>();

            foreach (var stock in stocks)
            {
                bool isFinal = string.Equals(stock.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase) || stock.FinalProductId.HasValue;
                int itemId = isFinal ? stock.FinalProductId.GetValueOrDefault() : stock.ProductId.GetValueOrDefault();
                if (itemId <= 0) continue;

                var key = (stock.WarehouseId, isFinal, itemId);
                decimal calculatedQty = calculatedMap.GetValueOrDefault(key, 0m);

                if (stock.Quantity != calculatedQty)
                {
                    discrepancies.Add(new
                    {
                        stock.WarehouseId,
                        WarehouseName = stock.Warehouse?.Name,
                        stock.ItemType,
                        ItemId = itemId,
                        ItemName = isFinal ? stock.FinalProduct?.Name : stock.Product?.Name,
                        CurrentStockInDb = stock.Quantity,
                        CalculatedFromTransactions = calculatedQty,
                        Difference = stock.Quantity - calculatedQty
                    });
                }
            }

            return Ok(new
            {
                success = true,
                hasDiscrepancies = discrepancies.Count > 0,
                totalDiscrepanciesFound = discrepancies.Count,
                data = discrepancies
            });
        }

        // إضافة مستودع جديد
        [HttpPost]
        public async Task<ActionResult<Warehouse>> CreateWarehouse(Warehouse warehouse)
        {
            _context.Warehouses.Add(warehouse);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetWarehouses), new { id = warehouse.Id }, warehouse);
        }

        // فحص حالة الاتصال بقاعدة البيانات بشكل آمن بدون كشف بيانات الاعتماد
        [HttpGet("check-db")]
        public async Task<IActionResult> CheckDb()
        {
            bool canConnect = await _context.Database.CanConnectAsync();
            return Ok(new { connected = canConnect, database = _context.Database.GetDbConnection().Database });
        }

        // حذف مستودع
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteWarehouse(int id)
        {
            var warehouse = await _context.Warehouses.FindAsync(id);
            if (warehouse == null) return NotFound();

            _context.Warehouses.Remove(warehouse);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        // دالة مساعدة مشتركة لتجميع الكميات المحسوبة لمنع تكرار الكود وتسريع الأداء
        private async Task<Dictionary<(int WarehouseId, bool IsFinal, int ItemId), decimal>> CalculateStocksFromTransactionsAsync()
        {
            var stockMap = new Dictionary<(int WarehouseId, bool IsFinal, int ItemId), decimal>();

            var stockIns = await _context.StockInVoucherItems.AsNoTracking().ToListAsync();
            foreach (var item in stockIns)
            {
                bool isFinal = string.Equals(item.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase) || item.FinalProductId.HasValue;
                int itemId = isFinal ? item.FinalProductId.GetValueOrDefault() : item.ProductId.GetValueOrDefault();
                if (itemId <= 0 || item.WarehouseId <= 0) continue;

                var key = (item.WarehouseId, isFinal, itemId);
                stockMap[key] = stockMap.GetValueOrDefault(key, 0m) + item.Quantity;
            }

            var stockOuts = await _context.StockOutVoucherItems.AsNoTracking().ToListAsync();
            foreach (var item in stockOuts)
            {
                bool isFinal = string.Equals(item.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase) || item.FinalProductId.HasValue;
                int itemId = isFinal ? item.FinalProductId.GetValueOrDefault() : item.ProductId.GetValueOrDefault();
                if (itemId <= 0 || item.WarehouseId <= 0) continue;

                var key = (item.WarehouseId, isFinal, itemId);
                stockMap[key] = stockMap.GetValueOrDefault(key, 0m) - item.Quantity;
            }

            var transfers = await _context.StockTransfers.Include(t => t.Items).AsNoTracking().ToListAsync();
            foreach (var t in transfers)
            {
                foreach (var item in t.Items)
                {
                    bool isFinal = string.Equals(item.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase) || item.FinalProductId.HasValue;
                    int itemId = isFinal ? item.FinalProductId.GetValueOrDefault() : item.ProductId.GetValueOrDefault();
                    if (itemId <= 0) continue;

                    if (t.FromWarehouseId > 0)
                    {
                        var fromKey = (t.FromWarehouseId, isFinal, itemId);
                        stockMap[fromKey] = stockMap.GetValueOrDefault(fromKey, 0m) - item.Quantity;
                    }

                    if (t.ToWarehouseId > 0)
                    {
                        var toKey = (t.ToWarehouseId, isFinal, itemId);
                        stockMap[toKey] = stockMap.GetValueOrDefault(toKey, 0m) + item.Quantity;
                    }
                }
            }

            return stockMap;
        }
    }
}