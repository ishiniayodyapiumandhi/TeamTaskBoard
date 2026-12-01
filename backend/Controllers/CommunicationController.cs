using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeamTaskBoard.Api.Services;
using TeamTaskBoard.Api.Data;

namespace TeamTaskBoard.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/communication")]
public sealed class CommunicationController(TaskCommunication communication, ProjectService projects, TaskBoardDbContext database) : ControllerBase
{
    private async Task<int?> Actor(CancellationToken cancellation) =>
        (await projects.FindOwner(User.FindFirst("sub")!.Value, cancellation))?.Id;

    private IActionResult Unavailable() => Problem(statusCode: 503,
        title: "Notifications are unavailable in this environment.",
        type: "urn:teamflow:communication-unavailable");

    [HttpGet("projects/{id:int}/activity")]
    public async Task<IActionResult> Activity(int id, CancellationToken cancellation)
    {
        if (!communication.Enabled) return Unavailable();
        var actor = await Actor(cancellation);
        if (actor is null || !await projects.Readable(actor).AnyAsync(project => project.Id == id, cancellation))
            return NotFound();
        return Ok(await (from activity in communication.VisibleActivity(actor.Value)
            join task in database.Tasks on activity.TaskId equals task.Id
            join user in database.Users on activity.ActorId equals user.Id
            where task.ProjectId == id
            orderby activity.Id descending
            select new { activity.Id, activity.Action, activity.TaskId, ActorName = user.Name, activity.CreatedAt })
            .Take(20).ToListAsync(cancellation));
    }

    [HttpGet("notifications")]
    public async Task<IActionResult> Notifications(CancellationToken cancellation,
        [FromQuery, Range(1, int.MaxValue)] int? before = null, bool unreadOnly = false)
    {
        if (!communication.Enabled) return Unavailable();
        var actor = await Actor(cancellation);
        if (actor is null) return Ok(new { items = Array.Empty<object>(), unread = 0, nextBefore = (int?)null });
        var inbox = communication.Inbox(actor.Value);
        var count = await inbox.CountAsync(row => row.ReadAt == null, cancellation);
        var rows = await (from row in inbox
            join activity in communication.VisibleActivity(actor.Value) on row.ActivityId equals activity.Id
            join task in database.Tasks on activity.TaskId equals task.Id
            where (before == null || row.Id < before) && (!unreadOnly || row.ReadAt == null)
            orderby row.Id descending
            select new { row.Id, row.ReadAt, activity.TaskId, task.ProjectId, activity.Action, activity.CreatedAt })
            .Take(21).ToListAsync(cancellation);
        return Ok(new { items = rows.Take(20), unread = count, nextBefore = rows.Count > 20 ? (int?)rows[19].Id : null });
    }

    [HttpPut("notifications/{id:int}/read")]
    public Task<IActionResult> MarkRead(int id, CancellationToken cancellation) => Read(id, cancellation);

    [HttpPut("notifications/read-all")]
    public Task<IActionResult> ReadAll(CancellationToken cancellation) => Read(null, cancellation);

    private async Task<IActionResult> Read(int? id, CancellationToken cancellation)
    {
        if (!communication.Enabled) return Unavailable();
        var actor = await Actor(cancellation);
        if (actor is null) return id is null ? NoContent() : NotFound();
        var now = DateTime.UtcNow;
        var count = await communication.Inbox(actor.Value).Where(row => id == null || row.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadAt, row => row.ReadAt ?? now), cancellation);
        return id is null || count > 0 ? NoContent() : NotFound();
    }

    [HttpDelete("notifications/{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellation)
    {
        if (!communication.Enabled) return Unavailable();
        var actor = await Actor(cancellation);
        if (actor is null) return NotFound();
        return await communication.Inbox(actor.Value).Where(row => row.Id == id).ExecuteDeleteAsync(cancellation) == 1
            ? NoContent() : NotFound();
    }
}
