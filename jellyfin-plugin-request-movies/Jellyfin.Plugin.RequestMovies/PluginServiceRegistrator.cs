using Jellyfin.Plugin.RequestMovies.Library;
using Jellyfin.Plugin.RequestMovies.Seerr;
using Jellyfin.Plugin.RequestMovies.Services;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.RequestMovies;

/// <summary>Registers plugin services with dependency injection.</summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<IStartupFilter, RequestMoviesWebStartupFilter>();
        serviceCollection.AddHttpClient("RequestMovies.Seerr");
        serviceCollection.AddHttpClient("RequestMovies.Tmdb");
        serviceCollection.AddHttpClient("RequestMovies.Imdb");
        serviceCollection.AddSingleton<SeerrClient>();
        serviceCollection.AddSingleton<JellyfinLibraryService>();
        serviceCollection.AddSingleton<UserMapper>();
        serviceCollection.AddSingleton<MediaService>();
        serviceCollection.AddSingleton<AvailabilityService>();
        serviceCollection.AddSingleton<RateLimiter>();
        serviceCollection.AddSingleton<TextRequestStore>();
        serviceCollection.AddSingleton<TextRequestAvailabilityService>();
        serviceCollection.AddSingleton<ImdbSeriesCatalog>();
    }
}
