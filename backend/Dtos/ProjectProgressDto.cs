namespace TeamTaskBoard.Api.Dtos;

public sealed record ProjectProgressDto(int Id, string Name, int TotalTasks, int CompletedTasks);
