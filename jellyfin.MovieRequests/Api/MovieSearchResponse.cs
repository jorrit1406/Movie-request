namespace Jellyfin.MovieRequests.Api;

/// <summary>Movies found in Jellyfin and external suggestions for a movie search.</summary>
public sealed record MovieSearchResponse(
    IReadOnlyList<ExistingLibraryMovieResponse> LibraryMovies,
    IReadOnlyList<MovieSearchResultResponse> Suggestions);

/// <summary>A movie already available in the Jellyfin library.</summary>
public sealed record ExistingLibraryMovieResponse(string Title, int? Year);
