// Models/OperationOrders.cs
using System;
using System.Collections.Generic;

namespace InventoryAPI.Models
{
    public class OperationOrders
    {
        public int Id { get; set; }


        public int OrderNumber { get; set; }


        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

 
        public string CustomerName { get; set; } = "";

        public DateTime? SalesOrderDate { get; set; }


        public DateTime ProductionDate { get; set; }

        public bool IsClosed { get; set; }
        public DateTime? ClosedAt { get; set; }

        public List<OperationOrderItem> Items { get; set; } = new();
    }

    public class OperationOrderItem
    {
        public int Id { get; set; }

        // FK
        public int OperationOrderId { get; set; }

        // Navigation
        public OperationOrders OperationOrder { get; set; } = null!;

        public string ProductName { get; set; } = "";
        public string ProductCode { get; set; } = "";
        public string Unit { get; set; } = "";
        public decimal Quantity { get; set; }
        public string? ColorCode { get; set; }
        public double ProductionDurationHours { get; set; }

        public double TotalProductionHours => (double)Quantity * ProductionDurationHours;
    }

    // ====== DTOs ======

    public class OperationOrderCreateDto
    {
        public int? Id { get; set; }
        public int? RequestedOrderNumber { get; set; }
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public DateTime? SalesOrderDate { get; set; }
        public DateTime ProductionDate { get; set; }
        public List<OperationOrderItemCreateDto> Items { get; set; } = new();
    }

    public class OperationOrderItemCreateDto
    {
        public int Id { get; set; } // 0 = ??? ????
        public string? ProductName { get; set; }
        public string? ProductCode { get; set; }
        public string? Unit { get; set; }
        public decimal Quantity { get; set; }
        public string? ColorCode { get; set; }
        public double ProductionDurationHours { get; set; }
    }

    public class FinalProductSearchResultDto
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string Unit { get; set; } = "";
        public string? ColorCode { get; set; }
        public double ProductionDurationHours { get; set; }
    }

    public class CustomerLookupDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }
}