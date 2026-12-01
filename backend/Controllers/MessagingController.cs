using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeamTaskBoard.Api.Data;
using TeamTaskBoard.Api.Services;

namespace TeamTaskBoard.Api.Controllers;

public sealed record MessageInput([param: Required, StringLength(2000)] string Content);
public sealed record ConversationInput([param: StringLength(100)] string? Name, int? ProjectId, int? RecipientId);

[ApiController]
[Authorize]
[Route("api/messaging")]
public sealed class MessagingController(TaskBoardDbContext database, Messaging messaging, ProjectService projects) : ControllerBase
{
    private async Task<int?> Actor(CancellationToken ct) => messaging.Enabled
        ? (await projects.FindOwner(User.FindFirst("sub")!.Value, ct))?.Id : null;

    private Task<string?> Role(int user, int workspace, CancellationToken ct) => messaging.Active
        .Where(member => member.UserId == user && member.WorkspaceId == workspace)
        .Select(member => member.Role).SingleOrDefaultAsync(ct);

    [HttpGet("workspaces/{workspace:int}/members")]
    public async Task<IActionResult> Members(int workspace, CancellationToken ct)
    {
        if (await Actor(ct) is not int actor || await Role(actor, workspace, ct) is null) return NotFound();
        return Ok(await (from member in messaging.Active
            join user in database.Users on member.UserId equals user.Id
            where member.WorkspaceId == workspace && member.UserId != actor &&
                messaging.Active.Any(access => access.WorkspaceId == workspace && access.UserId == actor)
            orderby user.Name, user.Id
            select new { user.Id, user.Name }).ToListAsync(ct));
    }

    [HttpGet("workspaces/{workspace:int}/conversations")]
    public async Task<IActionResult> List(int workspace, CancellationToken ct)
    {
        if (await Actor(ct) is not int actor || await Role(actor, workspace, ct) is not { } role) return NotFound();
        var messages = database.Set<Message>();
        return Ok(new { role, items = await messaging.Visible(actor).Where(row => row.WorkspaceId == workspace)
            .OrderByDescending(row => messages.Where(message => message.ConversationId == row.Id).Max(message => (int?)message.Id))
            .ThenBy(row => row.Id).Take(200)
            .Select(row => new { row.Id, Name = row.FirstUserId == null ? row.Name :
                    database.Users.Where(user => user.Id == (row.FirstUserId == actor ? row.SecondUserId : row.FirstUserId))
                        .Select(user => user.Name).FirstOrDefault() ?? "Direct message", Direct = row.FirstUserId != null,
                Preview = messages.Where(message => message.ConversationId == row.Id)
                    .OrderByDescending(message => message.Id).Select(message => message.Content.Substring(0, Math.Min(message.Content.Length, 100))).FirstOrDefault(),
                Unread = messages.Count(message => message.ConversationId == row.Id && message.AuthorId != actor &&
                    message.Id > (database.Set<ConversationRead>().Where(read => read.ConversationId == row.Id && read.UserId == actor)
                        .Select(read => (int?)read.LastReadId).FirstOrDefault() ?? 0)) }).ToListAsync(ct) });
    }

    [HttpPost("workspaces/{workspace:int}/conversations")]
    public async Task<IActionResult> Create(int workspace, ConversationInput input, CancellationToken ct)
    {
        if (await Actor(ct) is not int actor) return NotFound();
        await using var tx = await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var role = await Role(actor, workspace, ct);
        if (role is null) return NotFound();
        if (!Messaging.CanPost(role)) return Forbid();
        var name = input.Name?.Trim();
        int? first = null, second = null;
        string key;
        if (input.RecipientId is int recipient)
        {
            if (recipient == actor || input.ProjectId != null || await Role(recipient, workspace, ct) is null) return NotFound();
            key = Messaging.DirectKey(actor, recipient);
            first = Math.Min(actor, recipient);
            second = Math.Max(actor, recipient);
            name = "Direct message";
        }
        else
        {
            if (role is not ("Owner" or "Admin")) return Forbid();
            if (string.IsNullOrWhiteSpace(name)) return BadRequest();
            if (input.ProjectId is int projectId && !await projects.Readable(actor)
                .AnyAsync(project => project.Id == projectId && project.WorkspaceId == workspace, ct)) return NotFound();
            key = input.ProjectId is int project ? $"project:{project}" : "channel:" + name.ToUpperInvariant();
        }
        var existing = await messaging.Visible(actor).SingleOrDefaultAsync(row => row.WorkspaceId == workspace && row.ScopeKey == key, ct);
        if (existing is not null) return Ok(new { existing.Id });
        var row = new Conversation { WorkspaceId = workspace, Name = name, ScopeKey = key,
            ProjectId = input.ProjectId, FirstUserId = first, SecondUserId = second };
        database.Add(row);
        try { await database.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException error) when (error.InnerException is MySql.Data.MySqlClient.MySqlException { Number: 1062 or 1213 or 1205 })
        { return Problem(statusCode: 409, title: "Conversation changed. Refresh and retry."); }
        return StatusCode(201, new { row.Id });
    }

    [HttpGet("conversations/{id:int}/messages")]
    public async Task<IActionResult> History(int id, int? before, [FromQuery, StringLength(120)] string? search, CancellationToken ct)
    {
        if (await Actor(ct) is not int actor) return NotFound();
        var visible = messaging.Visible(actor).Where(row => row.Id == id);
        var conversation = await visible.SingleOrDefaultAsync(ct);
        if (conversation is null) return NotFound();
        var canPost = Messaging.CanPost(await Role(actor, conversation.WorkspaceId, ct));
        var rows = await (from message in database.Set<Message>()
            join channel in visible on message.ConversationId equals channel.Id
            join author in database.Users on message.AuthorId equals author.Id
            where (before == null || message.Id < before) && (search == null || message.Content.Contains(search))
            orderby message.Id descending
            select new { message.Id, message.Content, message.CreatedAt, message.UpdatedAt, Author = author.Name,
                Own = message.AuthorId == actor }).Take(31).ToListAsync(ct);
        return Ok(new { canPost, nextBefore = rows.Count > 30 ? (int?)rows[29].Id : null, items = rows.Take(30).Reverse() });
    }

    [HttpPost("conversations/{id:int}/messages")]
    public Task<IActionResult> Send(int id, MessageInput input, CancellationToken ct) => Change(id, null, input.Content, ct);
    [HttpPut("conversations/{id:int}/messages/{messageId:int}")]
    public Task<IActionResult> Edit(int id, int messageId, MessageInput input, CancellationToken ct) => Change(id, messageId, input.Content, ct);
    [HttpDelete("conversations/{id:int}/messages/{messageId:int}")]
    public Task<IActionResult> Delete(int id, int messageId, CancellationToken ct) => Change(id, messageId, null, ct);

    private async Task<IActionResult> Change(int id, int? messageId, string? content, CancellationToken ct)
    {
        if (await Actor(ct) is not int actor) return NotFound();
        await using var tx = await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var conversation = await messaging.Visible(actor).SingleOrDefaultAsync(row => row.Id == id, ct);
        if (conversation is null) return NotFound();
        if (!Messaging.CanPost(await Role(actor, conversation.WorkspaceId, ct))) return Forbid();
        if (messageId is null)
        {
            var recent = DateTime.UtcNow.AddMinutes(-1);
            if (await database.Set<Message>().CountAsync(row => row.AuthorId == actor && row.CreatedAt >= recent, ct) >= 30)
                return Problem(statusCode: 429, title: "Message rate limit reached. Try again in a minute.");
            database.Add(new Message { ConversationId = id, AuthorId = actor, Content = content!.Trim(), CreatedAt = DateTime.UtcNow });
        }
        else
        {
            var message = await database.Set<Message>().SingleOrDefaultAsync(row => row.Id == messageId && row.ConversationId == id && row.AuthorId == actor, ct);
            if (message is null) return NotFound();
            if (content is null) database.Remove(message);
            else { message.Content = content.Trim(); message.UpdatedAt = DateTime.UtcNow; }
        }
        await database.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return messageId is null ? StatusCode(201) : NoContent();
    }

    [HttpPut("conversations/{id:int}/read/{messageId:int}")]
    public async Task<IActionResult> Read(int id, int messageId, CancellationToken ct)
    {
        if (await Actor(ct) is not int actor) return NotFound();
        await using var tx = await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        if (!await messaging.Visible(actor).AnyAsync(row => row.Id == id, ct) ||
            !await database.Set<Message>().AnyAsync(row => row.Id == messageId && row.ConversationId == id, ct)) return NotFound();
        await database.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO conversation_reads (conversation_id, user_id, last_read_id) VALUES ({id}, {actor}, {messageId})
            ON DUPLICATE KEY UPDATE last_read_id = GREATEST(last_read_id, {messageId})
            """, ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
