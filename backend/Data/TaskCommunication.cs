using System.ComponentModel.DataAnnotations.Schema;

namespace TeamTaskBoard.Api.Data;

[Table("task_activity")]
public sealed class TaskActivity
{
    [Column("id")] public int Id { get; set; }
    [Column("task_id")] public int TaskId { get; set; }
    [Column("actor_id")] public int ActorId { get; set; }
    [Column("action")] public required string Action { get; set; }
    [Column("created_at")] public DateTime CreatedAt { get; set; }
    public List<TaskNotification> Notifications { get; } = [];
}

[Table("task_notifications")]
public sealed class TaskNotification
{
    [Column("id")] public int Id { get; set; }
    [Column("activity_id")] public int ActivityId { get; set; }
    [Column("recipient_id")] public int RecipientId { get; set; }
    [Column("read_at")] public DateTime? ReadAt { get; set; }
}
