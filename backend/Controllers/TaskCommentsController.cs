using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeamTaskBoard.Api.Data;
using TeamTaskBoard.Api.Services;

namespace TeamTaskBoard.Api.Controllers;

public sealed record SaveComment([param: Required, StringLength(2000)] string Content);

[Authorize]
[ApiController]
[Route("api/tasks/{taskId:int}/comments")]
public sealed class TaskCommentsController(TaskBoardDbContext database, ProjectService projects,
    IConfiguration configuration, TaskCommunication communication) : ControllerBase
{
    internal static bool Enabled(IConfiguration settings) =>
        settings.GetValue<bool>("Comments:MySqlEnabled") && settings.GetValue("Firestore:Disabled", true);

    internal static bool MayChange(bool canWrite, bool isAuthor, bool moderator, bool delete) =>
        canWrite && (isAuthor || delete && moderator);

    private IActionResult Unavailable() => Problem(statusCode: 503,
        title: "MySQL comments are unavailable. Enable the feature after applying migration 0004.",
        type: "urn:teamflow:comments-unavailable");

    private async Task<int?> Actor(CancellationToken cancellation) =>
        (await projects.FindOwner(User.FindFirst("sub")!.Value, cancellation))?.Id;

    internal IQueryable<BoardTask> ReadableTask(int taskId, int actor) =>
        from task in database.Tasks
        join project in projects.Readable(actor) on task.ProjectId equals project.Id
        where task.Id == taskId
        select task;

    private async Task<(bool Write, bool Moderate)> Capabilities(int taskId, int actor, CancellationToken cancellation)
    {
        var projectIds = database.Tasks.Where(task => task.Id == taskId).Select(task => task.ProjectId);
        return (await projects.Writable(actor).AnyAsync(project => projectIds.Contains(project.Id), cancellation),
            await projects.Writable(actor, delete: true).AnyAsync(project => projectIds.Contains(project.Id), cancellation));
    }

    [HttpGet]
    public async Task<IActionResult> List(int taskId, [FromQuery, Range(1, int.MaxValue)] int? before,
        CancellationToken cancellation)
    {
        if (!Enabled(configuration)) return Unavailable();
        var actor = await Actor(cancellation);
        if (actor is null || !await ReadableTask(taskId, actor.Value).AnyAsync(cancellation)) return NotFound();
        var (write, moderate) = await Capabilities(taskId, actor.Value, cancellation);
        var rows = await (from comment in database.TaskComments.AsNoTracking()
            join task in ReadableTask(taskId, actor.Value) on comment.TaskId equals task.Id
            join author in database.Users on comment.AuthorId equals author.Id
            where before == null || comment.Id < before
            orderby comment.Id descending
            select new { comment.Id, comment.AuthorId, AuthorName = author.Name, comment.Content,
                comment.CreatedAt, comment.UpdatedAt }).Take(21).ToListAsync(cancellation);
        return Ok(new
        {
            canPost = write,
            nextBefore = rows.Count > 20 ? (int?)rows[19].Id : null,
            items = rows.Take(20).Reverse().Select(row => new { row.Id, row.AuthorName, row.Content,
                CreatedAt = DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc),
                UpdatedAt = row.UpdatedAt is DateTime updated ? DateTime.SpecifyKind(updated, DateTimeKind.Utc) : (DateTime?)null,
                CanEdit = MayChange(write, actor == row.AuthorId, moderate, false),
                CanDelete = MayChange(write, actor == row.AuthorId, moderate, true) })
        });
    }

    [HttpPost]
    public Task<IActionResult> Create(int taskId, SaveComment request, CancellationToken cancellation) =>
        Mutate(taskId, null, request.Content, cancellation);

    [HttpPut("{id:int}")]
    public Task<IActionResult> Edit(int taskId, int id, SaveComment request, CancellationToken cancellation) =>
        Mutate(taskId, id, request.Content, cancellation);

    [HttpDelete("{id:int}")]
    public Task<IActionResult> Delete(int taskId, int id, CancellationToken cancellation) =>
        Mutate(taskId, id, null, cancellation);

    private async Task<IActionResult> Mutate(int taskId, int? id, string? content, CancellationToken cancellation)
    {
        if (!Enabled(configuration)) return Unavailable();
        var actor = await Actor(cancellation);
        if (actor is null) return NotFound();
        if (content is not null && (string.IsNullOrWhiteSpace(content) || content.Length > 2000))
            return Problem(statusCode: 400, title: "Enter a comment of 1–2000 characters.");

        await using var transaction = await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellation);
        if (!await ReadableTask(taskId, actor.Value).AnyAsync(cancellation)) return NotFound();
        var (write, moderate) = await Capabilities(taskId, actor.Value, cancellation);
        if (!write) return Forbid();
        TaskComment comment;
        if (id is null)
        {
            comment = new TaskComment { TaskId = taskId, AuthorId = actor.Value,
                Content = content!.Trim(), CreatedAt = DateTime.UtcNow };
            database.TaskComments.Add(comment);
            var assignee = await ReadableTask(taskId, actor.Value).Select(task => task.AssigneeId).SingleAsync(cancellation);
            await communication.Record(taskId, actor.Value, "comment-added", assignee, cancellation);
        }
        else
        {
            var existing = await database.TaskComments.SingleOrDefaultAsync(row => row.Id == id && row.TaskId == taskId, cancellation);
            if (existing is null) return NotFound();
            comment = existing;
            if (!MayChange(write, comment.AuthorId == actor, moderate, content is null)) return Forbid();
            if (content is null) database.TaskComments.Remove(comment);
            else { comment.Content = content.Trim(); comment.UpdatedAt = DateTime.UtcNow; }
        }
        await database.SaveChangesAsync(cancellation);
        await transaction.CommitAsync(cancellation);
        return id is null ? StatusCode(201, new { comment.Id }) : NoContent();
    }
}
