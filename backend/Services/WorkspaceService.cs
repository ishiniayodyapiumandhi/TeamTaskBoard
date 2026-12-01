using Microsoft.EntityFrameworkCore;
using TeamTaskBoard.Api.Data;
using TeamTaskBoard.Api.Dtos;

namespace TeamTaskBoard.Api.Services;

public sealed class WorkspaceService(TaskBoardDbContext database, ProjectService projects)
{
    internal IQueryable<Project> WorkspaceProjects(int userId, int workspaceId, bool shared) =>
        from project in database.Projects.AsNoTracking()
        join workspace in database.Workspaces on project.WorkspaceId equals (int?)workspace.Id
        join member in database.WorkspaceMembers on workspace.Id equals member.WorkspaceId
        where workspace.Id == workspaceId && workspace.ArchivedAt == null &&
            member.UserId == userId && member.Status == "Active" && member.RevokedAt == null &&
            (shared || project.OwnerId == userId)
        select project;

    internal IQueryable<ProjectProgressDto> ProgressQuery(int userId, int id) =>
        WorkspaceProjects(userId, id, projects.SharedReadsEnabled).OrderBy(project => project.Id)
            .Select(project => new ProjectProgressDto(project.Id, project.Name,
                database.Tasks.Count(task => task.ProjectId == project.Id),
                database.Tasks.Count(task => task.ProjectId == project.Id && task.Status == "Done")));

    public async Task<IReadOnlyList<ProjectProgressDto>?> Progress(string uid, int id, CancellationToken cancellation)
    {
        var user = await projects.FindOwner(uid, cancellation);
        if (user is null || !await Accessible(user.Id, id).AnyAsync(cancellation)) return null;
        return await ProgressQuery(user.Id, id).ToListAsync(cancellation);
    }

    public async Task<object?> Overview(string uid, int id, CancellationToken cancellation)
    {
        var user = await projects.FindOwner(uid, cancellation);
        if (user is null || !await Accessible(user.Id, id).AnyAsync(cancellation)) return null;
        var scope = WorkspaceProjects(user.Id, id, projects.SharedReadsEnabled);
        var tasks = from task in database.Tasks join project in scope on task.ProjectId equals project.Id select task;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var totals = await tasks.GroupBy(task => task.Status).Select(group => new
        {
            Status = group.Key, Count = group.Count(),
            Overdue = group.Count(task => task.Status != "Done" && task.DueDate < today)
        }).ToListAsync(cancellation);
        var deadlines = await tasks.Where(task => task.Status != "Done" && task.DueDate >= today)
            .OrderBy(task => task.DueDate).ThenBy(task => task.Id).Take(5)
            .Select(task => new { task.Id, task.ProjectId, task.Title, task.DueDate }).ToListAsync(cancellation);
        var members = await Members(uid, id, cancellation);
        return members is null ? null : new { ProjectCount = await scope.CountAsync(cancellation),
            MemberCount = members.Count, Totals = totals, Deadlines = deadlines };
    }

    internal async Task<int> ChangeMember(string uid, int id, int targetId, string? role, CancellationToken cancellation)
    {
        var actor = await projects.FindOwner(uid, cancellation);
        if (actor is null) return 404;

        await using var transaction = await database.Database.BeginTransactionAsync(cancellation);
        var workspace = await database.Workspaces.FromSqlInterpolated(
            $"SELECT * FROM workspaces WHERE id = {id} AND archived_at IS NULL FOR UPDATE").ToListAsync(cancellation);
        if (workspace.Count != 1) return 404;

        var active = database.WorkspaceMembers.Where(member => member.WorkspaceId == id &&
            member.Status == "Active" && member.RevokedAt == null);
        var membership = await active.SingleOrDefaultAsync(member => member.UserId == actor.Id, cancellation);
        if (membership is null) return 404;
        if (!WorkspacePermissions.CanManageMembers(membership.Role)) return 403;
        var target = await active.SingleOrDefaultAsync(member => member.UserId == targetId, cancellation);
        if (target is null) return 404;
        if (!WorkspacePermissions.CanChangeMember(membership.Role, target.Role, role)) return 403;

        if (role is null)
        {
            target.Status = "Revoked";
            target.RevokedAt = DateTime.UtcNow;
        }
        else target.Role = role;
        await database.SaveChangesAsync(cancellation);
        await transaction.CommitAsync(cancellation);
        return 204;
    }

    internal IQueryable<WorkspaceDto> Accessible(int userId, int? workspaceId = null) =>
        from workspace in database.Workspaces.AsNoTracking()
        join member in database.WorkspaceMembers on workspace.Id equals member.WorkspaceId
        where member.UserId == userId && member.Status == "Active" &&
            member.RevokedAt == null && workspace.ArchivedAt == null &&
            (workspaceId == null || workspace.Id == workspaceId)
        orderby workspace.Id
        select new WorkspaceDto(workspace.Id, workspace.Name, workspace.Description, member.Role);

    public async Task<IReadOnlyList<WorkspaceDto>> List(string uid, CancellationToken cancellation)
    {
        var user = await projects.FindOwner(uid, cancellation);
        return user is null ? [] : await Accessible(user.Id).ToListAsync(cancellation);
    }

    public async Task<WorkspaceDto?> Get(string uid, int id, CancellationToken cancellation)
    {
        var user = await projects.FindOwner(uid, cancellation);
        return user is null ? null : await Accessible(user.Id, id).SingleOrDefaultAsync(cancellation);
    }

    public async Task<WorkspaceDto?> Create(string uid, string email, SaveWorkspace request, CancellationToken cancellation)
    {
        var user = await projects.EnsureUser(uid, email, cancellation);
        if (user is null)
            return null;

        await using var transaction = await database.Database.BeginTransactionAsync(cancellation);
        var now = DateTime.UtcNow;
        var workspace = new Workspace { Name = request.Name.Trim(), Description = request.Description?.Trim(),
            CreatedByUserId = user.Id, CreatedAt = now, UpdatedAt = now };
        database.Workspaces.Add(workspace);
        await database.SaveChangesAsync(cancellation);
        database.WorkspaceMembers.Add(new WorkspaceMember { WorkspaceId = workspace.Id, UserId = user.Id,
            Role = "Owner", Status = "Active", JoinedAt = now });
        await database.SaveChangesAsync(cancellation);
        await transaction.CommitAsync(cancellation);
        return new WorkspaceDto(workspace.Id, workspace.Name, workspace.Description, "Owner");
    }

    public async Task<(WorkspaceDto? Workspace, bool Forbidden)> Update(string uid, int id, SaveWorkspace request,
        CancellationToken cancellation)
    {
        var access = await Get(uid, id, cancellation);
        if (access is null)
            return (null, false);
        if (access.Role is not ("Owner" or "Admin"))
            return (null, true);

        var workspace = await database.Workspaces.SingleAsync(row => row.Id == id, cancellation);
        workspace.Name = request.Name.Trim();
        workspace.Description = request.Description?.Trim();
        workspace.UpdatedAt = DateTime.UtcNow;
        await database.SaveChangesAsync(cancellation);
        return (new WorkspaceDto(id, workspace.Name, workspace.Description, access.Role), false);
    }

    public async Task<IReadOnlyList<WorkspaceMemberDto>?> Members(string uid, int id, CancellationToken cancellation)
    {
        if (await Get(uid, id, cancellation) is null)
            return null;
        return await (from member in database.WorkspaceMembers
            join user in database.Users on member.UserId equals user.Id
            where member.WorkspaceId == id && member.Status == "Active" && member.RevokedAt == null
            orderby user.Name, user.Id
            select new WorkspaceMemberDto(user.Id, user.Name, member.Role, member.JoinedAt)).ToListAsync(cancellation);
    }

    public async Task<IReadOnlyList<ProjectDto>?> ListProjects(string uid, int id, CancellationToken cancellation)
    {
        var user = await projects.FindOwner(uid, cancellation);
        if (user is null || !await Accessible(user.Id, id).AnyAsync(cancellation))
            return null;
        return await WorkspaceProjects(user.Id, id, projects.SharedReadsEnabled)
            .OrderByDescending(project => project.Id)
            .Select(project => new ProjectDto(project.Id, project.Name, project.Description, project.CreatedAt, project.WorkspaceId))
            .ToListAsync(cancellation);
    }

    public async Task<(ProjectDto? Project, bool Forbidden)> CreateProject(string uid, int id, CreateProjectRequest request,
        CancellationToken cancellation)
    {
        var user = await projects.FindOwner(uid, cancellation);
        var access = user is null ? null : await Accessible(user.Id, id).SingleOrDefaultAsync(cancellation);
        if (access is null || user is null)
            return (null, false);
        if (access.Role is not ("Owner" or "Admin"))
            return (null, true);
        var project = new Project { WorkspaceId = id, OwnerId = user.Id, Name = request.Name.Trim(),
            Description = request.Description?.Trim() };
        database.Projects.Add(project);
        await database.SaveChangesAsync(cancellation);
        return (new ProjectDto(project.Id, project.Name, project.Description, project.CreatedAt, project.WorkspaceId), false);
    }
}
