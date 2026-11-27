using CollabSpace.Models;

namespace CollabSpace.Repositories
{
    public interface IAuditLogRepository
    {
        Task LogAsync(string? userId, string userEmail, string action, string category, string details);
        Task<(IEnumerable<AuditLog> Logs, int TotalCount)> GetPagedLogsAsync(
            int pageNumber,
            int pageSize,
            string? categoryFilter = null,
            string? searchTerm = null);
    }
}