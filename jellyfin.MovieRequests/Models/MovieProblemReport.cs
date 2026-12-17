namespace Jellyfin.MovieRequests.Models;

public sealed class MovieProblemReport
{
    public Guid Id { get; set; }

    public Guid RequestId { get; set; }

    public string Title { get; set; } = string.Empty;

    public int? Year { get; set; }

    public string Details { get; set; } = string.Empty;

    public Guid UserId { get; set; }

    public string Username { get; set; } = string.Empty;

    public DateTimeOffset Created { get; set; }
}
