using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.RequestMovies.Services;

public enum MediaState
{
    None,
    Pending,
    Approved,
    Processing,
    Partial,
    ImportPending,
    Available,
    Failed,
    Declined
}

/// <summary>
/// Pure status-resolution logic with no Jellyfin dependency.
/// Rule: "Available" only when the media is actually present in Jellyfin.
/// Assumed Seerr codes: MediaStatus 2=pending, 3=processing, 4=partial, 5=available;
/// MediaRequestStatus 1=pending, 2=approved, 3=declined, 4=failed, 5=completed (to be validated in Spike 1).
/// </summary>
public static class MediaStateResolver
{
    public static string Key(MediaState state) => state switch
    {
        MediaState.None => "none",
        MediaState.Pending => "pending",
        MediaState.Approved => "approved",
        MediaState.Processing => "processing",
        MediaState.Partial => "partial",
        MediaState.ImportPending => "importPending",
        MediaState.Available => "available",
        MediaState.Failed => "failed",
        MediaState.Declined => "declined",
        _ => "none"
    };

    public static string Label(MediaState state) => state switch
    {
        MediaState.None => "Request",
        MediaState.Pending => "Awaiting approval",
        MediaState.Approved => "Request approved",
        MediaState.Processing => "Processing",
        MediaState.Partial => "Partially available",
        MediaState.ImportPending => "Imported, awaiting library scan",
        MediaState.Available => "Available",
        MediaState.Failed => "Processing failed",
        MediaState.Declined => "Request declined",
        _ => string.Empty
    };

    /// <summary>Requests can be created or retried in these states.</summary>
    public static bool CanRequest(MediaState state)
        => state is MediaState.None or MediaState.Failed or MediaState.Declined or MediaState.Partial;

    public static MediaState ResolveMovie(bool inJellyfin, int? seerrMediaStatus, int? latestRequestStatus)
    {
        if (inJellyfin)
        {
            return MediaState.Available;
        }

        switch (seerrMediaStatus)
        {
            case 4:
            case 5:
                // Seerr reports it as available, but Jellyfin has not indexed it yet.
                return MediaState.ImportPending;
            case 3:
                return MediaState.Processing;
            case 2:
                return latestRequestStatus == 2 ? MediaState.Approved : MediaState.Pending;
        }

        return latestRequestStatus switch
        {
            1 => MediaState.Pending,
            2 => MediaState.Approved,
            3 => MediaState.Declined,
            4 => MediaState.Failed,
            _ => MediaState.None
        };
    }

    public static MediaState ResolveSeason(int jellyfinEpisodes, int seerrEpisodeCount, int? seerrSeasonStatus)
    {
        if (jellyfinEpisodes > 0)
        {
            return seerrEpisodeCount <= 0 || jellyfinEpisodes >= seerrEpisodeCount
                ? MediaState.Available
                : MediaState.Partial;
        }

        return seerrSeasonStatus switch
        {
            4 or 5 => MediaState.ImportPending,
            3 => MediaState.Processing,
            2 => MediaState.Pending,
            _ => MediaState.None
        };
    }

    public static MediaState ResolveSeries(
        IReadOnlyCollection<MediaState> seasonStates, int? seerrMediaStatus, int? latestRequestStatus)
    {
        if (seasonStates.Count > 0)
        {
            if (seasonStates.All(s => s == MediaState.Available))
            {
                return MediaState.Available;
            }

            if (seasonStates.Any(s => s is MediaState.Available or MediaState.Partial))
            {
                return MediaState.Partial;
            }
        }

        return ResolveMovie(false, seerrMediaStatus, latestRequestStatus);
    }
}
