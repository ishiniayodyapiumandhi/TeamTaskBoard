using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeamTaskBoard.Api.Data;
using TeamTaskBoard.Api.Services;

namespace TeamTaskBoard.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/reports/analytics")]
public sealed class AnalyticsController(TaskBoardDbContext database, ProjectService projects, WorkspaceService workspaces) : ControllerBase
{
    internal IQueryable<Project> Scope(int userId, int? workspaceId) => workspaceId is int id
        ? workspaces.WorkspaceProjects(userId, id, projects.SharedReadsEnabled)
        : projects.Readable(userId).Where(project => project.WorkspaceId == null);

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellation,
        [FromQuery, Range(1, int.MaxValue)] int? workspaceId = null,
        [FromQuery, Range(1, int.MaxValue)] int? projectId = null,
        [FromQuery, Range(1, int.MaxValue)] int? assigneeId = null,
        [FromQuery, RegularExpression("To Do|In Progress|Done")] string? status = null,
        [FromQuery, RegularExpression("Low|Medium|High")] string? priority = null,
        [FromQuery, RegularExpression("7|30|90")] string? days = null, bool optionsOnly = false)
    {
        var uid = User.FindFirst("sub")!.Value;
        var user = await projects.FindOwner(uid, cancellation);
        if (workspaceId is int requested && (user is null || !await workspaces.Accessible(user.Id, requested).AnyAsync(cancellation)))
            return NotFound();
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var since = days is null ? (DateTime?)null : now.Date.AddDays(1 - int.Parse(days));
        var scope = Scope(user?.Id ?? 0, workspaceId);
        var projectOptions = await scope.OrderBy(project => project.Name).ThenBy(project => project.Id)
            .Select(project => new Option(project.Id, project.Name)).ToListAsync(cancellation);
        var taskScope = from task in database.Tasks.AsNoTracking()
            join project in scope on task.ProjectId equals project.Id
            select task;
        var assignees = await (from person in database.Users
            where taskScope.Any(task => task.AssigneeId == person.Id)
            orderby person.Name, person.Id
            select new Option(person.Id, person.Name)).ToListAsync(cancellation);
        if (optionsOnly) return Ok(new { projects = projectOptions, assignees });
        var rows = await taskScope.Where(task => (projectId == null || task.ProjectId == projectId) &&
            (assigneeId == null || task.AssigneeId == assigneeId) &&
            (status == null || task.Status == status) && (priority == null || task.Priority == priority) &&
            (since == null || task.CreatedAt >= since))
            .OrderBy(task => task.Id).Select(task => new ReportTask(task.ProjectId, task.AssigneeId,
                task.Status, task.Priority, task.DueDate, task.CreatedAt))
            .Take(10001).ToListAsync(cancellation);
        if (rows.Count > 10000)
            return Problem(statusCode: 400, title: "This report exceeds 10,000 tasks. Narrow the filters.");
        return Ok(new { projects = projectOptions, assignees, today, tasks = rows });
    }

    public sealed record Option(int Id, string Name);
    public sealed record ReportTask(int ProjectId, int? AssigneeId, string Status, string Priority,
        DateOnly? DueDate, DateTime? CreatedAt);
}
