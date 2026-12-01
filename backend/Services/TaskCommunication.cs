using Microsoft.EntityFrameworkCore;
using TeamTaskBoard.Api.Data;

namespace TeamTaskBoard.Api.Services;

public sealed class TaskCommunication(TaskBoardDbContext database, ProjectService projects, IConfiguration configuration)
{
    public bool Enabled => configuration.GetValue<bool>("Communication:Enabled") &&
        configuration.GetValue("Firestore:Disabled", true);

    internal IQueryable<TaskActivity> VisibleActivity(int actor) =>
        from activity in database.TaskActivities
        join task in database.Tasks on activity.TaskId equals task.Id
        join project in projects.Readable(actor) on task.ProjectId equals project.Id
        select activity;

    internal IQueryable<TaskNotification> Inbox(int actor) =>
        from notification in database.TaskNotifications
        join activity in VisibleActivity(actor) on notification.ActivityId equals activity.Id
        where notification.RecipientId == actor
        select notification;

    public async Task Record(int taskId, int actor, string action, int? recipient, CancellationToken cancellation)
    {
        if (!Enabled) return;
        var activity = new TaskActivity { TaskId = taskId, ActorId = actor, Action = action, CreatedAt = DateTime.UtcNow };
        if (recipient is int id && id != actor && await (
            from task in database.Tasks
            join project in projects.Readable(id) on task.ProjectId equals project.Id
            where task.Id == taskId
            select task.Id).AnyAsync(cancellation))
            activity.Notifications.Add(new TaskNotification { RecipientId = id });
        database.TaskActivities.Add(activity);
    }

    internal static string? DeadlineAction(DateOnly due, DateTime now, int hours) =>
        due < DateOnly.FromDateTime(now) ? "deadline-overdue" :
        due.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc) <= now.AddHours(hours) ? "deadline-upcoming" : null;

    public async Task Remind(CancellationToken cancellation)
    {
        if (!Enabled || !configuration.GetValue<bool>("Communication:RemindersEnabled")) return;
        var now = DateTime.UtcNow;
        var hours = Math.Clamp(configuration.GetValue("Communication:ReminderHours", 24), 1, 168);
        var through = DateOnly.FromDateTime(now.AddHours(hours));
        var sql = from task in database.Tasks.AsNoTracking()
            where task.AssigneeId != null && task.Status != "Done" && task.DueDate <= through
            select new { task.Id, task.AssigneeId, task.DueDate, task.Version };
        var cursor = 0;
        while (true)
        {
            var batch = await sql.Where(task => task.Id > cursor).OrderBy(task => task.Id).Take(100).ToListAsync(cancellation);
            if (batch.Count == 0) break;
            foreach (var candidate in batch)
            {
                cursor = candidate.Id;
                var recipient = candidate.AssigneeId!.Value;
                var action = DeadlineAction(candidate.DueDate!.Value, now, hours);
                if (action is null) continue;
                var key = FormattableString.Invariant($"{cursor}:{recipient}:{candidate.DueDate:yyyy-MM-dd}:{action}");
                await using var transaction = await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellation);
                if (await database.Database.SqlQuery<int>($"SELECT id AS Value FROM task_activity WHERE reminder_key = {key}").AnyAsync(cancellation)) continue;
                if (!await (from task in database.Tasks
                    join project in projects.Readable(recipient) on task.ProjectId equals project.Id
                    where task.Id == candidate.Id && task.Status != "Done" && task.DueDate == candidate.DueDate &&
                        task.AssigneeId == recipient && task.Version == candidate.Version
                    select task.Id).AnyAsync(cancellation)) continue;
                var activity = new TaskActivity { TaskId = cursor, ActorId = recipient, Action = action,
                    CreatedAt = now };
                activity.Notifications.Add(new TaskNotification { RecipientId = recipient });
                database.Add(activity);
                try
                {
                    await database.SaveChangesAsync(cancellation);
                    await database.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE task_activity SET reminder_key = {key} WHERE id = {activity.Id}", cancellation);
                    await transaction.CommitAsync(cancellation);
                }
                catch (DbUpdateException error) when (error.InnerException is MySql.Data.MySqlClient.MySqlException { Number: 1062 or 1213 or 1205 }) { }
                catch (MySql.Data.MySqlClient.MySqlException error) when (error.Number is 1062 or 1213 or 1205) { }
                finally { database.ChangeTracker.Clear(); }
            }
        }
    }
}
