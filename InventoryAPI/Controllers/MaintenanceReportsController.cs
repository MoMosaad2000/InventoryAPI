using InventoryAPI.Data;
using InventoryAPI.DTOs;
using InventoryAPI.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [HasPermission("maintenance:manage")]
    public class MaintenanceReportsController : ControllerBase
    {
        private readonly InventoryDbContext _db;

        public MaintenanceReportsController(InventoryDbContext db)
        {
            _db = db;
        }

        [HttpGet("preventive-tasks")]
        public async Task<ActionResult<IEnumerable<PreventiveTaskReportDto>>> PreventiveTasks(
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to,
            [FromQuery] int? machineId)
        {
            var query = _db.PreventiveMaintenanceTasks
                .Include(x => x.MaintenanceMachine)
                .AsQueryable();

            if (machineId.HasValue && machineId.Value > 0)
                query = query.Where(x => x.MaintenanceMachineId == machineId.Value);

            if (from.HasValue)
                query = query.Where(x => x.NextMaintenanceDate == null || x.NextMaintenanceDate.Value.Date >= from.Value.Date);

            if (to.HasValue)
                query = query.Where(x => x.NextMaintenanceDate == null || x.NextMaintenanceDate.Value.Date <= to.Value.Date);

            var rows = await query
                .OrderBy(x => x.NextMaintenanceDate)
                .ThenBy(x => x.TaskNumber)
                .Select(x => new PreventiveTaskReportDto
                {
                    TaskNumber = x.TaskNumber,
                    AssetCode = x.MaintenanceMachine != null ? x.MaintenanceMachine.AssetCode : string.Empty,
                    AssetName = x.MaintenanceMachine != null ? x.MaintenanceMachine.AssetName : string.Empty,
                    ResponsibleTechnician = x.MaintenanceMachine != null ? x.MaintenanceMachine.ResponsibleTechnician : string.Empty,
                    MaintenanceTaskType = x.MaintenanceTaskType,
                    Frequency = x.Frequency,
                    LastMaintenanceDate = x.LastMaintenanceDate,
                    NextMaintenanceDate = x.NextMaintenanceDate,
                    Status = x.Status
                })
                .ToListAsync();

            return Ok(rows);
        }

        [HttpGet("work-orders")]
        public async Task<ActionResult<IEnumerable<WorkOrderReportDto>>> WorkOrders(
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to,
            [FromQuery] int? machineId)
        {
            var query = _db.MaintenanceWorkOrders
                .Include(x => x.MaintenanceMachine)
                .AsQueryable();

            if (machineId.HasValue && machineId.Value > 0)
                query = query.Where(x => x.MaintenanceMachineId == machineId.Value);

            if (from.HasValue)
                query = query.Where(x => x.OrderDate.Date >= from.Value.Date);

            if (to.HasValue)
                query = query.Where(x => x.OrderDate.Date <= to.Value.Date);

            var rows = await query
                .OrderByDescending(x => x.OrderDate)
                .ThenBy(x => x.WorkOrderNumber)
                .Select(x => new WorkOrderReportDto
                {
                    WorkOrderNumber = x.WorkOrderNumber,
                    OrderDate = x.OrderDate,
                    AssetCode = x.MaintenanceMachine != null ? x.MaintenanceMachine.AssetCode : string.Empty,
                    AssetName = x.MaintenanceMachine != null ? x.MaintenanceMachine.AssetName : string.Empty,
                    ResponsibleTechnician = x.ResponsibleTechnician ?? (x.MaintenanceMachine != null ? x.MaintenanceMachine.ResponsibleTechnician : string.Empty),
                    ProblemType = x.ProblemType,
                    ProblemDescription = x.ProblemDescription,
                    FailureReason = x.FailureReason,
                    SpareParts = x.SpareParts,
                    Status = x.Status
                })
                .ToListAsync();

            return Ok(rows);
        }
    }
}
