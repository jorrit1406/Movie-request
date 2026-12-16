using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.RequestMovies.Configuration;

/// <summary>Persisted plugin configuration. Only an administrator can read or write it.</summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Use only the text request list without calling Seerr or TMDB.</summary>
    public bool TextOnlyMode { get; set; }

    // --- Seerr ---
    public string SeerrUrl { get; set; } = string.Empty;

    public string SeerrApiKey { get; set; } = string.Empty;

    /// <summary>Automatically import a Jellyfin user into Seerr when they make their first request.</summary>
    public bool AutoImportUsers { get; set; } = true;

    // --- Permissions ---
    /// <summary>Globally suspend new requests.</summary>
    public bool RequestsSuspended { get; set; }

    /// <summary>Jellyfin user IDs without hyphens for users whose requests are disabled.</summary>
    public string[] DisabledUserIds { get; set; } = [];

    // --- Quality options (the profile and server are configured in Seerr; 0 uses Seerr's default) ---
    public string Label1080 { get; set; } = "1080p";

    public bool Enable4K { get; set; } = true;

    public string Label4K { get; set; } = "4K";

    public int ServerId1080 { get; set; }

    public int ProfileId1080 { get; set; }

    public int ServerId4K { get; set; }

    public int ProfileId4K { get; set; }

    // --- Performance ---
    public int SearchCacheSeconds { get; set; } = 60;

    public int StatusCacheSeconds { get; set; } = 15;

    public int SearchPerMinute { get; set; } = 30;

    public int RequestsPerMinute { get; set; } = 10;

    // --- Availability and library refresh ---
    public int SyncIntervalMinutes { get; set; } = 15;

    public int MinRefreshIntervalMinutes { get; set; } = 10;

    public int MaxRefreshAttempts { get; set; } = 3;

    public int MaxWaitHours { get; set; } = 6;

    /// <summary>Seerr webhook secret generated from the configuration page.</summary>
    public string WebhookSecret { get; set; } = string.Empty;
}
