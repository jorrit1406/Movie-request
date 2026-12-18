using Jellyfin.MovieRequests.Models;

namespace Jellyfin.MovieRequests.Services;

public interface IRequestService
{
    IReadOnlyList<MovieRequest> GetAll(Guid? currentUserId = null);

    MovieRequest? GetById(Guid requestId);

    void Add(MovieRequest request);

    bool HasRequestForTmDbId(int tmDbId);

    IReadOnlyList<MovieProblemReport> GetOpenProblemReports();

    void AddProblemReport(MovieProblemReport report);

    bool ResolveProblemReport(Guid reportId);

    bool SetVote(Guid requestId, Guid userId, string username, bool isDislike);

    bool RemoveVote(Guid requestId, Guid userId);

    bool SetCompleted(Guid requestId, bool isCompleted);

    bool Delete(Guid requestId);
}
