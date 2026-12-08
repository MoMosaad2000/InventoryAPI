using System.ComponentModel.DataAnnotations;

namespace InventoryAPI.Models
{
    public class MaintenanceMachine
    {
        public int Id { get; set; }

        [Required, MaxLength(50)]
        public string AssetCode { get; set; } = string.Empty; // رقم الأصل / الباركود A001

        [Required, MaxLength(200)]
        public string AssetName { get; set; } = string.Empty; // اسم الأصل / المعدة

        [MaxLength(150)]
        public string? ResponsibleTechnician { get; set; } // الفني المسؤول

        [MaxLength(50)]
        public string Status { get; set; } = "نشط";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        public ICollection<PreventiveMaintenanceTask> PreventiveTasks { get; set; } = new List<PreventiveMaintenanceTask>();
        public ICollection<MaintenanceWorkOrder> WorkOrders { get; set; } = new List<MaintenanceWorkOrder>();
    }
}
