using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using TeamTaskBoard.Api.Data;
using TeamTaskBoard.Api.Controllers;
using TeamTaskBoard.Api.Dtos;

if (args.Contains("--teamflow-dev-connection"))
{
    Environment.ExitCode = await DevConnectionCheck.Run();
    return;
}

static void Check(bool passed, string description)
{
    if (!passed)
        throw new InvalidOperationException(description);
    Console.WriteLine($"PASS: {description}");
}

using var services = new ServiceCollection().AddLogging().AddControllers().Services.BuildServiceProvider();
var validator = services.GetRequiredService<IObjectModelValidator>();

ModelStateDictionary Validate(object model)
{
    var context = new ActionContext(new DefaultHttpContext { RequestServices = services },
        new RouteData(), new ActionDescriptor());
    validator.Validate(context, null, string.Empty, model);
    return context.ModelState;
}

bool Valid(object model) => Validate(model).IsValid;

Check(Valid(new CreateProjectRequest("Demo", null)), "Project description is optional");
Check(Valid(new CreateProjectRequest("Demo", new string('x', 4000))), "Project accepts a 4000-character description");
var invalidProject = Validate(new CreateProjectRequest("Demo", new string('x', 4001)));
Check(!invalidProject.IsValid && invalidProject["Description"]?.Errors.Count == 1,
    "MVC rejects an oversized project description on the Description field");
Check(!Valid(new CreateProjectRequest(" ", null)), "MVC rejects a blank project name");
using var mappingContext = new TaskBoardDbContext(new DbContextOptionsBuilder<TaskBoardDbContext>()
    .UseMySQL("Server=localhost;Database=mapping_only").Options);
var dueDateMapping = mappingContext.Model.FindEntityType(typeof(BoardTask))!
    .FindProperty(nameof(BoardTask.DueDate))!.GetRelationalTypeMapping();
Check(dueDateMapping.StoreType == "date" && dueDateMapping.Converter?.ProviderClrType == typeof(DateTime),
    "MySQL DATE uses DateTime as its provider type");

var request = new SaveTask("Prepare demo", null);
Check(Valid(request), "Task defaults are valid");
Check(!Valid(request with { Title = " " }), "Blank title is rejected");
Check(!Valid(request with { Status = "Blocked" }), "Unknown status is rejected");
Check(!Valid(request with { Priority = "Urgent" }), "Unknown priority is rejected");
Check(!Valid(request with { AssigneeId = 0 }), "Invalid assignee ID is rejected");
Check(!Valid(request with { Description = new string('x', 4001) }), "Oversized task description is rejected");
Check(Valid(new TaskFilters()), "Default paging is valid");
Check(!Valid(new TaskFilters { Page = 0 }), "Page zero is rejected");
Check(!Valid(new TaskFilters { PageSize = 101 }), "Oversized page is rejected");

var today = new DateOnly(2026, 11, 19);
var yesterday = today.AddDays(-1);
Check(!(request with { DueDate = yesterday }).HasValidDueDate(null, today), "New overdue date is rejected");
Check((request with { DueDate = yesterday }).HasValidDueDate(yesterday, today), "Unchanged overdue date is allowed");
Check((request with { DueDate = today }).HasValidDueDate(null, today), "Today's due date is allowed");

Check(Valid(new SaveWorkspace("Personal workspace", null)), "Valid workspace payload is accepted");
Check(Valid(new SaveComment("A reply")) && !Valid(new SaveComment(" ")) &&
    !Valid(new SaveComment(new string('x', 2001))), "MVC rejects blank and oversized comments");
var commentConfig = new Microsoft.Extensions.Configuration.ConfigurationManager();
var messaging = new TeamTaskBoard.Api.Services.Messaging(mappingContext,
    new TeamTaskBoard.Api.Services.ProjectService(mappingContext));
Check(!messaging.Enabled && TeamTaskBoard.Api.Services.Messaging.DirectKey(9, 2) ==
    TeamTaskBoard.Api.Services.Messaging.DirectKey(2, 9), "Messaging defaults off and direct pairs share one key");
Check(!TeamTaskBoard.Api.Services.Messaging.CanPost("Viewer") &&
    TeamTaskBoard.Api.Services.Messaging.CanPost("Member") && !Valid(new MessageInput(" ")),
    "Viewers cannot send and blank messages fail MVC validation");
var messageScope = messaging.Visible(7).ToQueryString();
Check(messageScope.Contains("`first_user_id`") && messageScope.Contains("`second_user_id`") &&
    messageScope.Contains("`revoked_at`") && messageScope.Contains("`workspace_id`"),
    "Conversation SQL scopes private participants and active workspace membership");
var communication = new TeamTaskBoard.Api.Services.TaskCommunication(mappingContext,
    new TeamTaskBoard.Api.Services.ProjectService(mappingContext), commentConfig);
Check(!communication.Enabled, "Task communication is disabled by default");
var reminderNow = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);
Check(TeamTaskBoard.Api.Services.TaskCommunication.DeadlineAction(new DateOnly(2026, 11, 29), reminderNow, 24) == "deadline-overdue",
    "Reminders classify a due date before today as overdue");
Check(TeamTaskBoard.Api.Services.TaskCommunication.DeadlineAction(new DateOnly(2026, 11, 30), reminderNow, 24) == "deadline-upcoming" &&
    TeamTaskBoard.Api.Services.TaskCommunication.DeadlineAction(new DateOnly(2026, 12, 1), reminderNow, 24) is null,
    "Reminders respect the UTC deadline window");
var inboxSql = communication.Inbox(7).ToQueryString();
Check(inboxSql.Contains("`recipient_id`") && inboxSql.Contains("`owner_id`"),
    "Notification inbox SQL uses recipient and project ownership scope");
commentConfig["Comments:MySqlEnabled"] = "true";
commentConfig["Firestore:Disabled"] = "false";
Check(!TaskCommentsController.Enabled(commentConfig), "MySQL comment mode does not activate while Firestore is enabled");
commentConfig["Firestore:Disabled"] = "true";
Check(TaskCommentsController.Enabled(commentConfig), "MySQL comments can run with Firestore disabled");
commentConfig["Communication:Enabled"] = "true";
commentConfig["ConnectionStrings:TaskBoard"] = "Server=localhost;Database=custom_teamflow;";
Check(communication.Enabled, "Communication supports a configurable database name");
var assignments = new TeamTaskBoard.Api.Services.TaskService(mappingContext);
var workspaceAssignments = assignments.EligibleAssignees(new Project { OwnerId = 7, Name = "Workspace", WorkspaceId = 8 }).ToQueryString();
var personalAssignments = assignments.EligibleAssignees(new Project { OwnerId = 7, Name = "Personal" }).ToQueryString();
Check(workspaceAssignments.Contains("`workspace_members`") && workspaceAssignments.Contains("`revoked_at`") &&
    workspaceAssignments.Contains("Active") && !workspaceAssignments.Contains("Viewer"),
    "Workspace assignment eligibility requires an active non-viewer workspace member even without shared reads");
Check(!personalAssignments.Contains("`workspace_members`") && personalAssignments.Contains("WHERE"),
    "Personal assignment eligibility is based on project ownership");
Check(!TeamTaskBoard.Api.Services.TaskService.MatchesVersion(null, null) &&
    TeamTaskBoard.Api.Services.TaskService.MatchesVersion(0, null) &&
    !TeamTaskBoard.Api.Services.TaskService.MatchesVersion(1, 2),
    "Task updates require a version, normalize legacy null to zero and reject stale versions");

Check(!TaskCommentsController.MayChange(false, true, true, true) &&
    !TaskCommentsController.MayChange(true, false, true, false) &&
    TaskCommentsController.MayChange(true, false, true, true) &&
    TaskCommentsController.MayChange(true, true, false, false),
    "Comments allow author edits and moderator deletes, but deny read-only users");
var projectService = new TeamTaskBoard.Api.Services.ProjectService(mappingContext);
var progressSql = projectService.ProgressQuery(7).ToQueryString();
var calendarSql = ProductivityController.CalendarTasks(mappingContext.Tasks,
    new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1)).ToQueryString();
Check(calendarSql.Contains("`due_date`") && calendarSql.Contains(">=") && calendarSql.Contains("<="),
    "MySQL translates inclusive calendar due-date bounds");
Check(progressSql.Contains("`owner_id`") && progressSql.Contains("WHERE") &&
    progressSql.Contains("COUNT(", StringComparison.OrdinalIgnoreCase) && progressSql.Contains("'Done'"),
    "MySQL translates owner-scoped project progress and task counts");
var workspaceService = new TeamTaskBoard.Api.Services.WorkspaceService(mappingContext,
    new TeamTaskBoard.Api.Services.ProjectService(mappingContext));
var detailSql = workspaceService.Accessible(7, 1).Take(2).ToQueryString();
Check(detailSql.Contains("`workspace_members`") && detailSql.Contains("`user_id`") &&
    detailSql.Contains("workspaceId"), "MySQL translates workspace detail with membership and workspace filters");
Check(workspaceService.Accessible(7).ToQueryString().Contains("ORDER BY"),
    "MySQL translates ordered workspace listing");
Check(!Valid(new SaveWorkspace(" ", null)), "Blank workspace name is rejected");
var invitationToken = TeamTaskBoard.Api.Services.InvitationPolicy.Generate();
var sharedConfig = new Microsoft.Extensions.Configuration.ConfigurationManager();
sharedConfig["Collaboration:SharedReadsEnabled"] = "true";
var sharedProjects = new TeamTaskBoard.Api.Services.ProjectService(mappingContext, sharedConfig);
var sharedReadSql = sharedProjects.Readable(7).ToQueryString();
var sharedWriteSql = sharedProjects.Writable(7).ToQueryString();
var sharedTasks = new TeamTaskBoard.Api.Services.TaskService(mappingContext, sharedProjects);
var mineRoute = typeof(TasksController).GetMethod(nameof(TasksController.Mine))!
    .GetCustomAttribute<HttpMethodAttribute>();
Check(mineRoute?.Template == "api/tasks/mine" && mineRoute.HttpMethods.Contains("GET"),
    "Assigned tasks exposes the GET route used by Assistant and My Tasks");
var mineSql = sharedTasks.AssignedTo(7).ToQueryString();
Check(mineSql.Contains("`workspace_members`") && mineSql.Contains("`revoked_at`") &&
    mineSql.Contains("`owner_id`") && mineSql.Contains("`assignee_id`"),
    "My Tasks SQL scopes assigned tasks to readable personal or workspace projects");
Check(!new TeamTaskBoard.Api.Services.TaskService(mappingContext).AssignedTo(7).ToQueryString()
    .Contains("`workspace_members`"), "My Tasks remains available without shared reads and does not query memberships");
Check(sharedTasks.Eligible(8).ToQueryString().Contains("`revoked_at`") &&
    sharedTasks.AssignedTo(7).ToQueryString().Contains("`assignee_id`") &&
    mappingContext.Model.FindEntityType(typeof(TeamTaskBoard.Api.Data.BoardTask))!
        .FindProperty("Version")!.IsConcurrencyToken,
    "MySQL translates eligible members and My Tasks; task version is a concurrency token");
Check(sharedReadSql.Contains("`workspace_members`") && sharedReadSql.Contains("`revoked_at`") &&
    sharedReadSql.Contains("`owner_id`") && sharedWriteSql.Contains("`role`"),
    "Shared project queries translate membership, revocation, personal ownership and write role constraints");
Check(TeamTaskBoard.Api.Services.WorkspacePermissions.CanChangeMember("Owner", "Admin", "Viewer") &&
    TeamTaskBoard.Api.Services.WorkspacePermissions.CanChangeMember("Admin", "Member", null) &&
    !TeamTaskBoard.Api.Services.WorkspacePermissions.CanChangeMember("Admin", "Member", "Admin") &&
    !TeamTaskBoard.Api.Services.WorkspacePermissions.CanChangeMember("Admin", "Admin", null) &&
    !TeamTaskBoard.Api.Services.WorkspacePermissions.CanChangeMember("Owner", "Owner", null) &&
    !TeamTaskBoard.Api.Services.WorkspacePermissions.CanChangeMember("Owner", "Owner", "Viewer") &&
    !TeamTaskBoard.Api.Services.WorkspacePermissions.CanChangeMember("Member", "Viewer", null) &&
    !TeamTaskBoard.Api.Services.WorkspacePermissions.CanChangeMember("Viewer", "Member", null),
    "Member management enforces role limits and protects owners");
Check(TeamTaskBoard.Api.Services.InvitationPolicy.ValidToken(invitationToken) &&
    TeamTaskBoard.Api.Services.InvitationPolicy.Hash(invitationToken) != invitationToken,
    "Invitation token syntax and digest differ");
Check(!TeamTaskBoard.Api.Services.InvitationPolicy.CanInvite("Admin", "Admin") &&
    !TeamTaskBoard.Api.Services.InvitationPolicy.CanInvite("Member", "Viewer") &&
    !TeamTaskBoard.Api.Services.InvitationPolicy.CanInvite("Viewer", "Viewer") &&
    TeamTaskBoard.Api.Services.InvitationPolicy.CanInvite("Owner", "Admin"),
    "Invitation role limits prevent privilege escalation");
foreach (var controller in new[] { typeof(ProjectsController), typeof(TasksController), typeof(CommentAccessController), typeof(WorkspacesController), typeof(WorkspaceInvitationsController) })
{
    Check(controller.IsDefined(typeof(AuthorizeAttribute), inherit: true), $"{controller.Name} requires authorization");
    Check(!controller.IsDefined(typeof(AllowAnonymousAttribute), inherit: true) &&
        controller.GetMethods().Where(method => method.IsDefined(typeof(HttpMethodAttribute), inherit: true))
            .All(method => !method.IsDefined(typeof(AllowAnonymousAttribute), inherit: true)),
        $"{controller.Name} has no anonymous route overrides");
}

if (args.Contains("--mysql"))
    await MySqlTaskChecks.Run();
