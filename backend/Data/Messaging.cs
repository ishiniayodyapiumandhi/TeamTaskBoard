using System.ComponentModel.DataAnnotations.Schema;

namespace TeamTaskBoard.Api.Data;

[Table("conversations")]
public sealed class Conversation
{
    [Column("id")] public int Id { get; set; }
    [Column("workspace_id")] public int WorkspaceId { get; set; }
    [Column("project_id")] public int? ProjectId { get; set; }
    [Column("first_user_id")] public int? FirstUserId { get; set; }
    [Column("second_user_id")] public int? SecondUserId { get; set; }
    [Column("scope_key")] public required string ScopeKey { get; set; }
    [Column("name")] public required string Name { get; set; }
}

[Table("messages")]
public sealed class Message
{
    [Column("id")] public int Id { get; set; }
    [Column("conversation_id")] public int ConversationId { get; set; }
    [Column("author_id")] public int AuthorId { get; set; }
    [Column("content")] public required string Content { get; set; }
    [Column("created_at")] public DateTime CreatedAt { get; set; }
    [Column("updated_at")] public DateTime? UpdatedAt { get; set; }
}

[Table("conversation_reads")]
public sealed class ConversationRead
{
    [Column("conversation_id")] public int ConversationId { get; set; }
    [Column("user_id")] public int UserId { get; set; }
    [Column("last_read_id")] public int LastReadId { get; set; }
}
