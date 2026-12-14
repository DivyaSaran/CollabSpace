using CollabSpace.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;


namespace CollabSpace.Data
{
    // Inheriting from IdentityDbContext<User> brings in all Identity tables
    // and configures our custom User class
    public class ApplicationDbContext : IdentityDbContext<User>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options) { }

        public DbSet<Workspace> Workspaces => Set<Workspace>();
        public DbSet<WorkspaceMember> WorkspaceMembers => Set<WorkspaceMember>();
        public DbSet<WorkspaceInvite> WorkspaceInvites => Set<WorkspaceInvite>();
        public DbSet<WorkspaceAccessRequest> WorkspaceAccessRequests => Set<WorkspaceAccessRequest>();

        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

        public DbSet<WorkspaceOwnershipRequest> WorkspaceOwnershipRequests { get; set; }
        protected override void OnModelCreating(ModelBuilder builder)
        {
            // Note :::: CRITICAL: Always call base.OnModelCreating first.
            // This configures the primary keys, indexes, and relations for the Identity tables.
            base.OnModelCreating(builder);

            builder.Entity<AuditLog>()
                .HasIndex(a => a.Timestamp);

            builder.Entity<WorkspaceMember>()
                .HasKey(wm => new { wm.WorkspaceId, wm.UserId });

            builder.Entity<WorkspaceMember>()
                .HasOne(wm => wm.Workspace)
                .WithMany(w => w.Members)
                .HasForeignKey(wm => wm.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<WorkspaceMember>()
                .HasOne(wm => wm.User)
                .WithMany()
                .HasForeignKey(wm => wm.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // Configure WorkspaceInvite relationships
            builder.Entity<WorkspaceInvite>()
                .HasOne(wi => wi.Workspace)
                .WithMany(w => w.Invites)
                .HasForeignKey(wi => wi.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<WorkspaceInvite>()
                .HasOne(wi => wi.ReceiverUser)
                .WithMany()
                .HasForeignKey(wi => wi.ReceiverUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<WorkspaceInvite>()
                .HasOne(wi => wi.SenderUser)
                .WithMany()
                .HasForeignKey(wi => wi.SenderUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Configure WorkspaceAccessRequest relationships

            builder.Entity<WorkspaceAccessRequest>()
                .HasOne(ar => ar.Workspace)
                .WithMany()
                .HasForeignKey(ar => ar.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<WorkspaceAccessRequest>()
                .HasOne(ar => ar.RequesterUser)
                .WithMany()
                .HasForeignKey(ar => ar.RequesterUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<WorkspaceOwnershipRequest>()
                .HasOne(wor => wor.FromUser)
                .WithMany()
                .HasForeignKey(wor => wor.FromUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<WorkspaceOwnershipRequest>()
                .HasOne(wor => wor.ToUser)
                .WithMany()
                .HasForeignKey(wor => wor.ToUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<WorkspaceOwnershipRequest>()
                .HasOne(wor => wor.Workspace)
                .WithMany()
                .HasForeignKey(wor => wor.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);

        }

    }
}

/** Commenting my old code after switching to IdentityDbContext<User>
**
*
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options) { }

        public DbSet<User> Users { get; set; }
    }

**/