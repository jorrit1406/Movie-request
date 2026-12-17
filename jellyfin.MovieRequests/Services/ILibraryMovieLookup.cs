namespace Jellyfin.MovieRequests.Services;

public sealed record ExistingLibraryMovie(string Title, int? Year);

public interface ILibraryMovieLookup
{
    IReadOnlyList<ExistingLibraryMovie> SearchMovies(string query, CancellationToken cancellationToken);

    ExistingLibraryMovie? FindMovie(string title, int? year, CancellationToken cancellationToken);
}
