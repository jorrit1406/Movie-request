using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;

namespace Jellyfin.MovieRequests.Services;

public sealed class LibraryMovieLookup : ILibraryMovieLookup
{
    private const int SearchResultLimit = 20;
    private readonly ILibraryManager _libraryManager;

    public LibraryMovieLookup(ILibraryManager libraryManager)
    {
        _libraryManager = libraryManager;
    }

    public IReadOnlyList<ExistingLibraryMovie> SearchMovies(
        string query,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        cancellationToken.ThrowIfCancellationRequested();

        var movies = _libraryManager.GetItemList(new InternalItemsQuery
        {
            SearchTerm = query,
            IncludeItemTypes = [BaseItemKind.Movie],
            Recursive = true,
            Limit = SearchResultLimit
        });

        cancellationToken.ThrowIfCancellationRequested();
        return movies
            .Select(item => new ExistingLibraryMovie(item.Name, item.ProductionYear))
            .ToArray();
    }

    public ExistingLibraryMovie? FindMovie(
        string title,
        int? year,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        cancellationToken.ThrowIfCancellationRequested();

        var movies = _libraryManager.GetItemList(new InternalItemsQuery
        {
            SearchTerm = title,
            IncludeItemTypes = [BaseItemKind.Movie],
            Recursive = true
        });

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var item in movies)
        {
            if (!MovieTitleMatcher.AreEquivalent(item.Name, title))
            {
                continue;
            }

            var itemYear = item.ProductionYear;
            if (year.HasValue && itemYear.HasValue && year.Value != itemYear.Value)
            {
                continue;
            }

            return new ExistingLibraryMovie(item.Name, itemYear);
        }

        return null;
    }
}
