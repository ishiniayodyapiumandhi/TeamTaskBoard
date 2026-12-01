using System.ComponentModel.DataAnnotations;

namespace TeamTaskBoard.Api.Dtos;

public sealed record SaveWorkspace([param: Required, StringLength(150)] string Name,
    [param: StringLength(4000)] string? Description);
public sealed record WorkspaceDto(int Id, string Name, string? Description, string Role);
public sealed record WorkspaceMemberDto(int UserId, string Name, string Role, DateTime JoinedAt);
public sealed record ChangeWorkspaceRole([param: Required, RegularExpression("Admin|Member|Viewer")] string Role);
