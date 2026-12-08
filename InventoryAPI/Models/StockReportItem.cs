namespace InventoryAPI.Models
{
    public class StockReportItem
    {
        public string SequenceNumber { get; set; } = "";
        public string ProductCode { get; set; } = "";
        public string ProductName { get; set; } = "";
        public DateTime TransferDate { get; set; }
        public string VoucherType { get; set; } = "";
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public string OperatingOrder { get; set; } = "";

        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalCost { get; set; }

        public decimal BalanceQty { get; set; }
        public decimal BalanceCost { get; set; }
    }
}