using System;

namespace CollabSpace.DTOs
{
    public class WorkspaceOwnershipRequestDto
    {
        public int Id { get; set; }
        public int WorkspaceId { get; set; }
        public string WorkspaceName { get; set; } = string.Empty;
        public string FromUserId { get; set; } = string.Empty;
        public string FromUserName { get; set; } = string.Empty;
        public string ToUserId { get; set; } = string.Empty;
        public string ToUserName { get; set; } = string.Empty;
        public string TransferMode { get; set; } = "Remove";
        public string Status { get; set; } = "Pending";
        public string? SenderNotice { get; set; }
        public DateTime RequestedAt { get; set; }
    }
}