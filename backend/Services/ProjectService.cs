using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using TeamTaskBoard.Api.Data;
using TeamTaskBoard.Api.Dtos;

namespace TeamTaskBoard.Api.Services;

public sealed class ProjectService(TaskBoardDbContext database, IConfiguration? configuration = null)
{
    internal bool SharedReadsEnabled => configuration?.GetValue<bool>("Collaboration:SharedReadsEnabled") == true;
    internal bool SharedWritesEnabled => SharedReadsEnabled &&
        configuration?.GetValue<bool>("Collaboration:SharedWritesEnabled") == true;

    internal IQueryable<Project> Readable(int? userId) => Scope(userId, SharedReadsEnabled);
    internal IQueryable<Project> Writable(int? userId, bool delete = false) => Scope(userId, false, delete);

    internal IQueryable<Project> Scope(int? userId, bool share, bool delete = false) =>
        database.Projects.Where(project =>
            (!SharedReadsEnabled || project.WorkspaceId == null) && project.OwnerId == userId ||
            SharedReadsEnabled && project.WorkspaceId != null && (share || SharedWritesEnabled || project.OwnerId == userId) &&
            database.Workspaces.Any(workspace => workspace.Id == project.WorkspaceId && workspace.ArchivedAt == null) &&
            database.WorkspaceMembers.Any(member => member.WorkspaceId == project.WorkspaceId &&
                member.UserId == userId && member.Status == "Active" && member.RevokedAt == null &&
                (share || member.Role == "Owner" || member.Role == "Admin" || (!delete && member.Role == "Member"))));

    internal IQueryable<ProjectProgressDto> ProgressQuery(int ownerId) =>
        Readable(ownerId).AsNoTracking().Where(project => project.WorkspaceId == null)
            .OrderByDescending(project => project.Id)
            .Select(project => new ProjectProgressDto(project.Id, project.Name,
                database.Tasks.Count(task => task.ProjectId == project.Id),
                database.Tasks.Count(task => task.ProjectId == project.Id && task.Status == "Done")));

    public async Task<IReadOnlyList<ProjectProgressDto>> Progress(string uid, CancellationToken cancellation)
    {
        var owner = await FindOwner(uid, cancellation);
        return owner is null ? [] : await ProgressQuery(owner.Id).ToListAsync(cancellation);
    }

    public async Task<IReadOnlyList<ProjectDto>> List(string uid, CancellationToken cancellation)
    {
        var owner = await FindOwner(uid, cancellation);
        if (owner is null)
            return [];

        return await Readable(owner.Id).AsNoTracking().Where(project => project.WorkspaceId == null)
            .OrderByDescending(project => project.Id)
            .Select(project => new ProjectDto(project.Id, project.Name, project.Description, project.CreatedAt, project.WorkspaceId))
            .ToListAsync(cancellation);
    }

    public async Task<ProjectDto?> Get(string uid, int id, CancellationToken cancellation)
    {
        var owner = await FindOwner(uid, cancellation);
        if (owner is null)
            return null;

        return await Readable(owner.Id).AsNoTracking()
            .Where(project => project.Id == id)
            .Select(project => new ProjectDto(project.Id, project.Name, project.Description, project.CreatedAt, project.WorkspaceId))
            .SingleOrDefaultAsync(cancellation);
    }

    public async Task<ProjectDto?> Create(string uid, string email, CreateProjectRequest request,
        CancellationToken cancellation)
    {
        var owner = await EnsureUser(uid, email, cancellation);
        if (owner is null)
            return null;

        var project = new Project { OwnerId = owner.Id, Name = request.Name.Trim(), Description = request.Description?.Trim() };
        database.Projects.Add(project);
        await database.SaveChangesAsync(cancellation);
        return new ProjectDto(project.Id, project.Name, project.Description, project.CreatedAt);
    }

    public async Task<BoardUser?> EnsureUser(string uid, string email, CancellationToken cancellation)
    {
        var owner = await FindOwner(uid, cancellation);
        if (owner is null)
        {
            var name = email[..Math.Min(email.IndexOf('@'), 100)];
            owner = new BoardUser { FirebaseUid = uid, Email = email, Name = name };
            database.Users.Add(owner);
            try
            {
                await database.SaveChangesAsync(cancellation);
            }
            catch (DbUpdateException error) when (error.InnerException is MySqlException { Number: 1062 })
            {
                database.Entry(owner).State = EntityState.Detached;
                owner = await FindOwner(uid, cancellation);
                if (owner is null)
                    return null;
            }
        }

        return owner;
    }

    internal async Task<BoardUser?> FindOwner(string uid, CancellationToken cancellation)
    {
        var owner = await database.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.FirebaseUid == uid, cancellation);
        return owner?.FirebaseUid == uid ? owner : null;
    }
}
