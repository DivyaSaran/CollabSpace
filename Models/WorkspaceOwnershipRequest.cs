using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CollabSpace.Models
{
    public class WorkspaceOwnershipRequest
    {
        [Key]
        public int Id { get; set; }

        public int WorkspaceId { get; set; }
        [ForeignKey(nameof(WorkspaceId))]
        public Workspace Workspace { get; set; } = null!;

        [Required]
        public string FromUserId { get; set; } = string.Empty;
        [ForeignKey(nameof(FromUserId))]
        public User FromUser { get; set; } = null!;

        [Required]
        public string ToUserId { get; set; } = string.Empty;
        [ForeignKey(nameof(ToUserId))]
        public User ToUser { get; set; } = null!;

        /// <summary>
        /// "Remove" (full handoff: current manager becomes Member)
        /// or "Continue" (shared ownership: both become "Shared owner")
        /// </summary>
        [Required]
        public string TransferMode { get; set; } = "Remove";

        /// <summary>
        /// "Pending", "Accepted", or "Rejected"
        /// </summary>
        [Required]
        public string Status { get; set; } = "Pending";

        /// <summary>
        /// Stores the rejection notice shown to FromUser once ToUser rejects
        /// </summary>
        public string? SenderNotice { get; set; }
        public bool IsNoticeDismissed { get; set; } = false;

        public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
        public DateTime? RespondedAt { get; set; }
    }
}