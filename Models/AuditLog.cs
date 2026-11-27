namespace CollabSpace.Models
{
    public class AuditLog
    {
        public int Id { get; set; }
        public string? UserId { get; set; }
        public string UserEmail { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;      // e.g., "User Login", "Create Workspace", "Role Assigned"
        public string Category { get; set; } = string.Empty;    // e.g., "Authentication", "Workspace", "UserManagement", "RoleManagement"
        public string Details { get; set; } = string.Empty;     // Human-readable summary
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }
}