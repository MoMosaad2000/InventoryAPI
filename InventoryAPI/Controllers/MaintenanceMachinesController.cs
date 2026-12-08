using InventoryAPI.Data;
using InventoryAPI.DTOs;
using InventoryAPI.Models;
using InventoryAPI.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [HasPermission("maintenance:manage")]
    public class MaintenanceMachinesController : ControllerBase
    {
        private readonly InventoryDbContext _db;

        public MaintenanceMachinesController(InventoryDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<MaintenanceMachineDto>>> GetAll()
        {
            var list = await _db.MaintenanceMachines
                .Include(x => x.PreventiveTasks)
                .Include(x => x.WorkOrders)
                .OrderByDescending(x => x.Id)
                .ToListAsync();

            return Ok(list.Select(MapMachine).ToList());
        }

        [HttpGet("lookup")]
        public async Task<ActionResult<IEnumerable<MachineLookupDto>>> Lookup()
        {
            var list = await _db.MaintenanceMachines
                .OrderBy(x => x.AssetCode)
                .Select(x => new MachineLookupDto
                {
                    Id = x.Id,
                    AssetCode = x.AssetCode,
                    AssetName = x.AssetName,
                    ResponsibleTechnician = x.ResponsibleTechnician,
                    Status = x.Status
                })
                .ToListAsync();

            return Ok(list);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<MaintenanceMachineDto>> GetById(int id)
        {
            var machine = await _db.MaintenanceMachines
                .Include(x => x.PreventiveTasks)
                .Include(x => x.WorkOrders)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (machine == null)
                return NotFound(new { message = "المعدة غير موجودة" });

            return Ok(MapMachine(machine));
        }

        [HttpPost]
        public async Task<ActionResult<MaintenanceMachineDto>> Create(MaintenanceMachineCreateDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.AssetCode))
                return BadRequest(new { message = "رقم المعدة مطلوب" });

            if (string.IsNullOrWhiteSpace(dto.AssetName))
                return BadRequest(new { message = "اسم المعدة مطلوب" });

            var assetCode = dto.AssetCode.Trim();

            if (await _db.MaintenanceMachines.AnyAsync(x => x.AssetCode == assetCode))
                return BadRequest(new { message = "رقم المعدة / الباركود موجود قبل كده" });

            var machine = new MaintenanceMachine
            {
                AssetCode = assetCode,
                AssetName = dto.AssetName.Trim(),
                ResponsibleTechnician = dto.ResponsibleTechnician?.Trim(),
                Status = string.IsNullOrWhiteSpace(dto.Status) ? "نشط" : dto.Status.Trim(),
                CreatedAt = DateTime.UtcNow
            };

            _db.MaintenanceMachines.Add(machine);
            await _db.SaveChangesAsync();

            foreach (var task in dto.PreventiveTasks ?? new List<PreventiveTaskCreateDto>())
            {
                if (!string.IsNullOrWhiteSpace(task.MaintenanceTaskType))
                    _db.PreventiveMaintenanceTasks.Add(await BuildPreventiveTask(machine.Id, task));
            }

            foreach (var order in dto.WorkOrders ?? new List<WorkOrderCreateDto>())
            {
                if (!string.IsNullOrWhiteSpace(order.ProblemType) || !string.IsNullOrWhiteSpace(order.ProblemDescription))
                    _db.MaintenanceWorkOrders.Add(await BuildWorkOrder(machine.Id, order, machine.ResponsibleTechnician));
            }

            await _db.SaveChangesAsync();

            var savedMachine = await _db.MaintenanceMachines
                .Include(x => x.PreventiveTasks)
                .Include(x => x.WorkOrders)
                .FirstAsync(x => x.Id == machine.Id);

            return CreatedAtAction(nameof(GetById), new { id = savedMachine.Id }, MapMachine(savedMachine));
        }

        [HttpPut("{id:int}")]
        public async Task<ActionResult<MaintenanceMachineDto>> Update(int id, MaintenanceMachineCreateDto dto)
        {
            var machine = await _db.MaintenanceMachines
                .Include(x => x.PreventiveTasks)
                .Include(x => x.WorkOrders)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (machine == null)
                return NotFound(new { message = "المعدة غير موجودة" });

            if (string.IsNullOrWhiteSpace(dto.AssetCode))
                return BadRequest(new { message = "رقم المعدة مطلوب" });

            if (string.IsNullOrWhiteSpace(dto.AssetName))
                return BadRequest(new { message = "اسم المعدة مطلوب" });

            var assetCode = dto.AssetCode.Trim();

            if (await _db.MaintenanceMachines.AnyAsync(x => x.Id != id && x.AssetCode == assetCode))
                return BadRequest(new { message = "رقم المعدة / الباركود موجود قبل كده" });

            machine.AssetCode = assetCode;
            machine.AssetName = dto.AssetName.Trim();
            machine.ResponsibleTechnician = dto.ResponsibleTechnician?.Trim();
            machine.Status = string.IsNullOrWhiteSpace(dto.Status) ? "نشط" : dto.Status.Trim();
            machine.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            var updatedMachine = await _db.MaintenanceMachines
                .Include(x => x.PreventiveTasks)
                .Include(x => x.WorkOrders)
                .FirstAsync(x => x.Id == id);

            return Ok(MapMachine(updatedMachine));
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var machine = await _db.MaintenanceMachines.FindAsync(id);

            if (machine == null)
                return NotFound(new { message = "المعدة غير موجودة" });

            _db.MaintenanceMachines.Remove(machine);
            await _db.SaveChangesAsync();

            return NoContent();
        }

        [HttpPost("{machineId:int}/preventive-tasks")]
        public async Task<ActionResult<PreventiveTaskDto>> CreatePreventiveTask(int machineId, PreventiveTaskCreateDto dto)
        {
            var machine = await _db.MaintenanceMachines.FindAsync(machineId);
            if (machine == null)
                return NotFound(new { message = "المعدة غير موجودة" });

            if (string.IsNullOrWhiteSpace(dto.MaintenanceTaskType))
                return BadRequest(new { message = "نوع مهمة الصيانة مطلوب" });

            var task = await BuildPreventiveTask(machineId, dto);
            _db.PreventiveMaintenanceTasks.Add(task);
            await _db.SaveChangesAsync();

            return Ok(MapPreventiveTask(task, machine));
        }

        [HttpPut("preventive-tasks/{taskId:int}")]
        public async Task<ActionResult<PreventiveTaskDto>> UpdatePreventiveTask(int taskId, PreventiveTaskCreateDto dto)
        {
            var task = await _db.PreventiveMaintenanceTasks
                .Include(x => x.MaintenanceMachine)
                .FirstOrDefaultAsync(x => x.Id == taskId);

            if (task == null)
                return NotFound(new { message = "مهمة الصيانة غير موجودة" });

            if (string.IsNullOrWhiteSpace(dto.MaintenanceTaskType))
                return BadRequest(new { message = "نوع مهمة الصيانة مطلوب" });

            task.TaskNumber = string.IsNullOrWhiteSpace(dto.TaskNumber) ? task.TaskNumber : dto.TaskNumber.Trim();
            task.MaintenanceTaskType = dto.MaintenanceTaskType.Trim();
            task.Frequency = dto.Frequency?.Trim();
            task.LastMaintenanceDate = dto.LastMaintenanceDate;
            task.NextMaintenanceDate = dto.NextMaintenanceDate;
            task.Status = string.IsNullOrWhiteSpace(dto.Status) ? "نشط" : dto.Status.Trim();
            task.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            return Ok(MapPreventiveTask(task, task.MaintenanceMachine));
        }

        [HttpDelete("preventive-tasks/{taskId:int}")]
        public async Task<IActionResult> DeletePreventiveTask(int taskId)
        {
            var task = await _db.PreventiveMaintenanceTasks.FindAsync(taskId);
            if (task == null)
                return NotFound(new { message = "مهمة الصيانة غير موجودة" });

            _db.PreventiveMaintenanceTasks.Remove(task);
            await _db.SaveChangesAsync();

            return NoContent();
        }

        [HttpPost("{machineId:int}/work-orders")]
        public async Task<ActionResult<WorkOrderDto>> CreateWorkOrder(int machineId, WorkOrderCreateDto dto)
        {
            var machine = await _db.MaintenanceMachines.FindAsync(machineId);
            if (machine == null)
                return NotFound(new { message = "المعدة غير موجودة" });

            if (string.IsNullOrWhiteSpace(dto.ProblemType) && string.IsNullOrWhiteSpace(dto.ProblemDescription))
                return BadRequest(new { message = "اكتب نوع المشكلة أو وصف المشكلة" });

            var order = await BuildWorkOrder(machineId, dto, machine.ResponsibleTechnician);
            _db.MaintenanceWorkOrders.Add(order);
            await _db.SaveChangesAsync();

            return Ok(MapWorkOrder(order, machine));
        }

        [HttpPut("work-orders/{orderId:int}")]
        public async Task<ActionResult<WorkOrderDto>> UpdateWorkOrder(int orderId, WorkOrderCreateDto dto)
        {
            var order = await _db.MaintenanceWorkOrders
                .Include(x => x.MaintenanceMachine)
                .FirstOrDefaultAsync(x => x.Id == orderId);

            if (order == null)
                return NotFound(new { message = "أمر الصيانة غير موجود" });

            if (string.IsNullOrWhiteSpace(dto.ProblemType) && string.IsNullOrWhiteSpace(dto.ProblemDescription))
                return BadRequest(new { message = "اكتب نوع المشكلة أو وصف المشكلة" });

            order.WorkOrderNumber = string.IsNullOrWhiteSpace(dto.WorkOrderNumber) ? order.WorkOrderNumber : dto.WorkOrderNumber.Trim();
            order.OrderDate = dto.OrderDate ?? order.OrderDate;
            order.ProblemType = dto.ProblemType?.Trim();
            order.ProblemDescription = dto.ProblemDescription?.Trim();
            order.FailureReason = dto.FailureReason?.Trim();
            order.SpareParts = dto.SpareParts?.Trim();
            order.Status = string.IsNullOrWhiteSpace(dto.Status) ? "مفتوح" : dto.Status.Trim();
            order.ResponsibleTechnician = string.IsNullOrWhiteSpace(dto.ResponsibleTechnician)
                ? order.MaintenanceMachine?.ResponsibleTechnician
                : dto.ResponsibleTechnician.Trim();
            order.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            return Ok(MapWorkOrder(order, order.MaintenanceMachine));
        }

        [HttpDelete("work-orders/{orderId:int}")]
        public async Task<IActionResult> DeleteWorkOrder(int orderId)
        {
            var order = await _db.MaintenanceWorkOrders.FindAsync(orderId);
            if (order == null)
                return NotFound(new { message = "أمر الصيانة غير موجود" });

            _db.MaintenanceWorkOrders.Remove(order);
            await _db.SaveChangesAsync();

            return NoContent();
        }

        private async Task<PreventiveMaintenanceTask> BuildPreventiveTask(int machineId, PreventiveTaskCreateDto dto)
        {
            return new PreventiveMaintenanceTask
            {
                MaintenanceMachineId = machineId,
                TaskNumber = string.IsNullOrWhiteSpace(dto.TaskNumber)
                    ? await GeneratePreventiveTaskNumber()
                    : dto.TaskNumber.Trim(),
                MaintenanceTaskType = dto.MaintenanceTaskType.Trim(),
                Frequency = dto.Frequency?.Trim(),
                LastMaintenanceDate = dto.LastMaintenanceDate,
                NextMaintenanceDate = dto.NextMaintenanceDate,
                Status = string.IsNullOrWhiteSpace(dto.Status) ? "نشط" : dto.Status.Trim(),
                CreatedAt = DateTime.UtcNow
            };
        }

        private async Task<MaintenanceWorkOrder> BuildWorkOrder(int machineId, WorkOrderCreateDto dto, string? defaultTech)
        {
            return new MaintenanceWorkOrder
            {
                MaintenanceMachineId = machineId,
                WorkOrderNumber = string.IsNullOrWhiteSpace(dto.WorkOrderNumber)
                    ? await GenerateWorkOrderNumber()
                    : dto.WorkOrderNumber.Trim(),
                OrderDate = dto.OrderDate ?? DateTime.UtcNow,
                ProblemType = dto.ProblemType?.Trim(),
                ProblemDescription = dto.ProblemDescription?.Trim(),
                FailureReason = dto.FailureReason?.Trim(),
                SpareParts = dto.SpareParts?.Trim(),
                Status = string.IsNullOrWhiteSpace(dto.Status) ? "مفتوح" : dto.Status.Trim(),
                ResponsibleTechnician = string.IsNullOrWhiteSpace(dto.ResponsibleTechnician)
                    ? defaultTech
                    : dto.ResponsibleTechnician.Trim(),
                CreatedAt = DateTime.UtcNow
            };
        }

        private async Task<string> GeneratePreventiveTaskNumber()
        {
            var count = await _db.PreventiveMaintenanceTasks.CountAsync() + 1;
            return $"PM{count:000}";
        }

        private async Task<string> GenerateWorkOrderNumber()
        {
            var count = await _db.MaintenanceWorkOrders.CountAsync() + 1;
            return $"W{count:000}";
        }

        private static MaintenanceMachineDto MapMachine(MaintenanceMachine x)
        {
            return new MaintenanceMachineDto
            {
                Id = x.Id,
                AssetCode = x.AssetCode,
                AssetName = x.AssetName,
                ResponsibleTechnician = x.ResponsibleTechnician,
                Status = x.Status,
                PreventiveTasks = x.PreventiveTasks
                    .OrderBy(t => t.Id)
                    .Select(t => MapPreventiveTask(t, x))
                    .ToList(),
                WorkOrders = x.WorkOrders
                    .OrderBy(t => t.Id)
                    .Select(w => MapWorkOrder(w, x))
                    .ToList()
            };
        }

        private static PreventiveTaskDto MapPreventiveTask(PreventiveMaintenanceTask t, MaintenanceMachine? machine)
        {
            return new PreventiveTaskDto
            {
                Id = t.Id,
                TaskNumber = t.TaskNumber,
                MaintenanceMachineId = t.MaintenanceMachineId,
                AssetCode = machine?.AssetCode ?? string.Empty,
                AssetName = machine?.AssetName ?? string.Empty,
                ResponsibleTechnician = machine?.ResponsibleTechnician,
                MaintenanceTaskType = t.MaintenanceTaskType,
                Frequency = t.Frequency,
                LastMaintenanceDate = t.LastMaintenanceDate,
                NextMaintenanceDate = t.NextMaintenanceDate,
                Status = t.Status
            };
        }

        private static WorkOrderDto MapWorkOrder(MaintenanceWorkOrder w, MaintenanceMachine? machine)
        {
            return new WorkOrderDto
            {
                Id = w.Id,
                WorkOrderNumber = w.WorkOrderNumber,
                OrderDate = w.OrderDate,
                MaintenanceMachineId = w.MaintenanceMachineId,
                AssetCode = machine?.AssetCode ?? string.Empty,
                AssetName = machine?.AssetName ?? string.Empty,
                ResponsibleTechnician = w.ResponsibleTechnician ?? machine?.ResponsibleTechnician,
                ProblemType = w.ProblemType,
                ProblemDescription = w.ProblemDescription,
                FailureReason = w.FailureReason,
                SpareParts = w.SpareParts,
                Status = w.Status
            };
        }
    }
}
