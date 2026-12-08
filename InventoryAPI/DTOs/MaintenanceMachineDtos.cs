namespace InventoryAPI.DTOs
{
    public class MaintenanceMachineCreateDto
    {
        public string AssetCode { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string? ResponsibleTechnician { get; set; }
        public string? Status { get; set; }
        public List<PreventiveTaskCreateDto>? PreventiveTasks { get; set; }
        public List<WorkOrderCreateDto>? WorkOrders { get; set; }
    }

    public class PreventiveTaskCreateDto
    {
        public string? TaskNumber { get; set; }
        public string MaintenanceTaskType { get; set; } = string.Empty;
        public string? Frequency { get; set; }
        public DateTime? LastMaintenanceDate { get; set; }
        public DateTime? NextMaintenanceDate { get; set; }
        public string? Status { get; set; }
    }

    public class WorkOrderCreateDto
    {
        public string? WorkOrderNumber { get; set; }
        public DateTime? OrderDate { get; set; }
        public string? ProblemType { get; set; }
        public string? ProblemDescription { get; set; }
        public string? FailureReason { get; set; }
        public string? SpareParts { get; set; }
        public string? Status { get; set; }
        public string? ResponsibleTechnician { get; set; }
    }

    public class MachineLookupDto
    {
        public int Id { get; set; }
        public string AssetCode { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string? ResponsibleTechnician { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class MaintenanceMachineDto : MachineLookupDto
    {
        public List<PreventiveTaskDto> PreventiveTasks { get; set; } = new();
        public List<WorkOrderDto> WorkOrders { get; set; } = new();
    }

    public class PreventiveTaskDto
    {
        public int Id { get; set; }
        public string TaskNumber { get; set; } = string.Empty;
        public int MaintenanceMachineId { get; set; }
        public string AssetCode { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string? ResponsibleTechnician { get; set; }
        public string MaintenanceTaskType { get; set; } = string.Empty;
        public string? Frequency { get; set; }
        public DateTime? LastMaintenanceDate { get; set; }
        public DateTime? NextMaintenanceDate { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class WorkOrderDto
    {
        public int Id { get; set; }
        public string WorkOrderNumber { get; set; } = string.Empty;
        public DateTime OrderDate { get; set; }
        public int MaintenanceMachineId { get; set; }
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
