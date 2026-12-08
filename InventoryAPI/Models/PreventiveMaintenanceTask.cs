using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryAPI.Models
{
    /// <summary>
    /// Represents a preventive maintenance task for a maintenance machine.
    /// </summary>
    public class PreventiveMaintenanceTask
    {
        public int Id { get; set; }

        [Required, MaxLength(50)]
        public string TaskNumber { get; set; } = string.Empty; // PM001

        [Required]
        public int MaintenanceMachineId { get; set; }

        [ForeignKey(nameof(MaintenanceMachineId))]
        public MaintenanceMachine? MaintenanceMachine { get; set; }

        [Required, MaxLength(250)]
        public string MaintenanceTaskType { get; set; } = string.Empty; // نوع مهمة الصيانة الدورية

        [MaxLength(100)]
        public string? Frequency { get; set; } // كل 30 يوم

        public DateTime? LastMaintenanceDate { get; set; }
        public DateTime? NextMaintenanceDate { get; set; }

        [MaxLength(50)]
        public string Status { get; set; } = "نشط";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
    }
}
