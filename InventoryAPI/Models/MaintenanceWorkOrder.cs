using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryAPI.Models
{
    /// <summary>
    /// Represents a maintenance work order for a maintenance machine.
    /// </summary>
    public class MaintenanceWorkOrder
    {
        public int Id { get; set; }

        [Required, MaxLength(50)]
        public string WorkOrderNumber { get; set; } = string.Empty; // W001

        public DateTime OrderDate { get; set; } = DateTime.UtcNow;

        [Required]
        public int MaintenanceMachineId { get; set; }

        [ForeignKey(nameof(MaintenanceMachineId))]
        public MaintenanceMachine? MaintenanceMachine { get; set; }

        [MaxLength(150)]
        public string? ProblemType { get; set; } // عطل كهرباء / ميكانيكا / إلكتروني

        [MaxLength(1000)]
        public string? ProblemDescription { get; set; }

        [MaxLength(1000)]
        public string? FailureReason { get; set; }

        [MaxLength(1000)]
        public string? SpareParts { get; set; }

        [MaxLength(50)]
        public string Status { get; set; } = "مفتوح";

        [MaxLength(150)]
        public string? ResponsibleTechnician { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
    }
}
