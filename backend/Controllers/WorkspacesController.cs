using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeamTaskBoard.Api.Dtos;
using TeamTaskBoard.Api.Services;

namespace TeamTaskBoard.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/workspaces")]
public sealed class WorkspacesController(WorkspaceService workspaces, IConfiguration configuration) : ControllerBase
{
    private string Uid => User.FindFirst("sub")!.Value;

    [HttpGet("{id:int}/overview")]
    public async Task<IActionResult> Overview(int id, CancellationToken cancellation) =>
        await workspaces.Overview(Uid, id, cancellation) is { } overview ? Ok(overview) : NotFound();

    [HttpPut("{id:int}/members/{userId:int}")]
    public Task<IActionResult> ChangeRole(int id, int userId, ChangeWorkspaceRole request, CancellationToken cancellation) =>
        ChangeMember(id, userId, request.Role, cancellation);

    [HttpDelete("{id:int}/members/{userId:int}")]
    public Task<IActionResult> RemoveMember(int id, int userId, CancellationToken cancellation) =>
        ChangeMember(id, userId, null, cancellation);

    private async Task<IActionResult> ChangeMember(int id, int userId, string? role, CancellationToken cancellation)
    {
        if (!configuration.GetValue<bool>("Collaboration:MemberManagementEnabled") ||
            !configuration.GetValue<bool>("Collaboration:SharedReadsEnabled")) return NotFound();
        return await workspaces.ChangeMember(Uid, id, userId, role, cancellation) switch
        {
            204 => NoContent(),
            403 => Forbid(),
            _ => NotFound()
        };
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellation) =>
        Ok(await workspaces.List(Uid, cancellation));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken cancellation) =>
        await workspaces.Get(Uid, id, cancellation) is { } workspace ? Ok(workspace) : NotFound();

    [HttpPost]
    public async Task<IActionResult> Create(SaveWorkspace request, CancellationToken cancellation)
    {
        var email = User.FindFirst("email")?.Value;
        if (email is null || email.Length > 255 || email.IndexOf('@') <= 0)
            return Problem(statusCode: 400, title: "A Firebase email address is required.");
        var workspace = await workspaces.Create(Uid, email, request, cancellation);
        return workspace is null ? Problem(statusCode: 409, title: "Firebase account conflicts with an existing user.")
            : CreatedAtAction(nameof(Get), new { id = workspace.Id }, workspace);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, SaveWorkspace request, CancellationToken cancellation)
    {
        var (workspace, forbidden) = await workspaces.Update(Uid, id, request, cancellation);
        return forbidden ? Forbid() : workspace is null ? NotFound() : Ok(workspace);
    }

    [HttpGet("{id:int}/members")]
    public async Task<IActionResult> Members(int id, CancellationToken cancellation) =>
        await workspaces.Members(Uid, id, cancellation) is { } members ? Ok(members) : NotFound();

    [HttpGet("{id:int}/projects")]
    public async Task<IActionResult> Projects(int id, CancellationToken cancellation) =>
        await workspaces.ListProjects(Uid, id, cancellation) is { } projects ? Ok(projects) : NotFound();

    [HttpGet("{id:int}/progress")]
    public async Task<IActionResult> Progress(int id, CancellationToken cancellation) =>
        await workspaces.Progress(Uid, id, cancellation) is { } progress ? Ok(progress) : NotFound();

    [HttpPost("{id:int}/projects")]
    public async Task<IActionResult> CreateProject(int id, CreateProjectRequest request, CancellationToken cancellation)
    {
        var (project, forbidden) = await workspaces.CreateProject(Uid, id, request, cancellation);
        return forbidden ? Forbid() : project is null ? NotFound()
            : CreatedAtAction(nameof(ProjectsController.Get), "Projects", new { id = project.Id }, project);
    }
}
