using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeamTaskBoard.Api.Data;
using TeamTaskBoard.Api.Services;

namespace TeamTaskBoard.Api.Controllers;

[Authorize]
[ApiController]
[Route("api")]
public sealed class ProductivityController(TaskBoardDbContext database, ProjectService projects) : ControllerBase
{
    private async Task<int?> UserId(CancellationToken cancellation) =>
        (await projects.FindOwner(User.FindFirst("sub")!.Value, cancellation))?.Id;

    internal static IQueryable<BoardTask> CalendarTasks(IQueryable<BoardTask> tasks, DateOnly from, DateOnly through) =>
        tasks.Where(task => task.DueDate >= from && task.DueDate <= through);

    [HttpGet("calendar/tasks")]
    public async Task<IActionResult> Calendar(DateOnly? from, DateOnly? through, int? workspaceId, int? projectId,
        int? assigneeId, string? status, bool personalOnly, CancellationToken cancellation)
    {
        if (from is null || through is null || through.Value.DayNumber - from.Value.DayNumber is < 0 or > 41)
            return Problem(statusCode: 400, title: "Supply an inclusive calendar range of up to 42 days.");
        if (status is not (null or "To Do" or "In Progress" or "Done"))
            return Problem(statusCode: 400, title: "Invalid task status.");
        var user = await UserId(cancellation);
        if (user is null) return Ok(Array.Empty<object>());
        var scoped = projects.Readable(user).Where(project =>
            (!personalOnly || project.WorkspaceId == null) &&
            (workspaceId == null || project.WorkspaceId == workspaceId) && (projectId == null || project.Id == projectId));
        var dated = CalendarTasks(database.Tasks, from.Value, through.Value).Where(task =>
            (assigneeId == null || task.AssigneeId == assigneeId) && (status == null || task.Status == status));
        var items = await (from task in dated
            join project in scoped on task.ProjectId equals project.Id
            orderby task.DueDate, task.Id
            select new { task.Id, task.Title, task.DueDate, task.Status, task.Priority, task.AssigneeId,
                Version = task.Version ?? 0, task.ProjectId, ProjectName = project.Name }).Take(501).ToListAsync(cancellation);
        if (items.Count > 500)
            return Problem(statusCode: 400, title: "Too many calendar tasks. Narrow the date range or filters.");
        return Ok(items);
    }

    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery, Required, StringLength(120, MinimumLength = 2)] string q,
        [FromQuery, Required, RegularExpression("projects|tasks|workspaces|members")] string category,
        [FromQuery, Range(1, 1000)] int page = 1, int? workspaceId = null, CancellationToken cancellation = default)
    {
        q = q.Trim();
        if (q.Length < 2) return Problem(statusCode: 400, title: "Enter at least two search characters.");
        var user = await UserId(cancellation);
        if (user is null) return Ok(new { items = Array.Empty<object>(), hasMore = false });
        var scoped = projects.Readable(user).Where(project => workspaceId == null || project.WorkspaceId == workspaceId);
        var accessibleIds = from membership in database.WorkspaceMembers
            join workspace in database.Workspaces on membership.WorkspaceId equals workspace.Id
            where membership.UserId == user && membership.Status == "Active" &&
                membership.RevokedAt == null && workspace.ArchivedAt == null && (workspaceId == null || workspace.Id == workspaceId)
            select workspace.Id;
        IQueryable<SearchHit> hits = category switch
        {
            "projects" => scoped.Where(project => project.Name.Contains(q)).OrderBy(project => project.Id)
                .Select(project => new SearchHit(project.Id, project.Name, null, null)),
            "tasks" => from task in database.Tasks
                join project in scoped on task.ProjectId equals project.Id
                where task.Title.Contains(q) || task.Description != null && task.Description.Contains(q)
                orderby task.Id
                select new SearchHit(task.Id, task.Title, project.Id, project.Name),
            "workspaces" => database.Workspaces.Where(workspace => accessibleIds.Contains(workspace.Id) && workspace.Name.Contains(q))
                .OrderBy(workspace => workspace.Id).Select(workspace => new SearchHit(workspace.Id, workspace.Name, null, null)),
            "members" => from member in database.WorkspaceMembers
                join person in database.Users on member.UserId equals person.Id
                join workspace in database.Workspaces on member.WorkspaceId equals workspace.Id
                where accessibleIds.Contains(workspace.Id) && member.Status == "Active" && member.RevokedAt == null && person.Name.Contains(q)
                orderby workspace.Id, person.Id
                select new SearchHit(person.Id, person.Name, workspace.Id, workspace.Name),
            _ => throw new InvalidOperationException("Unsupported search category.")
        };
        var rows = await hits.Skip((page - 1) * 20).Take(21).ToListAsync(cancellation);
        return Ok(new { items = rows.Take(20), hasMore = rows.Count > 20 });
    }

    private sealed record SearchHit(int Id, string Title, int? ParentId, string? ParentName);
}
