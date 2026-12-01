namespace TeamTaskBoard.Api.Services;

internal static class WorkspacePermissions
{
    internal static bool CanManageMembers(string actor) => actor is "Owner" or "Admin";

    internal static bool CanChangeMember(string actor, string target, string? replacement) =>
        ((actor, target) is ("Owner", "Admin" or "Member" or "Viewer") or
            ("Admin", "Member" or "Viewer")) &&
        (replacement is null || InvitationPolicy.CanInvite(actor, replacement));
}
