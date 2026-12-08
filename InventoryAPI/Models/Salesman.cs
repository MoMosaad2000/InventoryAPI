// ✅ Models/Salesman.cs
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace InventoryAPI.Models
{
    public class Salesman
    {
        public int Id { get; set; }

        [MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(100)]
        public string Role { get; set; } = string.Empty;

        [MaxLength(20)]
        public string MobileNumber { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Photo { get; set; }

        [MaxLength(500)]
        public string? QrCodeImage { get; set; }

        [MaxLength(500)]
        public string? ProfileUrl { get; set; }

        public List<SalesDepartment> Departments { get; set; } = new();

        public List<SalesmanReview> Reviews { get; set; } = new();
    }

    public class SalesmanReview
    {
        public int Id { get; set; }

        public int SalesmanId { get; set; }
        public Salesman? Salesman { get; set; }

        [MaxLength(150)]
        public string CustomerName { get; set; } = string.Empty;

        public decimal Rating { get; set; }

        [MaxLength(1000)]
        public string? Comment { get; set; }

        public DateTime ReviewDate { get; set; }
    }
}