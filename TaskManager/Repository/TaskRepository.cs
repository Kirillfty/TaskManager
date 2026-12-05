using Microsoft.EntityFrameworkCore;
using TaskManager.Entities;
namespace TaskManager.Repository
{
    public class TaskRepository : ITaskRepository
    {
        public ApplicationDB _context;
        public TaskRepository(ApplicationDB context)
        {
            _context = context;
        }

        public async Task<bool> Create(TaskItem taskItem)
        {
            _context.Tasks.Add(taskItem);
            // Дата создания фиксируется сервером в UTC
            taskItem.CreateDate = DateTime.UtcNow;
            // Если клиент не указал статус — задача попадает в очередь
            if (string.IsNullOrWhiteSpace(taskItem.Status))
                taskItem.Status = "Pending";
            try
            {
                _context.SaveChanges();
            }
            catch (Exception)
            {
                return false;
            }
            return true;
        }

        public async Task<bool> Delete(int id)
        {
            var task = _context.Tasks.FirstOrDefault(x => x.Id == id);

            if (task != null)
            {
                _context.Tasks.Remove(task);
                _context.SaveChanges();
                return true;
            }
            return false;
        }

        public async Task<List<TaskItem>> GetAllTaskByUser(int userId,CancellationToken ct)
        {
            return await  _context.Tasks.AsNoTracking().Where(x => x.UserId == userId).ToListAsync(ct);
        }

        public async Task<List<TaskItem>> GetAll(string? status, int? userId, CancellationToken ct)
        {
            var query = _context.Tasks.AsNoTracking();

            if (userId is not null)
                query = query.Where(x => x.UserId == userId);

            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(x => x.Status == status);

            return await query.ToListAsync(ct);
        }

        public async Task<TaskItem?> GetById(int id)
        {
            return await _context.Tasks.FirstOrDefaultAsync(u => u.Id == id);
        }

        public async Task<TaskItem?> GetById(int id, CancellationToken ct)
        {
            return await _context.Tasks.FirstOrDefaultAsync(u => u.Id == id, ct);
        }

        public bool Update(TaskItem taskItem)
        {
            try
            {
                // taskItem уже отслеживается (получен через GetById) — Update не нужен
                _context.SaveChanges();
            }
            catch (Exception ex)
            {
                return false;
            }
            return true;
        }
    }
}