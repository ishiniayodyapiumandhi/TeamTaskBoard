using MySql.Data.MySqlClient;

namespace TeamTaskBoard.Api.Data;

public static class SchemaPrerequisites
{
    public static async Task Verify(IConfiguration settings)
    {
        var value = settings.GetConnectionString("TaskBoard");
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException("Set ConnectionStrings__TaskBoard before starting TeamFlow.");

        MySqlConnectionStringBuilder connection;
        try { connection = new MySqlConnectionStringBuilder(value); }
        catch (ArgumentException) { throw new InvalidOperationException("ConnectionStrings__TaskBoard is invalid."); }
        if (string.IsNullOrWhiteSpace(connection.Database))
            throw new InvalidOperationException("ConnectionStrings__TaskBoard must specify an application database.");

        await using var database = new MySqlConnection(connection.ConnectionString);
        try
        {
            await database.OpenAsync();
            await Check("SELECT id FROM users LIMIT 0", "baseline users table");
            await Check("SELECT workspace_id FROM projects LIMIT 0", "0001 workspace foundation");
            await Check("SELECT archived_at FROM workspaces LIMIT 0", "0001 workspace foundation");
            await Check("SELECT revoked_at FROM workspace_members LIMIT 0", "0001 workspace foundation");
            await Check("SELECT version FROM tasks LIMIT 0", "0003 task versions");
            if (settings.GetValue<bool>("Collaboration:InvitationsEnabled"))
                await Check("SELECT token_hash FROM workspace_invitations LIMIT 0", "0002 workspace invitations");
            if (settings.GetValue<bool>("Comments:MySqlEnabled"))
                await Check("SELECT id FROM task_comments LIMIT 0", "0004 MySQL comments");
            var communication = settings.GetValue<bool>("Communication:Enabled");
            if (communication)
            {
                await Check("SELECT id FROM task_activity LIMIT 0", "0005 communication");
                await Check("SELECT id FROM task_notifications LIMIT 0", "0005 communication");
            }
            if (settings.GetValue<bool>("Communication:RemindersEnabled"))
            {
                if (!communication)
                    throw new InvalidOperationException("Deadline reminders require Communication__Enabled=true.");
                await Check("SELECT reminder_key FROM task_activity LIMIT 0", "0007 deadline reminders");
                await using var unique = new MySqlCommand(
                    "SELECT COUNT(*) FROM information_schema.statistics WHERE table_schema = DATABASE() " +
                    "AND table_name = 'task_activity' AND index_name = 'ux_activity_reminder' AND non_unique = 0", database);
                if (Convert.ToInt32(await unique.ExecuteScalarAsync()) != 1)
                    throw new InvalidOperationException("Deadline reminders require the unique reminder index from migration 0007.");
            }
        }
        catch (MySqlException error)
        {
            throw new InvalidOperationException($"TeamFlow database preflight failed (MySQL error {error.Number}). Check connectivity and database privileges.");
        }

        async Task Check(string sql, string prerequisite)
        {
            await using var command = new MySqlCommand(sql, database);
            try { await command.ExecuteScalarAsync(); }
            catch (MySqlException error) when (error.Number is 1054 or 1146)
            {
                throw new InvalidOperationException($"TeamFlow database schema is missing {prerequisite}. Review docs/database-migrations.md.");
            }
        }
    }
}
