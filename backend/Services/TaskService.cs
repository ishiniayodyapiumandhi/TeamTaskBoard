using Microsoft.EntityFrameworkCore;
using TeamTaskBoard.Api.Data;
using TeamTaskBoard.Api.Dtos;

namespace TeamTaskBoard.Api.Services;

public sealed class TaskService(TaskBoardDbContext database, ProjectService? projects = null, TaskCommunication? communication = null)
{
    private ProjectService ProjectAccess => projects ?? new ProjectService(database);
    private async Task<int?> OwnerId(string uid, CancellationToken cancellation)
    {
        var user = await database.Users.AsNoTracking().SingleOrDefaultAsync(row => row.FirebaseUid == uid, cancellation);
        return user?.FirebaseUid == uid ? user.Id : null;
    }

    private IQueryable<BoardTask> ScopedTasks(int? ownerId, bool write = false, bool delete = false) =>
        from task in database.Tasks
        join project in (write ? ProjectAccess.Writable(ownerId, delete) : ProjectAccess.Readable(ownerId))
            on task.ProjectId equals project.Id
        select task;

    private static TaskDto Map(BoardTask task) => new(task.Id, task.ProjectId, task.Title, task.Description,
        task.Status, task.Priority, task.DueDate, task.AssigneeId, task.CreatedAt, task.UpdatedAt, task.Version ?? 0);

    internal IQueryable<WorkspaceMember> Eligible(int workspaceId) =>
        database.WorkspaceMembers.Where(member => member.WorkspaceId == workspaceId &&
            member.Status == "Active" && member.RevokedAt == null &&
            (member.Role == "Owner" || member.Role == "Admin" || member.Role == "Member"));

    internal IQueryable<BoardUser> EligibleAssignees(Project project) =>
        project.WorkspaceId is int workspaceId
            ? database.Users.Where(user => Eligible(workspaceId).Any(member => member.UserId == user.Id) &&
                database.Workspaces.Any(workspace => workspace.Id == workspaceId && workspace.ArchivedAt == null))
            : database.Users.Where(user => user.Id == project.OwnerId);

    internal static bool MatchesVersion(int? requested, int? stored) => requested == (stored ?? 0);

    internal IQueryable<AssignedTaskDto> AssignedTo(int userId) =>
        from task in database.Tasks.AsNoTracking()
        join project in ProjectAccess.Readable(userId) on task.ProjectId equals project.Id
        where task.AssigneeId == userId
        orderby task.DueDate == null, task.DueDate, task.Id
        select new AssignedTaskDto(task.Id, task.Title, task.Status, task.Priority, task.DueDate,
            project.Id, project.Name, project.WorkspaceId);

    public async Task<IReadOnlyList<AssignedTaskDto>> Mine(string uid, CancellationToken cancellation)
    {
        var userId = await OwnerId(uid, cancellation);
        return userId is int id ? await AssignedTo(id).ToListAsync(cancellation) : [];
    }

    public async Task<ProjectAssignmentOptions?> AssignmentOptions(string uid, int id, CancellationToken cancellation)
    {
        var owner = await OwnerId(uid, cancellation);
        var project = await ProjectAccess.Readable(owner).AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, cancellation);
        if (project is null) return null;
        var canWrite = await ProjectAccess.Writable(owner).AnyAsync(row => row.Id == id, cancellation);
        var canDelete = await ProjectAccess.Writable(owner, delete: true).AnyAsync(row => row.Id == id, cancellation);
        var members = await EligibleAssignees(project).OrderBy(user => user.Name).ThenBy(user => user.Id)
            .Select(user => new AssigneeOption(user.Id, user.Name)).ToListAsync(cancellation);
        return new ProjectAssignmentOptions(project.WorkspaceId, canWrite, canDelete, true, members);
    }

    public async Task<TaskPage?> List(string uid, int projectId, TaskFilters filters, CancellationToken cancellation)
    {
        var owner = await OwnerId(uid, cancellation);
        if (!await ProjectAccess.Readable(owner).AnyAsync(project => project.Id == projectId, cancellation))
            return null;

        var query = ScopedTasks(owner).AsNoTracking().Where(task => task.ProjectId == projectId);
        if (filters.Status is not null)
            query = query.Where(task => task.Status == filters.Status);
        if (filters.Priority is not null)
            query = query.Where(task => task.Priority == filters.Priority);
        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var search = filters.Search.Trim();
            query = query.Where(task => task.Title.Contains(search));
        }

        var total = await query.CountAsync(cancellation);
        var items = await query.OrderByDescending(task => task.Id).Skip((filters.Page - 1) * filters.PageSize)
            .Take(filters.PageSize).ToListAsync(cancellation);
        return new TaskPage(items.Select(Map).ToArray(), filters.Page, filters.PageSize, total);
    }

    public async Task<TaskDto?> Get(string uid, int id, CancellationToken cancellation)
    {
        var owner = await OwnerId(uid, cancellation);
        var task = await ScopedTasks(ownerId: owner).AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, cancellation);
        return task is null ? null : Map(task);
    }

    public async Task<(TaskDto? Task, string? Error)> Save(string uid, int id, bool create, SaveTask request,
        CancellationToken cancellation)
    {
        var owner = await OwnerId(uid, cancellation);
        await using var transaction = database.Database.CurrentTransaction is null
            ? await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellation) : null;
        BoardTask? task;
        if (create)
        {
            if (!await ProjectAccess.Writable(owner).AnyAsync(project => project.Id == id, cancellation))
                return (null, null);
            task = new BoardTask { ProjectId = id, Title = request.Title };
        }
        else
        {
            task = await ScopedTasks(owner, write: true).SingleOrDefaultAsync(row => row.Id == id, cancellation);
            if (task is null)
                return (null, null);
        }

        if (!request.HasValidDueDate(task.DueDate, DateOnly.FromDateTime(DateTime.UtcNow)))
            return (null, "The due date cannot be in the past (UTC).");
        if (!create && request.Version is null)
            return (null, "A task version is required for updates.");
        if (!create && !MatchesVersion(request.Version, task.Version))
            return (null, "version-conflict");
        if (request.AssigneeId is int assignee && assignee != task.AssigneeId)
        {
            var project = await database.Projects.AsNoTracking().SingleAsync(row => row.Id == task.ProjectId, cancellation);
            if (!await EligibleAssignees(project).AnyAsync(user => user.Id == assignee, cancellation))
                return (null, "The assignee is not eligible for this project.");
        }

        var assignmentChanged = task.AssigneeId != request.AssigneeId;
        var deadlineChanged = task.DueDate != request.DueDate;
        var statusChanged = task.Status != request.Status;
        task.Title = request.Title.Trim();
        task.Description = request.Description?.Trim();
        task.Status = request.Status;
        task.Priority = request.Priority;
        task.DueDate = request.DueDate;
        task.AssigneeId = request.AssigneeId;
        task.Version = (task.Version ?? 0) + 1;
        if (create)
            database.Tasks.Add(task);
        try
        {
            await database.SaveChangesAsync(cancellation);
            if (communication?.Enabled == true && owner is int actor &&
                (assignmentChanged || !create && (statusChanged || deadlineChanged)))
            {
                var action = assignmentChanged ? "task-assigned" :
                    statusChanged ? (task.Status == "Done" ? "task-completed" : "task-status-changed") : "task-deadline-changed";
                await communication.Record(task.Id, actor, action, task.AssigneeId, cancellation);
                await database.SaveChangesAsync(cancellation);
            }
            if (transaction is not null) await transaction.CommitAsync(cancellation);
            return (Map(task), null);
        }
        catch (DbUpdateConcurrencyException) { return (null, "version-conflict"); }
        catch (DbUpdateException error) when (error.InnerException is MySql.Data.MySqlClient.MySqlException { Number: 1213 or 1205 })
        { return (null, "version-conflict"); }
    }

    public async Task<bool> Delete(string uid, int id, CancellationToken cancellation)
    {
        var owner = await OwnerId(uid, cancellation);
        await using var transaction = ProjectAccess.SharedReadsEnabled
            ? await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellation) : null;
        var task = await ScopedTasks(owner, write: true, delete: true).SingleOrDefaultAsync(row => row.Id == id, cancellation);
        if (task is null)
            return false;
        database.Tasks.Remove(task);
        await database.SaveChangesAsync(cancellation);
        if (transaction is not null) await transaction.CommitAsync(cancellation);
        return true;
    }

    public async Task<IReadOnlyList<OverdueCount>> Overdue(string uid, CancellationToken cancellation)
    {
        var owner = await OwnerId(uid, cancellation);
        if (owner is null)
            return [];

        return await database.Database.SqlQuery<OverdueCount>($"""
            SELECT assignee.id AS UserId, assignee.name AS Name, COUNT(*) AS `Count`
            FROM tasks AS task
            JOIN projects AS project ON project.id = task.project_id
            JOIN users AS assignee ON assignee.id = task.assignee_id
            WHERE project.owner_id = {owner.Value} AND project.workspace_id IS NULL AND task.status <> 'Done'
                AND task.due_date < UTC_DATE()
            GROUP BY assignee.id, assignee.name
            ORDER BY COUNT(*) DESC, assignee.id
            """).ToListAsync(cancellation);
    }
}
