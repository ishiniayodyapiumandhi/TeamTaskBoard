using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using TeamTaskBoard.Api.Data;
using TeamTaskBoard.Api.Dtos;
using TeamTaskBoard.Api.Services;

internal static class MySqlTaskChecks
{
    public static async Task Run()
    {
        var connection = Environment.GetEnvironmentVariable("TaskBoardTest__ConnectionString");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("Set TaskBoardTest__ConnectionString to a separate MySQL test database with the assignment schema.");
        if (!string.Equals(new MySqlConnectionStringBuilder(connection).Database,
                "team_task_board_test", StringComparison.Ordinal))
            throw new InvalidOperationException("The integration test only accepts Database=team_task_board_test.");

        await using var database = new TaskBoardDbContext(new DbContextOptionsBuilder<TaskBoardDbContext>()
            .UseMySQL(connection).Options);
        await using var transaction = await database.Database.BeginTransactionAsync();
        try
        {
            var uid = Guid.NewGuid().ToString("N");
            var project = await new ProjectService(database).Create(uid, uid + "@example.invalid",
                new CreateProjectRequest("Date mapping regression", null), default)
                ?? throw new InvalidOperationException("Could not create the test project.");
            var tasks = new TaskService(database);
            var outsiderUid = Guid.NewGuid().ToString("N");
            var outsider = await new ProjectService(database).EnsureUser(outsiderUid,
                outsiderUid + "@example.invalid", default)
                ?? throw new InvalidOperationException("Could not create the outsider fixture.");
            var dueDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7);
            var (forbidden, forbiddenError) = await tasks.Save(outsider.FirebaseUid, project.Id, true,
                new SaveTask("Unauthorized task", null), default);
            var (invalid, validationError) = await tasks.Save(uid, project.Id, true,
                new SaveTask("Invalid due date", null, DueDate: dueDate.AddDays(-14)), default);
            if (forbidden is not null || forbiddenError is not null || invalid is not null ||
                validationError is null || await database.Tasks.AnyAsync(task => task.ProjectId == project.Id))
                throw new InvalidOperationException("Rejected task creation did not leave the project empty.");
            foreach (DateOnly? date in new DateOnly?[] { dueDate, null })
            {
                var (created, error) = await tasks.Save(uid, project.Id, true,
                    new SaveTask("Date round trip", "Persisted description", "In Progress", "High", date), default);
                if (created is null || error is not null)
                    throw new InvalidOperationException("Could not create the test task.");

                database.ChangeTracker.Clear();
                var page = await tasks.List(uid, project.Id, new TaskFilters(), default);
                var result = page?.Items.FirstOrDefault();
                if (result is null || result.Id != created.Id || result.ProjectId != project.Id ||
                    result.DueDate != date || result.Status != "In Progress" || result.Priority != "High" ||
                    result.Title != "Date round trip" || result.Description != "Persisted description" ||
                    result.AssigneeId is not null || result.Version != 1)
                    throw new InvalidOperationException("Task listing did not return the newest task with the expected fields.");
            }
            var ownerId = await database.Users.Where(user => user.FirebaseUid == uid)
                .Select(user => user.Id).SingleAsync();
            var personalOptions = await tasks.AssignmentOptions(uid, project.Id, default);
            if (personalOptions is null || !personalOptions.Members.Select(member => member.Id).SequenceEqual([ownerId]))
                throw new InvalidOperationException("Personal assignment options did not return exactly the owner.");

            var personal = new SaveTask("Assignment regression", null, AssigneeId: ownerId);
            var (rejectedPersonal, personalError) = await tasks.Save(uid, project.Id, true,
                personal with { AssigneeId = outsider.Id }, default);
            if (rejectedPersonal is not null || personalError != "The assignee is not eligible for this project.")
                throw new InvalidOperationException("Personal assignment accepted an outsider.");
            var (assigned, _) = await tasks.Save(uid, project.Id, true, personal, default);
            if (assigned is null || assigned.AssigneeId != ownerId)
                throw new InvalidOperationException("Personal assignment to the owner failed.");
            var (_, missingVersion) = await tasks.Save(uid, assigned.Id, false, personal, default);
            var (winner, _) = await tasks.Save(uid, assigned.Id, false,
                personal with { Title = "Winning update", Version = assigned.Version }, default);
            var (_, stale) = await tasks.Save(uid, assigned.Id, false,
                personal with { Version = assigned.Version }, default);
            if (missingVersion != "A task version is required for updates." || winner is null ||
                stale != "version-conflict" || (await tasks.Get(uid, assigned.Id, default))?.Title != "Winning update")
                throw new InvalidOperationException("Task version checks did not preserve the winning update.");

            async Task<BoardUser> AddUser()
            {
                var key = Guid.NewGuid().ToString("N");
                return await new ProjectService(database).EnsureUser(key, key + "@example.invalid", default)
                    ?? throw new InvalidOperationException("Could not provision assignment fixture.");
            }
            var eligible = await AddUser();
            var viewer = await AddUser();
            var revoked = await AddUser();
            var now = DateTime.UtcNow;
            var workspace = new Workspace { Name = "Assignment test", CreatedByUserId = ownerId,
                CreatedAt = now, UpdatedAt = now };
            database.Workspaces.Add(workspace);
            await database.SaveChangesAsync();
            database.WorkspaceMembers.AddRange(
                new WorkspaceMember { WorkspaceId = workspace.Id, UserId = ownerId, Role = "Owner", Status = "Active", JoinedAt = now },
                new WorkspaceMember { WorkspaceId = workspace.Id, UserId = eligible.Id, Role = "Member", Status = "Active", JoinedAt = now },
                new WorkspaceMember { WorkspaceId = workspace.Id, UserId = viewer.Id, Role = "Viewer", Status = "Active", JoinedAt = now },
                new WorkspaceMember { WorkspaceId = workspace.Id, UserId = revoked.Id, Role = "Member", Status = "Revoked", JoinedAt = now, RevokedAt = now });
            var workspaceProject = new Project { Name = "Assignment scope", OwnerId = ownerId, WorkspaceId = workspace.Id };
            database.Projects.Add(workspaceProject);
            await database.SaveChangesAsync();
            var workspaceOptions = await tasks.AssignmentOptions(uid, workspaceProject.Id, default);
            if (workspaceOptions is null || !workspaceOptions.Members.Select(member => member.Id).ToHashSet().SetEquals([ownerId, eligible.Id]) ||
                await tasks.AssignmentOptions(outsiderUid, workspaceProject.Id, default) is not null)
                throw new InvalidOperationException("Workspace options do not match authorized assignment scope.");
            foreach (var ineligible in new[] { outsider.Id, viewer.Id, revoked.Id })
            {
                var (rejected, reason) = await tasks.Save(uid, workspaceProject.Id, true,
                    personal with { AssigneeId = ineligible }, default);
                if (rejected is not null || reason != "The assignee is not eligible for this project.")
                    throw new InvalidOperationException("An ineligible workspace assignment was accepted.");
            }
            var (workspaceTask, _) = await tasks.Save(uid, workspaceProject.Id, true,
                personal with { AssigneeId = eligible.Id }, default);
            if (workspaceTask is null || workspaceTask.AssigneeId != eligible.Id)
                throw new InvalidOperationException("Eligible assignment failed with shared reads disabled.");
            var (badUpdate, _) = await tasks.Save(uid, workspaceTask.Id, false,
                personal with { AssigneeId = revoked.Id, Version = workspaceTask.Version }, default);
            if (badUpdate is not null || (await tasks.Get(uid, workspaceTask.Id, default))?.AssigneeId != eligible.Id)
                throw new InvalidOperationException("Rejected workspace assignment changed the stored assignee.");

            var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
            database.Tasks.AddRange(
                new BoardTask { ProjectId = project.Id, Title = "Overdue", AssigneeId = ownerId, DueDate = yesterday },
                new BoardTask { ProjectId = project.Id, Title = "Completed", AssigneeId = ownerId, DueDate = yesterday, Status = "Done" },
                new BoardTask { ProjectId = project.Id, Title = "Future", AssigneeId = ownerId, DueDate = dueDate },
                new BoardTask { ProjectId = project.Id, Title = "No due date", AssigneeId = ownerId },
                new BoardTask { ProjectId = project.Id, Title = "Unassigned", DueDate = yesterday });
            await database.SaveChangesAsync();
            var report = await tasks.Overdue(uid, default);
            if (report.Count != 1 || report[0].UserId != ownerId || report[0].Count != 1)
                throw new InvalidOperationException("The overdue report did not return the expected assignee and count.");
        }
        finally
        {
            await transaction.RollbackAsync();
        }
        Console.WriteLine("PASS: MySQL task creation and listing round-trip a date and a null due date.");
        Console.WriteLine("PASS: Invalid and unauthorized task creates insert no rows; newest task appears first.");
        Console.WriteLine("PASS: MySQL personal and workspace assignment options and writes enforce eligibility with shared reads off.");
        Console.WriteLine("PASS: MySQL required version and stale write checks preserve the winning task update.");
        Console.WriteLine("PASS: MySQL overdue report counts the assigned overdue task and excludes completed, future, unassigned and undated tasks.");
    }
}
