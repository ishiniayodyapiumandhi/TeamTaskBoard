using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using TeamTaskBoard.Api.Data;
using TeamTaskBoard.Api.Services;

namespace TeamTaskBoard.Api.Controllers;

public sealed record CreateWorkspaceInvitation(
    [param: Required, EmailAddress, StringLength(255)] string Email,
    [param: Required, RegularExpression("Admin|Member|Viewer")] string Role);

public sealed record RedeemWorkspaceInvitation([param: Required, StringLength(64, MinimumLength = 64)] string Token);

[ApiController]
[Authorize]
[Route("api")]
public sealed class WorkspaceInvitationsController(TaskBoardDbContext database, WorkspaceService workspaces,
    ProjectService projects, IConfiguration configuration) : ControllerBase
{
    private bool Enabled => configuration.GetValue<bool>("Collaboration:InvitationsEnabled");
    private string Uid => User.FindFirst("sub")!.Value;

    private IQueryable<WorkspaceInvitation> Pending(DateTime now) =>
        database.Set<WorkspaceInvitation>().Where(invite => invite.AcceptedAt == null &&
            invite.CancelledAt == null && invite.ExpiresAt > now);

    [HttpGet("workspaces/{id:int}/invitations")]
    public async Task<IActionResult> List(int id, CancellationToken cancellation)
    {
        if (!Enabled) return NotFound();
        var access = await workspaces.Get(Uid, id, cancellation);
        if (access is null) return NotFound();
        if (access.Role is not ("Owner" or "Admin")) return Forbid();
        return Ok(await Pending(DateTime.UtcNow).Where(invite => invite.WorkspaceId == id)
            .OrderBy(invite => invite.ExpiresAt)
            .Select(invite => new { invite.Id, invite.Email, invite.Role, invite.ExpiresAt }).ToListAsync(cancellation));
    }

    [HttpPost("workspaces/{id:int}/invitations")]
    public async Task<IActionResult> Create(int id, CreateWorkspaceInvitation request, CancellationToken cancellation)
    {
        if (!Enabled) return NotFound();
        var access = await workspaces.Get(Uid, id, cancellation);
        if (access is null) return NotFound();
        if (!InvitationPolicy.CanInvite(access.Role, request.Role)) return Forbid();
        var token = InvitationPolicy.Generate();
        var lifetime = Math.Clamp(configuration.GetValue("Collaboration:InvitationHours", 24), 1, 168);
        var invite = new WorkspaceInvitation { WorkspaceId = id, Email = request.Email.Trim(),
            Role = request.Role, TokenHash = InvitationPolicy.Hash(token), ExpiresAt = DateTime.UtcNow.AddHours(lifetime) };
        database.Add(invite);
        await database.SaveChangesAsync(cancellation);
        Response.Headers.CacheControl = "no-store";
        return StatusCode(201, new { invite.Id, invite.ExpiresAt, Token = token });
    }

    [HttpDelete("workspaces/{id:int}/invitations/{inviteId:int}")]
    public async Task<IActionResult> Cancel(int id, int inviteId, CancellationToken cancellation)
    {
        if (!Enabled) return NotFound();
        var access = await workspaces.Get(Uid, id, cancellation);
        if (access is null) return NotFound();
        if (access.Role is not ("Owner" or "Admin")) return Forbid();
        var now = DateTime.UtcNow;
        var query = Pending(now).Where(invite => invite.WorkspaceId == id && invite.Id == inviteId);
        if (access.Role == "Admin") query = query.Where(invite => invite.Role != "Admin");
        return await query.ExecuteUpdateAsync(update => update.SetProperty(invite => invite.CancelledAt, now), cancellation) == 1
            ? NoContent() : NotFound();
    }

    [HttpPost("workspace-invitations/accept")]
    public async Task<IActionResult> Accept(RedeemWorkspaceInvitation request, CancellationToken cancellation)
    {
        if (!Enabled) return NotFound();
        var email = User.FindFirst("email")?.Value;
        if (!bool.TryParse(User.FindFirst("email_verified")?.Value, out var verified) || !verified ||
            email is null || email.Length > 255 || email.IndexOf('@') <= 0)
            return Forbid();
        if (!InvitationPolicy.ValidToken(request.Token)) return NotFound();
        var hash = InvitationPolicy.Hash(request.Token);
        var invite = await Pending(DateTime.UtcNow).AsNoTracking().SingleOrDefaultAsync(row => row.TokenHash == hash, cancellation);
        if (invite is null || !string.Equals(email, invite.Email, StringComparison.OrdinalIgnoreCase) ||
            !InvitationPolicy.CanInvite("Owner", invite.Role))
            return NotFound();

        var user = await projects.EnsureUser(Uid, email, cancellation);
        if (user is null) return Conflict();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellation);
        var now = DateTime.UtcNow;
        var claimed = await Pending(now).Where(row => row.Id == invite.Id &&
            database.Workspaces.Any(workspace => workspace.Id == row.WorkspaceId && workspace.ArchivedAt == null))
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.AcceptedAt, now), cancellation);
        if (claimed != 1) return NotFound();
        if (await database.WorkspaceMembers.AnyAsync(member => member.WorkspaceId == invite.WorkspaceId &&
            member.UserId == user.Id, cancellation))
            return Conflict();

        database.WorkspaceMembers.Add(new WorkspaceMember { WorkspaceId = invite.WorkspaceId,
            UserId = user.Id, Role = invite.Role, Status = "Active", JoinedAt = now });
        try { await database.SaveChangesAsync(cancellation); }
        catch (DbUpdateException error) when (error.InnerException is MySqlException { Number: 1062 })
        {
            return Conflict();
        }
        await transaction.CommitAsync(cancellation);
        return Ok(new { invite.WorkspaceId });
    }
}
