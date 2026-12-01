using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace TeamTaskBoard.Api.Data;

public sealed class TaskBoardDbContext(DbContextOptions<TaskBoardDbContext> options) : DbContext(options)
{
    public DbSet<BoardUser> Users => Set<BoardUser>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<BoardTask> Tasks => Set<BoardTask>();
    public DbSet<TaskComment> TaskComments => Set<TaskComment>();
    public DbSet<TaskActivity> TaskActivities => Set<TaskActivity>();
    public DbSet<TaskNotification> TaskNotifications => Set<TaskNotification>();
    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<WorkspaceMember> WorkspaceMembers => Set<WorkspaceMember>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var users = modelBuilder.Entity<BoardUser>();
        modelBuilder.Entity<Conversation>().HasIndex(row => new { row.WorkspaceId, row.ScopeKey }).IsUnique();
        modelBuilder.Entity<Message>().HasIndex(row => new { row.ConversationId, row.Id });
        modelBuilder.Entity<ConversationRead>().HasKey(read => new { read.ConversationId, read.UserId });
        var invitations = modelBuilder.Entity<WorkspaceInvitation>();
        invitations.HasIndex(invite => invite.TokenHash).IsUnique();
        invitations.HasOne<Workspace>().WithMany().HasForeignKey(invite => invite.WorkspaceId)
            .OnDelete(DeleteBehavior.Restrict);
        users.HasIndex(user => user.FirebaseUid).IsUnique();
        users.HasIndex(user => user.Email).IsUnique();
        users.Property(user => user.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

        var projects = modelBuilder.Entity<Project>();
        projects.HasOne<Workspace>().WithMany().HasForeignKey(project => project.WorkspaceId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Workspace>().HasOne<BoardUser>().WithMany().HasForeignKey(workspace => workspace.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        var members = modelBuilder.Entity<WorkspaceMember>();
        members.HasKey(member => new { member.WorkspaceId, member.UserId });
        members.HasOne<Workspace>().WithMany().HasForeignKey(member => member.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
        members.HasOne<BoardUser>().WithMany().HasForeignKey(member => member.UserId).OnDelete(DeleteBehavior.Restrict);
        projects.Property(project => project.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        projects.HasOne<BoardUser>().WithMany().HasForeignKey(project => project.OwnerId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_project_owner");

        var tasks = modelBuilder.Entity<BoardTask>();
        var comments = modelBuilder.Entity<TaskComment>();
        modelBuilder.Entity<TaskActivity>().HasMany(activity => activity.Notifications)
            .WithOne().HasForeignKey(notification => notification.ActivityId);
        modelBuilder.Entity<TaskNotification>().HasIndex(notification => new { notification.ActivityId, notification.RecipientId }).IsUnique();
        comments.HasIndex(comment => new { comment.TaskId, comment.Id });
        comments.HasOne<BoardTask>().WithMany().HasForeignKey(comment => comment.TaskId).OnDelete(DeleteBehavior.Cascade);
        comments.HasOne<BoardUser>().WithMany().HasForeignKey(comment => comment.AuthorId).OnDelete(DeleteBehavior.Restrict);
        tasks.Property(task => task.DueDate).HasConversion(
            date => date!.Value.ToDateTime(TimeOnly.MinValue),
            date => DateOnly.FromDateTime(date));
        tasks.Property(task => task.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        tasks.Property(task => task.UpdatedAt).ValueGeneratedOnAddOrUpdate();
        tasks.HasOne<Project>().WithMany().HasForeignKey(task => task.ProjectId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_task_project");
        tasks.HasOne<BoardUser>().WithMany().HasForeignKey(task => task.AssigneeId)
            .OnDelete(DeleteBehavior.SetNull).HasConstraintName("fk_task_assignee");
        tasks.HasIndex(task => new { task.ProjectId, task.Priority })
            .HasDatabaseName("idx_task_project_priority");
    }
}

[Table("users")]
public sealed class BoardUser
{
    [Column("id")] public int Id { get; set; }
    [Column("firebase_uid"), MaxLength(128)] public required string FirebaseUid { get; set; }
    [Column("name"), MaxLength(100)] public required string Name { get; set; }
    [Column("email"), MaxLength(255)] public required string Email { get; set; }
    [Column("created_at", TypeName = "timestamp")] public DateTime? CreatedAt { get; set; }
}

[Table("projects")]
public sealed class Project
{
    [Column("id")] public int Id { get; set; }
    [Column("workspace_id")] public int? WorkspaceId { get; set; }
    [Column("owner_id")] public int OwnerId { get; set; }
    [Column("name"), MaxLength(150)] public required string Name { get; set; }
    [Column("description", TypeName = "text")] public string? Description { get; set; }
    [Column("created_at", TypeName = "timestamp")] public DateTime? CreatedAt { get; set; }
}

[Table("tasks")]
public sealed class BoardTask
{
    [Column("version"), ConcurrencyCheck] public int? Version { get; set; }
    [Column("id")] public int Id { get; set; }
    [Column("project_id")] public int ProjectId { get; set; }
    [Column("assignee_id")] public int? AssigneeId { get; set; }
    [Column("title"), MaxLength(200)] public required string Title { get; set; }
    [Column("description", TypeName = "text")] public string? Description { get; set; }
    [Column("status")] public string Status { get; set; } = "To Do";
    [Column("priority")] public string Priority { get; set; } = "Medium";
    [Column("due_date", TypeName = "date")] public DateOnly? DueDate { get; set; }
    [Column("created_at", TypeName = "timestamp")] public DateTime? CreatedAt { get; set; }
    [Column("updated_at", TypeName = "timestamp")] public DateTime? UpdatedAt { get; set; }
}
