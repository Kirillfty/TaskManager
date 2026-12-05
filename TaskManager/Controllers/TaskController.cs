using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskManager.Entities;
using TaskManager.Repository;

namespace TaskManager.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/[controller]")]
    public class TaskController : ControllerBase
    {
        private readonly ITaskRepository _repository;

        public record TaskItemRequest(string Title, string Description, string Status);
        public record UpdateTaskRequest(int Id, string Title, string Description, string Status, int UserId);

        public TaskController(ITaskRepository repository)
        {
            _repository = repository;
        }

        /// <summary>Id текущего пользователя из claim Name (кладётся JwtCreator).</summary>
        private int CurrentUserId =>
            int.Parse(User.FindFirstValue(ClaimTypes.Name)
                      ?? throw new UnauthorizedAccessException("В токене нет идентификатора пользователя"));

        private bool IsAdmin => User.IsInRole(UserRole.Admin);

        [HttpGet]
        public async Task<List<TaskItem>> GetAll([FromQuery] string? status, CancellationToken ct)
        {
            // Владелец видит только свои задачи, админ — все
            var userId = IsAdmin ? (int?)null : CurrentUserId;
            return await _repository.GetAll(status, userId, ct);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<TaskItem>> GetById([FromRoute] int id, CancellationToken ct)
        {
            var task = await _repository.GetById(id);
            if (task is null) return NotFound();
            if (!IsAdmin && task.UserId != CurrentUserId) return Forbid();
            return task;
        }

        [HttpPost]
        public async Task<ActionResult<TaskItem>> CreateTask([FromBody] TaskItemRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Title))
                return BadRequest("Title is required");

            var item = new TaskItem
            {
                Title = request.Title.Trim(),
                Description = request.Description ?? string.Empty,
                Status = request.Status ?? "Pending",
                UserId = CurrentUserId
            };

            if (!await _repository.Create(item))
                return BadRequest("Task cannot be created");

            return CreatedAtAction(nameof(GetById), new { id = item.Id }, item);
        }

        [HttpPut]
        public async Task<IActionResult> UpdateTask([FromBody] UpdateTaskRequest? request, CancellationToken ct)
        {
            if (request is null) return BadRequest();
            if (string.IsNullOrWhiteSpace(request.Title)) return BadRequest("Title is required");

            var existing = await _repository.GetById(request.Id, ct);
            if (existing is null) return NotFound();

            // Чужую задачу редактировать нельзя (админ — можно)
            var userId = CurrentUserId;
            if (!IsAdmin && existing.UserId != userId) return Forbid();

            existing.Title = request.Title.Trim();
            existing.Description = request.Description ?? string.Empty;
            existing.Status = request.Status ?? existing.Status;

            if (!_repository.Update(existing))
                return BadRequest("Task cannot be updated");

            return Ok();
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete([FromRoute] int id, CancellationToken ct)
        {
            var task = await _repository.GetById(id, ct);
            if (task is null) return NotFound();
            if (!IsAdmin && task.UserId != CurrentUserId) return Forbid();

            await _repository.Delete(id);
            return Ok();
        }

        /// <summary>
        /// Задачи пользователя. Канонический маршрут — /api/Task/by-user/{userId}.
        /// Второй маршрут оставлен для совместимости: фронт исторически вызывал /by-user{userId}.
        /// </summary>
        [HttpGet("by-user/{userId:int}")]
        [HttpGet("/by-user{userId:int}")]
        public async Task<ActionResult<List<TaskItem>>> GetAllByUser([FromRoute] int userId, CancellationToken ct)
        {
            // Чужие задачи недоступны: свой id или админ
            if (!IsAdmin && userId != CurrentUserId) return Forbid();
            return await _repository.GetAllTaskByUser(userId, ct);
        }
    }
}
