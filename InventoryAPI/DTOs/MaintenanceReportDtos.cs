namespace InventoryAPI.DTOs
{
    public class PreventiveTaskReportDto
    {
        public string TaskNumber { get; set; } = string.Empty;
        public string AssetCode { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string? ResponsibleTechnician { get; set; }
        public string MaintenanceTaskType { get; set; } = string.Empty;
        public string? Frequency { get; set; }
        public DateTime? LastMaintenanceDate { get; set; }
        public DateTime? NextMaintenanceDate { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class WorkOrderReportDto
    {
        public string WorkOrderNumber { get; set; } = string.Empty;
        public DateTime OrderDate { get; set; }
        public string AssetCode { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string? ResponsibleTechnician { get; set; }
        public string? ProblemType { get; set; }
        public string? ProblemDescription { get; set; }
        public string? FailureReason { get; set; }
        public string? SpareParts { get; set; }
        public string Status { get; set; } = string.Empty;
    }
}
