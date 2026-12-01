using Microsoft.EntityFrameworkCore;
using TeamTaskBoard.Api.Data;

namespace TeamTaskBoard.Api.Services;

public sealed class Messaging(TaskBoardDbContext database, ProjectService projects)
{
    public bool Enabled => false;

    internal static string DirectKey(int first, int second) => $"direct:{Math.Min(first, second)}:{Math.Max(first, second)}";
    internal static bool CanPost(string? role) => role is "Owner" or "Admin" or "Member";
    internal IQueryable<WorkspaceMember> Active => database.WorkspaceMembers.Where(member =>
        member.Status == "Active" && member.RevokedAt == null &&
        database.Workspaces.Any(workspace => workspace.Id == member.WorkspaceId && workspace.ArchivedAt == null));

    internal IQueryable<Conversation> Visible(int actor) => database.Set<Conversation>().Where(row =>
        Active.Any(member => member.UserId == actor && member.WorkspaceId == row.WorkspaceId) &&
        (row.FirstUserId == null || ((row.FirstUserId == actor || row.SecondUserId == actor) &&
            Active.Any(member => member.UserId == row.FirstUserId && member.WorkspaceId == row.WorkspaceId) &&
            Active.Any(member => member.UserId == row.SecondUserId && member.WorkspaceId == row.WorkspaceId))) &&
        (row.ProjectId == null || projects.Readable(actor).Any(project => project.Id == row.ProjectId && project.WorkspaceId == row.WorkspaceId)));
}
