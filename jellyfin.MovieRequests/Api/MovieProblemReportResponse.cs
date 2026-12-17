namespace Jellyfin.MovieRequests.Api;

/// <summary>A reported problem associated with a movie request.</summary>
public sealed record MovieProblemReportResponse(
    Guid Id,
    Guid RequestId,
    string Title,
    int? Year,
    string Details,
    string ReportedBy,
    DateTimeOffset Created);
