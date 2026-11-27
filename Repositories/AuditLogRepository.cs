using CollabSpace.Data;
using CollabSpace.Models;
using Microsoft.EntityFrameworkCore;

namespace CollabSpace.Repositories
{
    public class AuditLogRepository : IAuditLogRepository
    {
        private readonly ApplicationDbContext _context;

        public AuditLogRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task LogAsync(string? userId, string userEmail, string action, string category, string details)
        {
            var log = new AuditLog
            {
                UserId = userId,
                UserEmail = userEmail,
                Action = action,
                Category = category,
                Details = details,
                Timestamp = DateTime.UtcNow
            };

            _context.AuditLogs.Add(log);
            await _context.SaveChangesAsync();
        }

        public async Task<(IEnumerable<AuditLog> Logs, int TotalCount)> GetPagedLogsAsync(
            int pageNumber,
            int pageSize,
            string? categoryFilter = null,
            string? searchTerm = null)
        {
            var query = _context.AuditLogs.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(categoryFilter) && categoryFilter != "All")
            {
                query = query.Where(a => a.Category == categoryFilter);
            }

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim().ToLower();
                query = query.Where(a =>
                    a.UserEmail.ToLower().Contains(term) ||
                    a.Action.ToLower().Contains(term) ||
                    a.Details.ToLower().Contains(term));
            }

            var totalCount = await query.CountAsync();

            var logs = await query
                .OrderByDescending(a => a.Timestamp)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (logs, totalCount);
        }
    }
}