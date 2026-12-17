using System.ComponentModel.DataAnnotations;

namespace Jellyfin.MovieRequests.Api;

/// <summary>Details submitted when reporting a problem with a movie request.</summary>
public sealed record CreateMovieProblemReportRequest
{
    /// <summary>Description of the problem.</summary>
    [Required, StringLength(1000, MinimumLength = 1)]
    public required string Details { get; init; }
}
