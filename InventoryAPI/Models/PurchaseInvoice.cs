using Microsoft.EntityFrameworkCore;
// Models/PurchaseInvoice.cs
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryAPI.Models
{
    [Index(nameof(InvoiceNumber), IsUnique = true, Name = "IX_PurchaseInvoices_InvoiceNumber")]
    public class PurchaseInvoice
    {
        [Key]
        public int Id { get; set; }

        public int InvoiceNumber { get; set; }

        [Required]
        public int SupplierId { get; set; }
        [ForeignKey("SupplierId")]
        public Supplier? Supplier { get; set; }

        public DateTime InvoiceDate { get; set; } = DateTime.UtcNow;
        public decimal TotalAmount { get; set; }

        public List<InvoiceAttachment> Attachments { get; set; }
            = new List<InvoiceAttachment>();

        public List<PurchaseInvoiceItem> Items { get; set; }
            = new List<PurchaseInvoiceItem>();
    }

    public class PurchaseInvoiceItem
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int PurchaseInvoiceId { get; set; }
        [ForeignKey("PurchaseInvoiceId")]
        public PurchaseInvoice? PurchaseInvoice { get; set; }

        [Required]
        public int ProductId { get; set; }
        [ForeignKey("ProductId")]
        public Product? Product { get; set; }

        [Required]
        public decimal Quantity { get; set; } // بدل int
        [Required]
        public decimal Price { get; set; }

        public string Unit { get; set; } = "حبة";
        public decimal Discount { get; set; } = 0;
        public decimal Tax { get; set; } = 0;

        // already persisted
        public decimal TotalCost { get; set; }
    }
}
