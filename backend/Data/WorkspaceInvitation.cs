using System.ComponentModel.DataAnnotations.Schema;

namespace TeamTaskBoard.Api.Data;

[Table("workspace_invitations")]
public sealed class WorkspaceInvitation
{
    [Column("id")] public int Id { get; set; }
    [Column("workspace_id")] public int WorkspaceId { get; set; }
    [Column("email")] public required string Email { get; set; }
    [Column("role")] public required string Role { get; set; }
    [Column("token_hash")] public required string TokenHash { get; set; }
    [Column("expires_at")] public DateTime ExpiresAt { get; set; }
    [Column("accepted_at")] public DateTime? AcceptedAt { get; set; }
    [Column("cancelled_at")] public DateTime? CancelledAt { get; set; }
}
