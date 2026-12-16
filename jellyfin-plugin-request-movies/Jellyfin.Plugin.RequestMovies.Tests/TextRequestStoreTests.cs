using System;
using System.IO;
using System.Reflection;
using Jellyfin.Plugin.RequestMovies.Models;
using Jellyfin.Plugin.RequestMovies.Services;
using MediaBrowser.Common.Configuration;
using Xunit;

namespace Jellyfin.Plugin.RequestMovies.Tests;

public class TextRequestStoreTests
{
    [Fact]
    public void ReadsTextRequestsSavedBeforeVotingWasAdded()
    {
        var dataPath = Path.Combine(Path.GetTempPath(), "RequestMoviesTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataPath);
        try
        {
            var id = Guid.NewGuid();
            var json = $"[{{\"id\":\"{id}\",\"title\":\"Saved title\",\"notes\":\"Saved note\",\"requestedBy\":\"User\",\"createdAtUtc\":\"2026-11-04T00:00:00Z\"}}]";
            File.WriteAllText(Path.Combine(dataPath, "request-movies-text-requests.json"), json);

            var store = new TextRequestStore(CreateApplicationPaths(dataPath));
            var userId = Guid.NewGuid();
            var request = Assert.Single(store.GetAll(userId, "User"));

            Assert.Equal(id, request.Id);
            Assert.Equal("Saved title", request.Title);
            Assert.Equal(TextRequestCategories.Movie, request.Category);
            Assert.Equal(0, request.VoteCount);
            Assert.False(request.HasVoted);
            Assert.False(request.CanVote);
            Assert.False(request.IsDone);
            Assert.Equal(
                TextRequestOperationStatus.OwnRequest,
                store.ToggleVote(id, userId, "User").Status);
        }
        finally
        {
            Directory.Delete(dataPath, true);
        }
    }

    [Fact]
    public void MarkingRequestDonePersistsAndKeepsItInTheList()
    {
        var dataPath = Path.Combine(Path.GetTempPath(), "RequestMoviesTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataPath);
        try
        {
            var store = new TextRequestStore(CreateApplicationPaths(dataPath));
            var requesterId = Guid.NewGuid();
            var request = AddRequest(store, "Finished title", "Owner", requesterId);
            var voterId = Guid.NewGuid();
            Assert.Equal(TextRequestOperationStatus.VoteAdded, store.ToggleVote(request.Id, voterId, "Voter").Status);

            Assert.True(store.MarkDone(request.Id));
            Assert.True(store.MarkDone(request.Id));
            Assert.False(store.MarkDone(Guid.NewGuid()));

            var reloaded = new TextRequestStore(CreateApplicationPaths(dataPath));
            var savedRequest = Assert.Single(reloaded.GetAll(voterId, "Voter"));
            Assert.Equal(request.Id, savedRequest.Id);
            Assert.Equal(1, savedRequest.VoteCount);
            Assert.True(savedRequest.HasVoted);
            Assert.True(savedRequest.IsDone);
        }
        finally
        {
            Directory.Delete(dataPath, true);
        }
    }

    [Fact]
    public void MatchingImdbIdsAutomaticallyMarkRequestsDoneAndPreserveVotes()
    {
        var dataPath = Path.Combine(Path.GetTempPath(), "RequestMoviesTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataPath);
        try
        {
            var requester = Guid.NewGuid();
            var voter = Guid.NewGuid();
            var store = new TextRequestStore(CreateApplicationPaths(dataPath));
            var matching = AddRequest(store, "Matched title", "Owner", requester, imdbId: "tt1234567");
            var notMatching = AddRequest(store, "Other title", "Owner", requester, imdbId: "tt7654321");
            Assert.Equal(TextRequestOperationStatus.VoteAdded, store.ToggleVote(matching.Id, voter, "Voter").Status);

            Assert.Equal(new[] { "tt1234567", "tt7654321" }, store.GetPendingImdbIds());
            Assert.Equal(1, store.MarkDoneByImdbIds(new[] { "TT1234567" }));
            Assert.Equal(0, store.MarkDoneByImdbIds(new[] { "tt1234567" }));

            var reloaded = new TextRequestStore(CreateApplicationPaths(dataPath));
            var requests = reloaded.GetAll(voter, "Voter");
            Assert.True(Assert.Single(requests, request => request.Id == matching.Id).IsDone);
            Assert.Equal(1, Assert.Single(requests, request => request.Id == matching.Id).VoteCount);
            Assert.False(Assert.Single(requests, request => request.Id == notMatching.Id).IsDone);
        }
        finally
        {
            Directory.Delete(dataPath, true);
        }
    }

    [Fact]
    public void VotesAreUniqueToggleablePersistentAndSortTheList()
    {
        var dataPath = Path.Combine(Path.GetTempPath(), "RequestMoviesTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataPath);
        try
        {
            var requesterOne = Guid.NewGuid();
            var requesterTwo = Guid.NewGuid();
            var userOne = Guid.NewGuid();
            var userTwo = Guid.NewGuid();
            var store = new TextRequestStore(CreateApplicationPaths(dataPath));
            var first = AddRequest(store, "First title", "Owner one", requesterOne);
            var second = AddRequest(store, "Second title", "Owner two", requesterTwo);

            Assert.Equal(TextRequestOperationStatus.VoteAdded, store.ToggleVote(first.Id, userOne, "User one").Status);
            Assert.Equal(TextRequestOperationStatus.VoteRemoved, store.ToggleVote(first.Id, userOne, "User one").Status);
            Assert.Equal(TextRequestOperationStatus.VoteAdded, store.ToggleVote(first.Id, userOne, "User one").Status);
            Assert.Equal(TextRequestOperationStatus.VoteAdded, store.ToggleVote(first.Id, userTwo, "User two").Status);
            Assert.Equal(TextRequestOperationStatus.VoteAdded, store.ToggleVote(second.Id, userOne, "User one").Status);

            var restartedStore = new TextRequestStore(CreateApplicationPaths(dataPath));
            var requests = restartedStore.GetAll(userOne, "User one");

            Assert.Equal("First title", requests[0].Title);
            Assert.Equal(2, requests[0].VoteCount);
            Assert.True(requests[0].HasVoted);
            Assert.Equal("Second title", requests[1].Title);
            Assert.Equal(1, requests[1].VoteCount);
            Assert.True(requests[1].HasVoted);
            Assert.False(restartedStore.GetAll(userTwo, "User two")[1].HasVoted);
        }
        finally
        {
            Directory.Delete(dataPath, true);
        }
    }

    [Fact]
    public void DuplicateRequestsAddOneVoteAndRemainSeparateAcrossCategories()
    {
        var dataPath = Path.Combine(Path.GetTempPath(), "RequestMoviesTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataPath);
        try
        {
            var store = new TextRequestStore(CreateApplicationPaths(dataPath));
            var ownerId = Guid.NewGuid();
            var voterId = Guid.NewGuid();
            var bookRequesterId = Guid.NewGuid();
            var original = AddRequest(store, "A Film", "Owner", ownerId, TextRequestCategories.Movie);

            var duplicate = store.Submit(" A   Film ", string.Empty, "Voter", voterId, TextRequestCategories.Movie);
            var repeated = store.Submit("A Film", string.Empty, "Voter", voterId, TextRequestCategories.Movie);
            var book = store.Submit("A Film", string.Empty, "Book requester", bookRequesterId, TextRequestCategories.Book);

            Assert.Equal(TextRequestOperationStatus.VoteAdded, duplicate.Status);
            Assert.Equal(original.Id, duplicate.Request?.Id);
            Assert.Equal(TextRequestOperationStatus.AlreadyVoted, repeated.Status);
            Assert.Equal(TextRequestOperationStatus.Created, book.Status);

            var requests = store.GetAll(voterId, "Voter");
            Assert.Equal(2, requests.Count);
            var movie = Assert.Single(requests, request => request.Category == TextRequestCategories.Movie);
            Assert.Equal(1, movie.VoteCount);
            Assert.True(movie.HasVoted);
            var bookRequest = Assert.Single(requests, request => request.Category == TextRequestCategories.Book);
            Assert.Equal(0, bookRequest.VoteCount);
            Assert.False(bookRequest.HasVoted);
        }
        finally
        {
            Directory.Delete(dataPath, true);
        }
    }

    [Fact]
    public void SearchFindsPartialTitleMatchesAndReturnsVotingState()
    {
        var dataPath = Path.Combine(Path.GetTempPath(), "RequestMoviesTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataPath);
        try
        {
            var store = new TextRequestStore(CreateApplicationPaths(dataPath));
            var ownerId = Guid.NewGuid();
            var voterId = Guid.NewGuid();
            var activeRequest = AddRequest(store, "The Example Movie", "Owner", ownerId);
            var completedRequest = AddRequest(store, "Example Audiobook", "Another owner", Guid.NewGuid(), TextRequestCategories.Audiobook);
            AddRequest(store, "Unrelated title", "Owner", Guid.NewGuid());
            Assert.Equal(TextRequestOperationStatus.VoteAdded, store.ToggleVote(activeRequest.Id, voterId, "Voter").Status);
            Assert.True(store.MarkDone(completedRequest.Id));

            var matches = store.Search("  EXAMPLE  ", voterId, "Voter");

            Assert.Equal(2, matches.Count);
            Assert.Equal(activeRequest.Id, matches[0].Id);
            Assert.True(matches[0].HasVoted);
            Assert.True(matches[0].CanVote);
            Assert.Equal(completedRequest.Id, matches[1].Id);
            Assert.True(matches[1].IsDone);
            Assert.False(matches[1].CanVote);
            Assert.Empty(store.Search("no match", voterId, "Voter"));
        }
        finally
        {
            Directory.Delete(dataPath, true);
        }
    }

    [Fact]
    public void RequesterCannotVoteForTheirOwnRequest()
    {
        var dataPath = Path.Combine(Path.GetTempPath(), "RequestMoviesTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataPath);
        try
        {
            var requesterId = Guid.NewGuid();
            var store = new TextRequestStore(CreateApplicationPaths(dataPath));
            var request = AddRequest(store, "My request", "Owner", requesterId);

            var vote = store.ToggleVote(request.Id, requesterId, "Owner");

            Assert.Equal(TextRequestOperationStatus.OwnRequest, vote.Status);
            Assert.Equal(0, Assert.Single(store.GetAll(requesterId, "Owner")).VoteCount);
        }
        finally
        {
            Directory.Delete(dataPath, true);
        }
    }

    private static TextRequestDto AddRequest(
        TextRequestStore store,
        string title,
        string username,
        Guid userId,
        string category = TextRequestCategories.Movie,
        string? imdbId = null)
    {
        var result = store.Submit(title, string.Empty, username, userId, category, imdbId);
        Assert.Equal(TextRequestOperationStatus.Created, result.Status);
        return Assert.IsType<TextRequestDto>(result.Request);
    }

    private static IApplicationPaths CreateApplicationPaths(string dataPath)
    {
        var paths = DispatchProxy.Create<IApplicationPaths, ApplicationPathsProxy>();
        ((ApplicationPathsProxy)(object)paths).ConfiguredDataPath = dataPath;
        return paths;
    }

    public class ApplicationPathsProxy : DispatchProxy
    {
        public string ConfiguredDataPath { get; set; } = string.Empty;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == "get_DataPath")
            {
                return ConfiguredDataPath;
            }

            throw new NotSupportedException($"Unexpected application paths member: {targetMethod?.Name}");
        }
    }
}
