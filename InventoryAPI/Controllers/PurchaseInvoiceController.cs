// Controllers/PurchaseInvoiceController.cs
using InventoryAPI.Data;
using InventoryAPI.Models;
using InventoryAPI.Services.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Data;
using Microsoft.EntityFrameworkCore.Storage;

namespace InventoryAPI.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class PurchaseInvoiceController : ControllerBase
    {
        private readonly InventoryDbContext _context;
        private readonly ISecureFileStorageService _fileStorage;

        public PurchaseInvoiceController(
            InventoryDbContext context,
            ISecureFileStorageService fileStorage)
        {
            _context = context;
            _fileStorage = fileStorage;
        }

        public sealed class PurchaseInvoiceFormRequest
        {
            [FromForm(Name = "invoice")]
            public string Invoice { get; set; } = string.Empty;

            [FromForm(Name = "files")]
            public List<IFormFile> Files { get; set; } = new();
        }

        public sealed class PurchaseInvoiceSaveDto
        {
            public DateTime InvoiceDate { get; set; }
            public string? SupplierCode { get; set; }
            public string? SupplierName { get; set; }
            public decimal TotalAmount { get; set; }
            public List<PurchaseInvoiceItemSaveDto> Items { get; set; } = new();
        }

        public sealed class PurchaseInvoiceItemSaveDto
        {
            public int ProductId { get; set; }
            public decimal Quantity { get; set; }
            public decimal Price { get; set; }
            public decimal Tax { get; set; }
            public decimal Discount { get; set; }
            public decimal TotalCost { get; set; }
            public string? Unit { get; set; }
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<object>>> GetPurchaseInvoices()
        {
            var invoices = await _context.PurchaseInvoices
                .AsNoTracking()
                .Include(i => i.Supplier)
                .Include(i => i.Items).ThenInclude(it => it.Product)
                .Include(i => i.Attachments)
                .OrderByDescending(i => i.Id)
                .ToListAsync();

            return Ok(invoices.Select(MapInvoice));
        }

        // A preview only. The actual number is allocated inside the save transaction.
        [HttpGet("next-number")]
        public async Task<IActionResult> GetNextInvoiceNumber()
        {
            var number = await ReadInvoiceSequenceAsync(reserve: false);
            return Ok(new { invoiceNumber = number });
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<object>> GetPurchaseInvoice(int id)
        {
            var invoice = await _context.PurchaseInvoices
                .AsNoTracking()
                .Include(i => i.Supplier)
                .Include(i => i.Items).ThenInclude(it => it.Product)
                .Include(i => i.Attachments)
                .FirstOrDefaultAsync(i => i.Id == id);

            if (invoice == null)
                return NotFound(new { success = false, message = "الفاتورة غير موجودة." });

            return Ok(MapInvoice(invoice));
        }

        [HttpPost]
        public async Task<IActionResult> CreatePurchaseInvoice([FromBody] PurchaseInvoiceSaveDto dto)
        {
            return await SaveInvoiceCore(dto, files: null);
        }

        [HttpPost("upload")]
        [RequestSizeLimit(50_000_000)]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> CreatePurchaseInvoiceWithFiles([FromForm] PurchaseInvoiceFormRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Invoice))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "بيانات الفاتورة لم تصل. لازم FormData يكون فيه key اسمه invoice.",
                    hint = "في Swagger لازم تبعت invoice JSON، مش Execute فاضي."
                });
            }

            PurchaseInvoiceSaveDto? dto;
            try
            {
                dto = JsonSerializer.Deserialize<PurchaseInvoiceSaveDto>(request.Invoice, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "JSON الفاتورة غير صالح.",
                    error = ex.Message,
                    received = request.Invoice
                });
            }

            return await SaveInvoiceCore(dto, request.Files);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeletePurchaseInvoice(int id)
        {
            var invoice = await _context.PurchaseInvoices
                .Include(i => i.Attachments)
                .FirstOrDefaultAsync(i => i.Id == id);

            if (invoice == null)
                return NotFound(new { success = false, message = "الفاتورة غير موجودة." });

            var attachmentKeys = invoice.Attachments
                .Select(x => x.FilePath)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToList();

            _context.PurchaseInvoices.Remove(invoice);
            await _context.SaveChangesAsync();

            foreach (var key in attachmentKeys)
            {
                await _fileStorage.ArchiveAsync(
                    StorageAreas.PurchaseInvoices,
                    key,
                    HttpContext.RequestAborted);
            }

            return NoContent();
        }

        private async Task<IActionResult> SaveInvoiceCore(PurchaseInvoiceSaveDto? dto, IReadOnlyCollection<IFormFile>? files)
        {
            var validation = ValidateInvoice(dto);
            if (validation != null)
                return validation;

            dto!.SupplierCode = dto.SupplierCode?.Trim();
            dto.SupplierName = dto.SupplierName?.Trim();

            var requestedProductIds = dto.Items.Select(x => x.ProductId).Distinct().ToList();
            var existingProductIds = await _context.Products
                .Where(p => requestedProductIds.Contains(p.Id))
                .Select(p => p.Id)
                .ToListAsync();

            var missingProductIds = requestedProductIds.Where(id => !existingProductIds.Contains(id)).ToList();
            if (missingProductIds.Any())
            {
                return BadRequest(new
                {
                    success = false,
                    message = "في أصناف غير موجودة في جدول Products.",
                    missingProductIds
                });
            }

            var strategy = _context.Database.CreateExecutionStrategy();

            try
            {
                return await strategy.ExecuteAsync(async () =>
                {
                    await using var tx = await _context.Database.BeginTransactionAsync();

                    try
                    {
                        var invoiceNumber = await ReadInvoiceSequenceAsync(reserve: true);
                        var supplier = await ResolveOrCreateSupplier(dto.SupplierCode, dto.SupplierName);

                        var invoiceEntity = new PurchaseInvoice
                        {
                            InvoiceNumber = invoiceNumber,
                            SupplierId = supplier.Id,
                            InvoiceDate = dto.InvoiceDate == default ? DateTime.UtcNow : dto.InvoiceDate,
                            TotalAmount = 0m,
                            Items = new List<PurchaseInvoiceItem>(),
                            Attachments = new List<InvoiceAttachment>()
                        };

                        decimal grandTotal = 0m;

                        foreach (var item in dto.Items)
                        {
                            var qty = item.Quantity;
                            var price = item.Price;
                            var discount = item.Discount < 0 ? 0 : item.Discount;
                            var tax = item.Tax < 0 ? 0 : item.Tax;

                            var baseAmount = (qty * price) - discount;
                            if (baseAmount < 0) baseAmount = 0;

                            var lineTotal = Math.Round(baseAmount + (baseAmount * (tax / 100m)), 2);

                            invoiceEntity.Items.Add(new PurchaseInvoiceItem
                            {
                                ProductId = item.ProductId,
                                Quantity = qty,
                                Price = price,
                                Tax = tax,
                                Discount = discount,
                                TotalCost = lineTotal,
                                Unit = string.IsNullOrWhiteSpace(item.Unit) ? "حبة" : item.Unit.Trim()
                            });

                            grandTotal += lineTotal;
                        }

                        invoiceEntity.TotalAmount = Math.Round(grandTotal, 2);

                        _context.PurchaseInvoices.Add(invoiceEntity);
                        await _context.SaveChangesAsync();

                        await IncreaseProductsQuantities(dto.Items);

                        if (files != null && files.Count > 0)
                            await SaveAttachments(invoiceEntity.Id, files);

                        await _context.SaveChangesAsync();
                        await tx.CommitAsync();

                        return CreatedAtAction(nameof(GetPurchaseInvoice), new { id = invoiceEntity.Id }, new
                        {
                            success = true,
                            message = "تم حفظ فاتورة المشتريات بنجاح.",
                            id = invoiceEntity.Id,
                            invoiceNumber = invoiceEntity.InvoiceNumber,
                            totalAmount = invoiceEntity.TotalAmount
                        });
                    }
                    catch
                    {
                        await tx.RollbackAsync();
                        // A retry must not re-save entities from the rolled-back attempt.
                        _context.ChangeTracker.Clear();
                        throw;
                    }
                });
            }
            catch (DbUpdateException ex)
            {
                return StatusCode(500, new
                {
                    success = false,
                    message = "فشل حفظ الفاتورة في قاعدة البيانات.",
                    error = ex.InnerException?.Message ?? ex.Message,
                    hint = "لو Foreign Key راجع ProductId/SupplierId. لو Unknown column اعمل Migration/Database Update."
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    success = false,
                    message = "حدث خطأ داخلي أثناء حفظ الفاتورة.",
                    error = ex.InnerException?.Message ?? ex.Message
                });
            }
        }

        private BadRequestObjectResult? ValidateInvoice(PurchaseInvoiceSaveDto? dto)
        {
            if (dto == null)
                return BadRequest(new { success = false, message = "بيانات الفاتورة فارغة." });

            if (string.IsNullOrWhiteSpace(dto.SupplierCode) && string.IsNullOrWhiteSpace(dto.SupplierName))
                return BadRequest(new { success = false, message = "اختار المورد أولاً." });

            if (dto.Items == null || dto.Items.Count == 0)
                return BadRequest(new { success = false, message = "لازم تضيف صنف واحد على الأقل." });

            var badItem = dto.Items.FirstOrDefault(x => x.ProductId <= 0 || x.Quantity <= 0 || x.Price < 0 || x.Tax < 0 || x.Discount < 0);
            if (badItem != null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "بيانات أحد الأصناف غير صحيحة. تأكد من المنتج والكمية والسعر والضريبة والخصم.",
                    badItem
                });
            }

            return null;
        }

        private async Task<Supplier> ResolveOrCreateSupplier(string? supplierCode, string? supplierName)
        {
            Supplier? supplier = null;

            if (int.TryParse(supplierCode, out var supplierId))
                supplier = await _context.Suppliers.FirstOrDefaultAsync(s => s.Id == supplierId);

            if (supplier == null && !string.IsNullOrWhiteSpace(supplierName))
                supplier = await _context.Suppliers.FirstOrDefaultAsync(s => s.Name == supplierName);

            if (supplier != null)
                return supplier;

            supplier = new Supplier
            {
                Name = string.IsNullOrWhiteSpace(supplierName) ? $"مورد {supplierCode}" : supplierName.Trim(),
                ContactInfo = string.Empty,
                TaxNumber = string.Empty
            };

            _context.Suppliers.Add(supplier);
            await _context.SaveChangesAsync();
            return supplier;
        }

        private async Task IncreaseProductsQuantities(IEnumerable<PurchaseInvoiceItemSaveDto> items)
        {
            var grouped = items
                .GroupBy(x => x.ProductId)
                .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) })
                .ToList();

            var ids = grouped.Select(x => x.ProductId).ToList();
            var products = await _context.Products.Where(p => ids.Contains(p.Id)).ToListAsync();

            foreach (var row in grouped)
            {
                var product = products.FirstOrDefault(p => p.Id == row.ProductId);
                if (product != null)
                    product.Quantity += row.Quantity;
            }
        }

        private async Task SaveAttachments(
            int invoiceId,
            IReadOnlyCollection<IFormFile> files)
        {
            var savedFiles = new List<StoredFileResult>();

            try
            {
                foreach (var file in files.Where(f => f.Length > 0))
                {
                    var saved = await _fileStorage.SaveAsync(
                        StorageAreas.PurchaseInvoices,
                        file,
                        HttpContext.RequestAborted);

                    savedFiles.Add(saved);

                    _context.InvoiceAttachments.Add(new InvoiceAttachment
                    {
                        PurchaseInvoiceId = invoiceId,
                        FileName = Path.GetFileName(file.FileName),
                        FilePath = saved.StorageKey
                    });
                }
            }
            catch
            {
                foreach (var saved in savedFiles)
                {
                    await _fileStorage.ArchiveAsync(
                        StorageAreas.PurchaseInvoices,
                        saved.StorageKey,
                        CancellationToken.None);
                }

                throw;
            }
        }

        [HttpGet("attachment/{fileName}")]
        [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
        public IActionResult GetAttachment(string fileName)
        {
            var safeFileName = _fileStorage.ExtractFileName(fileName);
            if (string.IsNullOrWhiteSpace(safeFileName))
                return BadRequest();

            var physicalPath = _fileStorage.ResolvePhysicalPath(
                StorageAreas.PurchaseInvoices,
                safeFileName,
                "Uploads",
                "uploads",
                "wwwroot/Uploads",
                "wwwroot/uploads");

            if (string.IsNullOrWhiteSpace(physicalPath))
                return NotFound();

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Content-Disposition"] =
                $"inline; filename=\"{safeFileName}\"";

            var stream = new FileStream(
                physicalPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite);

            return File(
                stream,
                _fileStorage.GetContentType(safeFileName),
                enableRangeProcessing: true);
        }

        private async Task<int> ReadInvoiceSequenceAsync(bool reserve)
        {
            if (reserve)
            {
                if (_context.Database.CurrentTransaction == null)
                    throw new InvalidOperationException("Invoice number allocation requires a transaction.");

                // This one-row UPDATE serializes concurrent allocations until commit/rollback.
                var affected = await _context.Database.ExecuteSqlRawAsync(
                    "UPDATE `purchaseinvoicenumbersequence` SET `NextNumber` = `NextNumber` + 1 WHERE `Id` = 1");
                if (affected != 1)
                    throw new InvalidOperationException("Purchase invoice numbering is not initialized. Apply AddPurchaseInvoiceNumber first.");
            }

            var connection = _context.Database.GetDbConnection();
            var openedHere = connection.State != ConnectionState.Open;
            if (openedHere)
                await _context.Database.OpenConnectionAsync();
            try
            {
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT `NextNumber` FROM `purchaseinvoicenumbersequence` WHERE `Id` = 1";
                command.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();
                var result = await command.ExecuteScalarAsync();
                if (result == null || result == DBNull.Value)
                    throw new InvalidOperationException("Purchase invoice numbering is not initialized.");
                var next = Convert.ToInt32(result);
                return reserve ? checked(next - 1) : next;
            }
            finally
            {
                if (openedHere)
                    await _context.Database.CloseConnectionAsync();
            }
        }

        private object MapInvoice(PurchaseInvoice invoice)
        {
            return new
            {
                invoice.Id,
                invoice.InvoiceNumber,
                invoice.InvoiceDate,
                invoice.TotalAmount,
                Supplier = new
                {
                    invoice.Supplier?.Id,
                    invoice.Supplier?.Name,
                    ContactInfo = invoice.Supplier?.ContactInfo,
                    TaxNumber = invoice.Supplier?.TaxNumber
                },
                Items = invoice.Items.Select(item => new
                {
                    item.Id,
                    item.ProductId,
                    Product = new
                    {
                        item.Product?.Id,
                        item.Product?.Name,
                        item.Product?.Code
                    },
                    item.Quantity,
                    item.Price,
                    item.Tax,
                    item.Discount,
                    item.TotalCost,
                    item.Unit
                }),
                Attachments = invoice.Attachments.Select(att => new
                {
                    att.Id,
                    att.FileName,
                    Url = $"{Request.Scheme}://{Request.Host}/api/PurchaseInvoice/attachment/{Uri.EscapeDataString(_fileStorage.ExtractFileName(att.FilePath))}"
                })
            };
        }
    }
}