using System.ComponentModel.DataAnnotations.Schema;

namespace TeamTaskBoard.Api.Data;

[Table("workspaces")]
public sealed class Workspace
{
    [Column("id")] public int Id { get; set; }
    [Column("name")] public required string Name { get; set; }
    [Column("description")] public string? Description { get; set; }
    [Column("created_by_user_id")] public int CreatedByUserId { get; set; }
    [Column("created_at")] public DateTime CreatedAt { get; set; }
    [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    [Column("archived_at")] public DateTime? ArchivedAt { get; set; }
}

[Table("workspace_members")]
public sealed class WorkspaceMember
{
    [Column("workspace_id")] public int WorkspaceId { get; set; }
    [Column("user_id")] public int UserId { get; set; }
    [Column("role")] public required string Role { get; set; }
    [Column("status")] public required string Status { get; set; }
    [Column("joined_at")] public DateTime JoinedAt { get; set; }
    [Column("revoked_at")] public DateTime? RevokedAt { get; set; }
}
