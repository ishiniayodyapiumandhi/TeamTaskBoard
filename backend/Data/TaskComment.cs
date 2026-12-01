using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TeamTaskBoard.Api.Data;

[Table("task_comments")]
public sealed class TaskComment
{
    [Column("id")] public int Id { get; set; }
    [Column("task_id")] public int TaskId { get; set; }
    [Column("author_id")] public int AuthorId { get; set; }
    [Column("content"), MaxLength(2000)] public required string Content { get; set; }
    [Column("created_at", TypeName = "datetime(6)")] public DateTime CreatedAt { get; set; }
    [Column("updated_at", TypeName = "datetime(6)")] public DateTime? UpdatedAt { get; set; }
}
