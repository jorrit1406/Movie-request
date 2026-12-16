using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Jellyfin.Plugin.RequestMovies.Models;
using MediaBrowser.Common.Configuration;

namespace Jellyfin.Plugin.RequestMovies.Services;

public sealed class TextRequestStore
{
    private readonly object _sync = new();
    private readonly string _filePath;
    private readonly List<StoredTextRequest> _requests;

    public TextRequestStore(IApplicationPaths applicationPaths)
    {
        Directory.CreateDirectory(applicationPaths.DataPath);
        _filePath = Path.Combine(applicationPaths.DataPath, "request-movies-text-requests.json");
        _requests = File.Exists(_filePath)
            ? JsonSerializer.Deserialize<List<StoredTextRequest>>(File.ReadAllText(_filePath))
                ?? throw new InvalidDataException("The text request list could not be read.")
            : new List<StoredTextRequest>();

        foreach (var request in _requests)
        {
            request.Category = TextRequestCategories.IsValid(request.Category)
                ? request.Category.ToLowerInvariant()
                : TextRequestCategories.Movie;
        }
    }

    public IReadOnlyList<TextRequestDto> GetAll(Guid userId, string username)
    {
        lock (_sync)
        {
            var updatedLegacyOwners = false;
            foreach (var request in _requests)
            {
                if (request.RequestedByUserId is null
                    && !string.IsNullOrWhiteSpace(username)
                    && string.Equals(request.RequestedBy, username, StringComparison.OrdinalIgnoreCase))
                {
                    request.RequestedByUserId = userId;
                    updatedLegacyOwners = true;
                }
            }

            if (updatedLegacyOwners)
            {
                Save(_requests);
            }

            return _requests
                .OrderByDescending(request => EffectiveVoteCount(request, userId, username))
                .ThenByDescending(request => request.CreatedAtUtc)
                .Select(request => ToDto(request, userId, username))
                .ToArray();
        }
    }

    public IReadOnlyList<TextRequestDto> Search(string query, Guid userId, string username)
    {
        var normalizedQuery = NormalizeTitle(query);
        if (normalizedQuery.Length == 0)
        {
            return Array.Empty<TextRequestDto>();
        }

        lock (_sync)
        {
            return _requests
                .Where(request => NormalizeTitle(request.Title).Contains(normalizedQuery, StringComparison.OrdinalIgnoreCase))
                .OrderBy(request => request.IsDone)
                .ThenByDescending(request => EffectiveVoteCount(request, userId, username))
                .ThenByDescending(request => request.CreatedAtUtc)
                .Take(50)
                .Select(request => ToDto(request, userId, username))
                .ToArray();
        }
    }

    public TextRequestOperationResult Submit(
        string title,
        string notes,
        string requestedBy,
        Guid requestedByUserId,
        string category,
        string? imdbId = null)
    {
        lock (_sync)
        {
            var duplicate = _requests.FirstOrDefault(request => IsDuplicate(request, title, category, imdbId));
            if (duplicate is not null)
            {
                if (duplicate.IsDone)
                {
                    return new TextRequestOperationResult(TextRequestOperationStatus.AlreadyCompleted, ToDto(duplicate, requestedByUserId, requestedBy));
                }

                if (IsRequester(duplicate, requestedByUserId, requestedBy))
                {
                    return new TextRequestOperationResult(TextRequestOperationStatus.OwnRequest, ToDto(duplicate, requestedByUserId, requestedBy));
                }

                if (duplicate.VoterIds.Contains(requestedByUserId))
                {
                    return new TextRequestOperationResult(TextRequestOperationStatus.AlreadyVoted, ToDto(duplicate, requestedByUserId, requestedBy));
                }

                var updatedRequests = _requests.Select(item => item.Id != duplicate.Id
                    ? item
                    : CopyWithVoteState(item, requestedByUserId, true)).ToList();
                Save(updatedRequests);
                duplicate.VoterIds = updatedRequests.First(item => item.Id == duplicate.Id).VoterIds;
                return new TextRequestOperationResult(TextRequestOperationStatus.VoteAdded, ToDto(duplicate, requestedByUserId, requestedBy));
            }

            var request = new StoredTextRequest
            {
                Id = Guid.NewGuid(),
                Title = title,
                Category = category,
                Notes = notes,
                RequestedBy = requestedBy,
                RequestedByUserId = requestedByUserId,
                CreatedAtUtc = DateTime.UtcNow,
                ImdbId = imdbId
            };
            var updated = _requests.Append(request).ToList();
            Save(updated);
            _requests.Add(request);
            return new TextRequestOperationResult(TextRequestOperationStatus.Created, ToDto(request, requestedByUserId, requestedBy));
        }
    }

    public TextRequestOperationResult ToggleVote(Guid id, Guid userId, string username)
    {
        lock (_sync)
        {
            var request = _requests.FirstOrDefault(item => item.Id == id);
            if (request is null)
            {
                return new TextRequestOperationResult(TextRequestOperationStatus.NotFound, null);
            }

            if (IsRequester(request, userId, username))
            {
                return new TextRequestOperationResult(TextRequestOperationStatus.OwnRequest, ToDto(request, userId, username));
            }

            if (request.IsDone)
            {
                return new TextRequestOperationResult(TextRequestOperationStatus.AlreadyCompleted, ToDto(request, userId, username));
            }

            var addVote = !request.VoterIds.Contains(userId);
            var updated = _requests.Select(item => item.Id != id
                ? item
                : CopyWithVoteState(item, userId, addVote)).ToList();
            Save(updated);
            request.VoterIds = updated.First(item => item.Id == id).VoterIds;
            return new TextRequestOperationResult(
                addVote ? TextRequestOperationStatus.VoteAdded : TextRequestOperationStatus.VoteRemoved,
                ToDto(request, userId, username));
        }
    }

    public bool Delete(Guid id)
    {
        lock (_sync)
        {
            var index = _requests.FindIndex(request => request.Id == id);
            if (index < 0)
            {
                return false;
            }

            var updated = _requests.Where(request => request.Id != id).ToList();
            Save(updated);
            _requests.RemoveAt(index);
            return true;
        }
    }

    public bool MarkDone(Guid id)
    {
        lock (_sync)
        {
            var request = _requests.FirstOrDefault(item => item.Id == id);
            if (request is null)
            {
                return false;
            }

            if (request.IsDone)
            {
                return true;
            }

            var updated = _requests.Select(item => item.Id != id
                ? item
                : CopyAsDone(item)).ToList();
            Save(updated);
            request.IsDone = true;
            return true;
        }
    }

    public IReadOnlyList<string> GetPendingImdbIds()
    {
        lock (_sync)
        {
            return _requests
                .Where(request => !request.IsDone && !string.IsNullOrEmpty(request.ImdbId))
                .Select(request => request.ImdbId!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
    }

    public int MarkDoneByImdbIds(IReadOnlyCollection<string> imdbIds)
    {
        var matchingIds = new HashSet<string>(imdbIds, StringComparer.OrdinalIgnoreCase);
        if (matchingIds.Count == 0)
        {
            return 0;
        }

        lock (_sync)
        {
            var matchingRequests = _requests
                .Where(request => !request.IsDone && request.ImdbId is not null && matchingIds.Contains(request.ImdbId))
                .ToArray();
            if (matchingRequests.Length == 0)
            {
                return 0;
            }

            var updated = _requests
                .Select(request => matchingRequests.Contains(request) ? CopyAsDone(request) : request)
                .ToList();
            Save(updated);
            foreach (var request in matchingRequests)
            {
                request.IsDone = true;
            }

            return matchingRequests.Length;
        }
    }

    private static bool IsDuplicate(StoredTextRequest request, string title, string category, string? imdbId)
    {
        if (!string.Equals(request.Category, category, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return (!string.IsNullOrEmpty(imdbId)
                && string.Equals(request.ImdbId, imdbId, StringComparison.OrdinalIgnoreCase))
            || string.Equals(NormalizeTitle(request.Title), NormalizeTitle(title), StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeTitle(string title)
        => string.Join(" ", title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static bool IsRequester(StoredTextRequest request, Guid userId, string username)
    {
        if (request.RequestedByUserId is Guid requestedByUserId)
        {
            return requestedByUserId == userId;
        }

        return !string.IsNullOrWhiteSpace(username)
            && string.Equals(request.RequestedBy, username, StringComparison.OrdinalIgnoreCase);
    }

    private static int EffectiveVoteCount(StoredTextRequest request, Guid userId, string username)
    {
        var voteCount = request.VoterIds.Count;
        var requesterVoteExists = request.RequestedByUserId is Guid requesterUserId
            ? request.VoterIds.Contains(requesterUserId)
            : IsRequester(request, userId, username) && request.VoterIds.Contains(userId);
        return requesterVoteExists ? voteCount - 1 : voteCount;
    }

    private static StoredTextRequest CopyWithVoteState(StoredTextRequest request, Guid userId, bool hasVote)
    {
        var voterIds = new List<Guid>(request.VoterIds);
        voterIds.RemoveAll(voterId => voterId == userId);
        if (hasVote)
        {
            voterIds.Add(userId);
        }

        return new StoredTextRequest
        {
            Id = request.Id,
            Title = request.Title,
            Category = request.Category,
            Notes = request.Notes,
            RequestedBy = request.RequestedBy,
            RequestedByUserId = request.RequestedByUserId,
            CreatedAtUtc = request.CreatedAtUtc,
            VoterIds = voterIds,
            IsDone = request.IsDone,
            ImdbId = request.ImdbId
        };
    }

    private static StoredTextRequest CopyAsDone(StoredTextRequest request)
    {
        return new StoredTextRequest
        {
            Id = request.Id,
            Title = request.Title,
            Category = request.Category,
            Notes = request.Notes,
            RequestedBy = request.RequestedBy,
            RequestedByUserId = request.RequestedByUserId,
            CreatedAtUtc = request.CreatedAtUtc,
            VoterIds = request.VoterIds,
            IsDone = true,
            ImdbId = request.ImdbId
        };
    }

    private static TextRequestDto ToDto(StoredTextRequest request, Guid userId, string username)
    {
        var isRequester = IsRequester(request, userId, username);

        return new TextRequestDto
        {
            Id = request.Id,
            Title = request.Title,
            Category = request.Category,
            Notes = request.Notes,
            RequestedBy = request.RequestedBy,
            CreatedAtUtc = request.CreatedAtUtc,
            VoteCount = EffectiveVoteCount(request, userId, username),
            HasVoted = !isRequester && request.VoterIds.Contains(userId),
            CanVote = !isRequester && !request.IsDone,
            IsDone = request.IsDone,
            ImdbId = request.ImdbId
        };
    }

    private void Save(IReadOnlyCollection<StoredTextRequest> requests)
    {
        var temporaryPath = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(requests));
        File.Move(temporaryPath, _filePath, true);
    }

    private sealed class StoredTextRequest
    {
        [JsonPropertyName("id")]
        public Guid Id { get; set; }

        [JsonPropertyName("title")]
        public string Title { get; set; } = string.Empty;

        [JsonPropertyName("category")]
        public string Category { get; set; } = TextRequestCategories.Movie;

        [JsonPropertyName("notes")]
        public string Notes { get; set; } = string.Empty;

        [JsonPropertyName("requestedBy")]
        public string RequestedBy { get; set; } = string.Empty;

        [JsonPropertyName("requestedByUserId")]
        public Guid? RequestedByUserId { get; set; }

        [JsonPropertyName("createdAtUtc")]
        public DateTime CreatedAtUtc { get; set; }

        [JsonPropertyName("voterIds")]
        public List<Guid> VoterIds { get; set; } = new();

        [JsonPropertyName("isDone")]
        public bool IsDone { get; set; }

        [JsonPropertyName("imdbId")]
        public string? ImdbId { get; set; }
    }
}

public enum TextRequestOperationStatus
{
    Created,
    VoteAdded,
    AlreadyVoted,
    VoteRemoved,
    OwnRequest,
    AlreadyCompleted,
    NotFound
}

public sealed record TextRequestOperationResult(TextRequestOperationStatus Status, TextRequestDto? Request);
