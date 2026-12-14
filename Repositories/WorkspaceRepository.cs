using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AutoMapper;
using CollabSpace.Data;
using CollabSpace.DTOs;
using CollabSpace.Models;
using Microsoft.EntityFrameworkCore;

namespace CollabSpace.Repositories
{
    public class WorkspaceRepository : IWorkspaceRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly IMapper _mapper;

        public WorkspaceRepository(ApplicationDbContext context, IMapper mapper)
        {
            _context = context;
            _mapper = mapper;
        }

        private static string NormalizeWorkspaceRole(string? role) =>
           role switch
           {
              "WorkspaceAdmin" or "WorkspaceManager" or "Workspace Manager" => "Workspace Manager",
              "SharedOwner" or "Shared owner" => "Shared owner",
              _ => role ?? "None"
           };

        private static bool IsOwnerOrManagerRole(string? role)
        {
            var normalized = NormalizeWorkspaceRole(role);
            return normalized is "Workspace Manager" or "Shared owner";
        }

        public async Task<IEnumerable<WorkspaceDto>> GetUserWorkspacesAsync(string userId)
        {
            var memberships = await _context.WorkspaceMembers
                .AsNoTracking()
                .Include(wm => wm.Workspace)
                .Where(wm => wm.UserId == userId)
                .ToListAsync();

            return memberships.Select(wm =>
            {
                var dto = _mapper.Map<WorkspaceDto>(wm.Workspace);
                dto.CurrentUserRole = NormalizeWorkspaceRole(wm.WorkspaceRole);
                return dto;
            });
        }

        public async Task<IEnumerable<WorkspaceDto>> GetAllWorkspacesAsync(string currentUserId)
        {
            var workspaces = await _context.Workspaces
                .AsNoTracking()
                .Include(w => w.Members)
                .ToListAsync();

            return workspaces.Select(w =>
            {
                var dto = _mapper.Map<WorkspaceDto>(w);
                var membership = w.Members.FirstOrDefault(m => m.UserId == currentUserId);
                dto.CurrentUserRole = NormalizeWorkspaceRole(membership?.WorkspaceRole);
                return dto;
            });
        }

        public async Task<Workspace?> GetByIdAsync(int id)
        {
            return await _context.Workspaces.FindAsync(id);
        }

        public async Task<WorkspaceDto?> GetWorkspaceDetailsAsync(int id, string currentUserId)
        {
            var ws = await _context.Workspaces
                .AsNoTracking()
                .Include(w => w.Members)
                .FirstOrDefaultAsync(w => w.Id == id);

            if (ws == null) return null;

            var dto = _mapper.Map<WorkspaceDto>(ws);
            var membership = ws.Members.FirstOrDefault(m => m.UserId == currentUserId);
            dto.CurrentUserRole = NormalizeWorkspaceRole(membership?.WorkspaceRole);
            return dto;
        }

        public async Task<WorkspaceDto> CreateWorkspaceAsync(WorkspaceCreateDto dto, string ownerId)
        {
            var ws = _mapper.Map<Workspace>(dto);
            ws.OwnerId = ownerId; // Original creator — preserved even after ownership transfer
            ws.CreatedAt = DateTime.UtcNow;

            _context.Workspaces.Add(ws);
            await _context.SaveChangesAsync();

            // Automatically set the workspace creator as Workspace Manager
            var member = new WorkspaceMember
            {
                WorkspaceId = ws.Id,
                UserId = ownerId,
                WorkspaceRole = "Workspace Manager",
                JoinedAt = DateTime.UtcNow
            };

            _context.WorkspaceMembers.Add(member);
            await _context.SaveChangesAsync();

            var result = _mapper.Map<WorkspaceDto>(ws);
            result.CurrentUserRole = "Workspace Manager";
            return result;
        }

        public async Task<bool> UpdateWorkspaceAsync(int id, WorkspaceCreateDto dto)
        {
            var ws = await _context.Workspaces.FindAsync(id);
            if (ws == null) return false;

            ws.Name = dto.Name;
            ws.Description = dto.Description;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteWorkspaceAsync(int id)
        {
            var ws = await _context.Workspaces.FindAsync(id);
            if (ws == null) return false;

            _context.Workspaces.Remove(ws);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<IEnumerable<WorkspaceMemberDto>> GetMembersAsync(int workspaceId)
        {
            var members = await _context.WorkspaceMembers
                .AsNoTracking()
                .Include(wm => wm.User)
                .Where(wm => wm.WorkspaceId == workspaceId)
                .ToListAsync();

            var dtos = _mapper.Map<List<WorkspaceMemberDto>>(members);
            foreach (var dto in dtos)
            {
                dto.WorkspaceRole = NormalizeWorkspaceRole(dto.WorkspaceRole);
            }
            return dtos;
        }

        public async Task<bool> AddMemberAsync(int workspaceId, string userId, string role)
        {
            var exists = await _context.WorkspaceMembers
                .AnyAsync(wm => wm.WorkspaceId == workspaceId && wm.UserId == userId);

            if (exists) return false;

            _context.WorkspaceMembers.Add(new WorkspaceMember
            {
                WorkspaceId = workspaceId,
                UserId = userId,
                WorkspaceRole = NormalizeWorkspaceRole(role),
                JoinedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UpdateMemberRoleAsync(int workspaceId, string userId, string newRole)
        {
            var member = await _context.WorkspaceMembers
                .FirstOrDefaultAsync(wm => wm.WorkspaceId == workspaceId && wm.UserId == userId);

            if (member == null) return false;

            member.WorkspaceRole = NormalizeWorkspaceRole(newRole);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> RemoveMemberAsync(int workspaceId, string userId)
        {
            var member = await _context.WorkspaceMembers
                .FirstOrDefaultAsync(wm => wm.WorkspaceId == workspaceId && wm.UserId == userId);

            if (member == null) return false;

            _context.WorkspaceMembers.Remove(member);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<string?> GetMemberRoleAsync(int workspaceId, string userId)
        {
            var member = await _context.WorkspaceMembers
                .AsNoTracking()
                .FirstOrDefaultAsync(wm => wm.WorkspaceId == workspaceId && wm.UserId == userId);

            return member == null ? null : NormalizeWorkspaceRole(member.WorkspaceRole);
        }

        public async Task<(bool Succeeded, string Message, string AuditMessage)> TransferOwnershipAsync(
            int workspaceId,
            string currentUserId,
            string newManagerUserId)
        {
            var workspace = await _context.Workspaces
                .Include(w => w.Members)
                    .ThenInclude(m => m.User)
                .FirstOrDefaultAsync(w => w.Id == workspaceId);

            if (workspace == null)
            {
                return (false, "Workspace not found.", string.Empty);
            }

            var currentManagerMember = workspace.Members
                .FirstOrDefault(m => NormalizeWorkspaceRole(m.WorkspaceRole) == "Workspace Manager");

            if (currentManagerMember == null || currentManagerMember.UserId != currentUserId)
            {
                return (false, "Only the current Workspace Manager can transfer ownership.", string.Empty);
            }

            if (currentUserId == newManagerUserId)
            {
                return (false, "Please select a different team member to transfer ownership to.", string.Empty);
            }

            var targetMember = workspace.Members.FirstOrDefault(m => m.UserId == newManagerUserId);
            if (targetMember == null)
            {
                return (false, "Selected user is not a member of this workspace.", string.Empty);
            }

            var creatorUser = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == workspace.OwnerId);

            var creatorName = !string.IsNullOrWhiteSpace(creatorUser?.Name)
                ? creatorUser.Name
                : (creatorUser?.Email ?? "Unknown");

            var previousManagerName = !string.IsNullOrWhiteSpace(currentManagerMember.User?.Name)
                ? currentManagerMember.User.Name
                : (currentManagerMember.User?.Email ?? "Unknown");

            var newManagerName = !string.IsNullOrWhiteSpace(targetMember.User?.Name)
                ? targetMember.User.Name
                : (targetMember.User?.Email ?? "Unknown");

            // Swap Workspace Manager role while keeping workspace.OwnerId unchanged for Analytics
            currentManagerMember.WorkspaceRole = "Member";
            targetMember.WorkspaceRole = "Workspace Manager";

            await _context.SaveChangesAsync();

            var auditMessage = $"{workspace.Name} created by {creatorName} was transferred ownership from {previousManagerName} to {newManagerName}";
            return (true, $"Ownership transferred to {newManagerName}.", auditMessage);
        }

        public async Task<(bool Succeeded, string Message)> RequestWorkspaceAccessAsync(int workspaceId, string userId)
        {
            var workspaceExists = await _context.Workspaces.AnyAsync(w => w.Id == workspaceId);
            if (!workspaceExists)
            {
                return (false, "Workspace not found.");
            }

            var isMember = await _context.WorkspaceMembers
                .AnyAsync(wm => wm.WorkspaceId == workspaceId && wm.UserId == userId);
            if (isMember)
            {
                return (false, "You are already a member of this workspace.");
            }

            var existingRequest = await _context.WorkspaceAccessRequests
                .AnyAsync(ar => ar.WorkspaceId == workspaceId && ar.RequesterUserId == userId && ar.Status == "Pending");
            if (existingRequest)
            {
                return (false, "You already have a pending access request for this workspace.");
            }

            var request = new WorkspaceAccessRequest
            {
                WorkspaceId = workspaceId,
                RequesterUserId = userId,
                Status = "Pending",
                RequestedAt = DateTime.UtcNow
            };

            _context.WorkspaceAccessRequests.Add(request);
            await _context.SaveChangesAsync();

            return (true, "Access request submitted successfully.");
        }

        public async Task<IEnumerable<WorkspaceAccessRequestDto>> GetPendingAccessRequestsForWorkspaceAsync(int workspaceId)
        {
            var requests = await _context.WorkspaceAccessRequests
                .AsNoTracking()
                .Include(ar => ar.Workspace)
                .Include(ar => ar.RequesterUser)
                .Where(ar => ar.WorkspaceId == workspaceId && ar.Status == "Pending")
                .ToListAsync();

            return _mapper.Map<IEnumerable<WorkspaceAccessRequestDto>>(requests);
        }

        public async Task<IEnumerable<WorkspaceAccessRequestDto>> GetUserAccessRequestsAsync(string userId)
        {
            var requests = await _context.WorkspaceAccessRequests
                .AsNoTracking()
                .Include(ar => ar.Workspace)
                .Include(ar => ar.RequesterUser)
                .Where(ar => ar.RequesterUserId == userId)
                .OrderByDescending(ar => ar.RequestedAt)
                .ToListAsync();

            return _mapper.Map<IEnumerable<WorkspaceAccessRequestDto>>(requests);
        }

        public async Task<(bool Succeeded, string Message)> ReviewAccessRequestAsync(int requestId, string reviewerUserId, bool approve)
        {
            var request = await _context.WorkspaceAccessRequests
                .Include(ar => ar.Workspace)
                .FirstOrDefaultAsync(ar => ar.Id == requestId && ar.Status == "Pending");

            if (request == null)
            {
                return (false, "Access request not found or already processed.");
            }

            var reviewerMembership = await _context.WorkspaceMembers
                .FirstOrDefaultAsync(wm => wm.WorkspaceId == request.WorkspaceId && wm.UserId == reviewerUserId);

            var canManageWorkspace = IsOwnerOrManagerRole(reviewerMembership?.WorkspaceRole);

            var isGlobalAdmin = await (
                from ur in _context.UserRoles
                join r in _context.Roles on ur.RoleId equals r.Id
                where ur.UserId == reviewerUserId && r.Name == "Admin"
                select ur
                ).AnyAsync();

            if (!canManageWorkspace && !isGlobalAdmin)
            {
                return (false, "You do not have permission to review access requests for this workspace.");
            }

            request.Status = approve ? "Approved" : "Rejected";
            request.ReviewedAt = DateTime.UtcNow;
            request.ReviewedByUserId = reviewerUserId;

            if (approve)
            {
                _context.WorkspaceMembers.Add(new WorkspaceMember
                {
                    WorkspaceId = request.WorkspaceId,
                    UserId = request.RequesterUserId,
                    WorkspaceRole = "Member",
                    JoinedAt = DateTime.UtcNow
                });
            }

            await _context.SaveChangesAsync();
            return (true, approve ? "Request approved and member added." : "Request rejected.");
        }

        public async Task<(bool Succeeded, string Message)> SendInviteAsync(
            int workspaceId,
            string senderUserId,
            string receiverEmail,
            bool isGlobalAdmin)
        {
            var workspace = await _context.Workspaces.FindAsync(workspaceId);
            if (workspace == null)
            {
                return (false, "Workspace not found.");
            }

            // Permission Check:
            // Sender must be a Global Admin OR the active Workspace Manager of this workspace
            var senderRole = await GetMemberRoleAsync(workspaceId, senderUserId);
            var canManageWorkspace = IsOwnerOrManagerRole(senderRole);

            if (!isGlobalAdmin && !canManageWorkspace)
            {
                return (false, "You do not have permission to invite members to this workspace.");
            }

            var receiverUser = await _context.Users.FirstOrDefaultAsync(u => u.Email == receiverEmail);
            if (receiverUser == null)
            {
                return (false, $"No registered user found with email '{receiverEmail}'.");
            }

            var isAlreadyMember = await _context.WorkspaceMembers
                .AnyAsync(wm => wm.WorkspaceId == workspaceId && wm.UserId == receiverUser.Id);

            if (isAlreadyMember)
            {
                return (false, "This user is already a member of this workspace.");
            }

            var hasPendingInvite = await _context.WorkspaceInvites
                .AnyAsync(wi => wi.WorkspaceId == workspaceId && wi.ReceiverUserId == receiverUser.Id && wi.Status == "Pending");

            if (hasPendingInvite)
            {
                return (false, "An invitation is already pending for this user.");
            }

            var invite = new WorkspaceInvite
            {
                WorkspaceId = workspaceId,
                SenderUserId = senderUserId,
                ReceiverUserId = receiverUser.Id,
                Status = "Pending",
                SentAt = DateTime.UtcNow
            };

            _context.WorkspaceInvites.Add(invite);
            await _context.SaveChangesAsync();

            return (true, $"Invitation sent to {receiverEmail}.");
        }

        public async Task<IEnumerable<WorkspaceInviteDto>> GetUserPendingInvitesAsync(string userId)
        {
            var invites = await _context.WorkspaceInvites
                .AsNoTracking()
                .Include(wi => wi.Workspace)
                .Include(wi => wi.SenderUser)
                .Where(wi => wi.ReceiverUserId == userId && wi.Status == "Pending")
                .ToListAsync();

            return _mapper.Map<IEnumerable<WorkspaceInviteDto>>(invites);
        }

        public async Task<(bool Succeeded, string Message)> RespondToInviteAsync(int inviteId, string userId, bool accept)
        {
            var invite = await _context.WorkspaceInvites
                .FirstOrDefaultAsync(wi => wi.Id == inviteId && wi.ReceiverUserId == userId && wi.Status == "Pending");

            if (invite == null)
            {
                return (false, "Invitation not found or already processed.");
            }

            if (accept)
            {
                invite.Status = "Accepted";

                var isAlreadyMember = await _context.WorkspaceMembers
                    .AnyAsync(wm => wm.WorkspaceId == invite.WorkspaceId && wm.UserId == userId);

                if (!isAlreadyMember)
                {
                    _context.WorkspaceMembers.Add(new WorkspaceMember
                    {
                        WorkspaceId = invite.WorkspaceId,
                        UserId = userId,
                        WorkspaceRole = "Member",
                        JoinedAt = DateTime.UtcNow
                    });
                }
            }
            else
            {
                invite.Status = "Declined";
            }

            await _context.SaveChangesAsync();
            return (true, accept ? "Invitation accepted!" : "Invitation declined.");
        }

        public async Task<(bool Succeeded, string Message)> RequestOwnershipTransferAsync(
    int workspaceId,
    string currentUserId,
    string targetUserId,
    string transferMode)
        {
            var workspace = await _context.Workspaces
                .Include(w => w.Members)
                    .ThenInclude(m => m.User)
                .FirstOrDefaultAsync(w => w.Id == workspaceId);

            if (workspace == null)
                return (false, "Workspace not found.");

            var currentManager = workspace.Members
                .FirstOrDefault(m => m.UserId == currentUserId && IsOwnerOrManagerRole(m.WorkspaceRole));

            if (currentManager == null)
                return (false, "Only a current Workspace Manager or Shared owner can transfer ownership.");

            if (currentUserId == targetUserId)
                return (false, "Please select a different teammate.");

            var targetMember = workspace.Members.FirstOrDefault(m => m.UserId == targetUserId);
            if (targetMember == null)
                return (false, "Selected user is not a member of this workspace.");

            var hasPending = await _context.WorkspaceOwnershipRequests
                .AnyAsync(r => r.WorkspaceId == workspaceId && r.Status == "Pending");

            if (hasPending)
                return (false, "There is already a pending ownership transfer request for this workspace.");

            var normalizedMode = transferMode == "Continue" ? "Continue" : "Remove";

            var request = new WorkspaceOwnershipRequest
            {
                WorkspaceId = workspaceId,
                FromUserId = currentUserId,
                ToUserId = targetUserId,
                TransferMode = normalizedMode,
                Status = "Pending",
                RequestedAt = DateTime.UtcNow
            };

            _context.WorkspaceOwnershipRequests.Add(request);
            await _context.SaveChangesAsync();

            var targetName = !string.IsNullOrWhiteSpace(targetMember.User?.Name)
                ? targetMember.User.Name
                : (targetMember.User?.Email ?? "the selected user");

            var modeLabel = normalizedMode == "Continue" ? "Shared ownership (Continue)" : "Full ownership transfer (Remove)";
            return (true, $"{modeLabel} request sent to {targetName}. Changes will apply once they accept.");
        }

        public async Task<IEnumerable<WorkspaceOwnershipRequestDto>> GetPendingOwnershipRequestsForUserAsync(string userId)
        {
            var items = await _context.WorkspaceOwnershipRequests
                .AsNoTracking()
                .Include(r => r.Workspace)
                .Include(r => r.FromUser)
                .Include(r => r.ToUser)
                .Where(r => r.ToUserId == userId && r.Status == "Pending")
                .OrderByDescending(r => r.RequestedAt)
                .ToListAsync();

            return items.Select(r => new WorkspaceOwnershipRequestDto
            {
                Id = r.Id,
                WorkspaceId = r.WorkspaceId,
                WorkspaceName = r.Workspace?.Name ?? "Workspace",
                FromUserId = r.FromUserId,
                FromUserName = !string.IsNullOrWhiteSpace(r.FromUser?.Name) ? r.FromUser.Name : (r.FromUser?.Email ?? "Owner"),
                ToUserId = r.ToUserId,
                ToUserName = !string.IsNullOrWhiteSpace(r.ToUser?.Name) ? r.ToUser.Name : (r.ToUser?.Email ?? "User"),
                TransferMode = r.TransferMode,
                Status = r.Status,
                RequestedAt = r.RequestedAt
            });
        }

        public async Task<IEnumerable<WorkspaceOwnershipRequestDto>> GetUnreadOwnershipNoticesForSenderAsync(string userId)
        {
            var items = await _context.WorkspaceOwnershipRequests
                .AsNoTracking()
                .Include(r => r.Workspace)
                .Where(r => r.FromUserId == userId && r.Status == "Rejected" && !r.IsNoticeDismissed && r.SenderNotice != null)
                .OrderByDescending(r => r.RespondedAt)
                .ToListAsync();

            return items.Select(r => new WorkspaceOwnershipRequestDto
            {
                Id = r.Id,
                WorkspaceId = r.WorkspaceId,
                WorkspaceName = r.Workspace?.Name ?? "Workspace",
                SenderNotice = r.SenderNotice,
                Status = r.Status,
                TransferMode = r.TransferMode
            });
        }

        public async Task DismissOwnershipNoticeAsync(int requestId, string userId)
        {
            var req = await _context.WorkspaceOwnershipRequests
                .FirstOrDefaultAsync(r => r.Id == requestId && r.FromUserId == userId);

            if (req != null)
            {
                req.IsNoticeDismissed = true;
                await _context.SaveChangesAsync();
            }
        }

        public async Task<(bool Succeeded, string Message, string AuditMessage)> RespondToOwnershipRequestAsync(
            int requestId,
            string respondingUserId,
            bool accept)
        {
            var req = await _context.WorkspaceOwnershipRequests
                .Include(r => r.Workspace)
                    .ThenInclude(w => w.Members)
                        .ThenInclude(m => m.User)
                .Include(r => r.FromUser)
                .Include(r => r.ToUser)
                .FirstOrDefaultAsync(r => r.Id == requestId && r.ToUserId == respondingUserId && r.Status == "Pending");

            if (req == null)
                return (false, "Ownership request not found or already processed.", string.Empty);

            var fromMember = req.Workspace.Members.FirstOrDefault(m => m.UserId == req.FromUserId);
            var toMember = req.Workspace.Members.FirstOrDefault(m => m.UserId == req.ToUserId);

            var fromName = !string.IsNullOrWhiteSpace(req.FromUser?.Name) ? req.FromUser.Name : (req.FromUser?.Email ?? "Owner");
            var toName = !string.IsNullOrWhiteSpace(req.ToUser?.Name) ? req.ToUser.Name : (req.ToUser?.Email ?? "User");

            var creatorUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == req.Workspace.OwnerId);
            var creatorName = !string.IsNullOrWhiteSpace(creatorUser?.Name) ? creatorUser.Name : (creatorUser?.Email ?? "Unknown");

            req.RespondedAt = DateTime.UtcNow;

            if (accept)
            {
                req.Status = "Accepted";

                if (req.TransferMode == "Continue")
                {
                    // Scenario 2: Both current owner and selected owner become "Shared owner"
                    if (fromMember != null) fromMember.WorkspaceRole = "Shared owner";
                    if (toMember != null) toMember.WorkspaceRole = "Shared owner";

                    await _context.SaveChangesAsync();

                    var audit = $"{req.Workspace.Name} created by {creatorName} added {toName} as Shared owner alongside {fromName}";
                    return (true, $"You are now a Shared owner of '{req.Workspace.Name}'.", audit);
                }
                else
                {
                    // Scenario 1 ("Remove"): Selected user becomes Workspace Manager, previous owner becomes Member
                    if (fromMember != null) fromMember.WorkspaceRole = "Member";
                    if (toMember != null) toMember.WorkspaceRole = "Workspace Manager";

                    await _context.SaveChangesAsync();

                    var audit = $"{req.Workspace.Name} created by {creatorName} was transferred ownership from {fromName} to {toName}";
                    return (true, $"You are now the Workspace Manager of '{req.Workspace.Name}'.", audit);
                }
            }
            else
            {
                // Scenarios 3 & 4: Selected user rejected ownership
                req.Status = "Rejected";
                req.IsNoticeDismissed = false;

                if (req.TransferMode == "Continue")
                {
                    // Scenario 4: Keep single owner role (not Shared owner) and send exact message
                    if (fromMember != null && NormalizeWorkspaceRole(fromMember.WorkspaceRole) != "Shared owner")
                    {
                        fromMember.WorkspaceRole = "Workspace Manager";
                    }
                    req.SenderNotice = $"{toName} has rejected the ownership request, hence only you are the owner.";
                }
                else
                {
                    // Scenario 3: Keep original owner as Workspace Manager and send exact message
                    if (fromMember != null && !IsOwnerOrManagerRole(fromMember.WorkspaceRole))
                    {
                        fromMember.WorkspaceRole = "Workspace Manager";
                    }
                    req.SenderNotice = $"{toName} has rejected the ownership request, hence you are still the owner.";
                }

                await _context.SaveChangesAsync();

                var audit = $"{toName} rejected the ownership transfer request ({req.TransferMode}) for {req.Workspace.Name} from {fromName}";
                return (true, "Ownership request rejected.", audit);
            }
        }
    }
}