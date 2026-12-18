using System.Globalization;
using Jellyfin.MovieRequests.Models;
using Microsoft.Data.Sqlite;

namespace Jellyfin.MovieRequests.Repositories;

public class RequestRepository
{
    private readonly string _connectionString;

    public RequestRepository(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            ForeignKeys = true
        }.ToString();

        InitializeDatabase();
    }

    public IReadOnlyList<MovieRequest> GetAll(Guid? currentUserId = null)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT r.Id, r.TMDbId, r.Title, r.Year, r.PosterUrl, r.RequestedBy, r.UserId, r.Username,
                   r.Created,
                   COUNT(CASE WHEN v.VoteType = 1 THEN 1 END) AS VoteCount,
                   COUNT(CASE WHEN v.VoteType = -1 THEN 1 END) AS DislikeCount,
                   r.IsCompleted,
                   EXISTS (
                       SELECT 1 FROM Votes AS ownVote
                       WHERE ownVote.RequestId = r.Id
                           AND ownVote.UserId = $currentUserId
                           AND ownVote.VoteType = 1
                   ) AS VotedByCurrentUser,
                   EXISTS (
                       SELECT 1 FROM Votes AS ownVote
                       WHERE ownVote.RequestId = r.Id
                           AND ownVote.UserId = $currentUserId
                           AND ownVote.VoteType = -1
                   ) AS DislikedByCurrentUser
            FROM Requests AS r
            LEFT JOIN Votes AS v ON v.RequestId = r.Id
            GROUP BY r.Id
            ORDER BY (VoteCount - DislikeCount) DESC, VoteCount DESC, r.Created DESC;
            """;
        command.Parameters.AddWithValue(
            "$currentUserId",
            currentUserId.HasValue ? currentUserId.Value.ToString("D") : DBNull.Value);

        using var reader = command.ExecuteReader();
        var requests = new List<MovieRequest>();
        while (reader.Read())
        {
            requests.Add(new MovieRequest
            {
                Id = Guid.Parse(reader.GetString(0)),
                TMDbId = reader.GetInt32(1),
                Title = reader.GetString(2),
                Year = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                PosterUrl = reader.IsDBNull(4) ? null : reader.GetString(4),
                RequestedBy = reader.GetString(5),
                UserId = reader.IsDBNull(6) ? null : Guid.Parse(reader.GetString(6)),
                Username = reader.IsDBNull(7) ? null : reader.GetString(7),
                Created = DateTimeOffset.Parse(reader.GetString(8), CultureInfo.InvariantCulture, DateTimeStyles.None),
                Votes = reader.GetInt32(9),
                Dislikes = reader.GetInt32(10),
                IsCompleted = reader.GetBoolean(11),
                VotedByCurrentUser = reader.GetBoolean(12),
                DislikedByCurrentUser = reader.GetBoolean(13)
            });
        }

        return requests;
    }

    public MovieRequest? GetById(Guid requestId)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT r.Id, r.TMDbId, r.Title, r.Year, r.PosterUrl, r.RequestedBy, r.UserId, r.Username,
                   r.Created,
                   COUNT(CASE WHEN v.VoteType = 1 THEN 1 END) AS VoteCount,
                   COUNT(CASE WHEN v.VoteType = -1 THEN 1 END) AS DislikeCount,
                   r.IsCompleted
            FROM Requests AS r
            LEFT JOIN Votes AS v ON v.RequestId = r.Id
            WHERE r.Id = $id
            GROUP BY r.Id;
            """;
        command.Parameters.AddWithValue("$id", requestId.ToString("D"));

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        return new MovieRequest
        {
            Id = Guid.Parse(reader.GetString(0)),
            TMDbId = reader.GetInt32(1),
            Title = reader.GetString(2),
            Year = reader.IsDBNull(3) ? null : reader.GetInt32(3),
            PosterUrl = reader.IsDBNull(4) ? null : reader.GetString(4),
            RequestedBy = reader.GetString(5),
            UserId = reader.IsDBNull(6) ? null : Guid.Parse(reader.GetString(6)),
            Username = reader.IsDBNull(7) ? null : reader.GetString(7),
            Created = DateTimeOffset.Parse(reader.GetString(8), CultureInfo.InvariantCulture, DateTimeStyles.None),
            Votes = reader.GetInt32(9),
            Dislikes = reader.GetInt32(10),
            IsCompleted = reader.GetBoolean(11)
        };
    }

    public void Add(MovieRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Requests (Id, TMDbId, Title, Year, PosterUrl, RequestedBy, UserId, Username, Created)
            VALUES ($id, $tmDbId, $title, $year, $posterUrl, $requestedBy, $userId, $username, $created);
            """;
        command.Parameters.AddWithValue("$id", request.Id.ToString("D"));
        command.Parameters.AddWithValue("$tmDbId", request.TMDbId);
        command.Parameters.AddWithValue("$title", request.Title);
        command.Parameters.AddWithValue("$year", request.Year.HasValue ? request.Year.Value : DBNull.Value);
        command.Parameters.AddWithValue("$posterUrl", request.PosterUrl is null ? DBNull.Value : request.PosterUrl);
        command.Parameters.AddWithValue("$requestedBy", request.RequestedBy);
        command.Parameters.AddWithValue("$userId", request.UserId.HasValue ? request.UserId.Value.ToString("D") : DBNull.Value);
        command.Parameters.AddWithValue("$username", request.Username is null ? DBNull.Value : request.Username);
        command.Parameters.AddWithValue("$created", request.Created.ToString("O", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();
    }

    public bool HasRequestForTmDbId(int tmDbId)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT EXISTS (SELECT 1 FROM Requests WHERE TMDbId = $tmDbId AND TMDbId > 0);";
        command.Parameters.AddWithValue("$tmDbId", tmDbId);
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) == 1;
    }

    public IReadOnlyList<MovieProblemReport> GetOpenProblemReports()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.Id, p.RequestId, r.Title, r.Year, p.Details, p.UserId, p.Username, p.Created
            FROM ProblemReports AS p
            INNER JOIN Requests AS r ON r.Id = p.RequestId
            WHERE p.IsResolved = 0
            ORDER BY p.Created DESC;
            """;

        using var reader = command.ExecuteReader();
        var reports = new List<MovieProblemReport>();
        while (reader.Read())
        {
            reports.Add(new MovieProblemReport
            {
                Id = Guid.Parse(reader.GetString(0)),
                RequestId = Guid.Parse(reader.GetString(1)),
                Title = reader.GetString(2),
                Year = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                Details = reader.GetString(4),
                UserId = Guid.Parse(reader.GetString(5)),
                Username = reader.GetString(6),
                Created = DateTimeOffset.Parse(reader.GetString(7), CultureInfo.InvariantCulture, DateTimeStyles.None)
            });
        }

        return reports;
    }

    public void AddProblemReport(MovieProblemReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO ProblemReports (Id, RequestId, UserId, Username, Details, Created)
            VALUES ($id, $requestId, $userId, $username, $details, $created);
            """;
        command.Parameters.AddWithValue("$id", report.Id.ToString("D"));
        command.Parameters.AddWithValue("$requestId", report.RequestId.ToString("D"));
        command.Parameters.AddWithValue("$userId", report.UserId.ToString("D"));
        command.Parameters.AddWithValue("$username", report.Username);
        command.Parameters.AddWithValue("$details", report.Details);
        command.Parameters.AddWithValue("$created", report.Created.ToString("O", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();
    }

    public bool ResolveProblemReport(Guid reportId)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE ProblemReports SET IsResolved = 1 WHERE Id = $id AND IsResolved = 0;";
        command.Parameters.AddWithValue("$id", reportId.ToString("D"));
        return command.ExecuteNonQuery() == 1;
    }

    public bool SetVote(Guid requestId, Guid userId, string username, bool isDislike)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Votes (RequestId, UserId, Username, VoteType)
            VALUES ($requestId, $userId, $username, $voteType)
            ON CONFLICT (RequestId, UserId) DO UPDATE SET
                Username = excluded.Username,
                VoteType = excluded.VoteType
            WHERE Votes.VoteType <> excluded.VoteType;
            """;
        command.Parameters.AddWithValue("$requestId", requestId.ToString("D"));
        command.Parameters.AddWithValue("$userId", userId.ToString("D"));
        command.Parameters.AddWithValue("$username", username);
        command.Parameters.AddWithValue("$voteType", isDislike ? -1 : 1);
        return command.ExecuteNonQuery() == 1;
    }

    public bool RemoveVote(Guid requestId, Guid userId)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM Votes
            WHERE RequestId = $requestId AND UserId = $userId;
            """;
        command.Parameters.AddWithValue("$requestId", requestId.ToString("D"));
        command.Parameters.AddWithValue("$userId", userId.ToString("D"));
        return command.ExecuteNonQuery() == 1;
    }

    public bool SetCompleted(Guid requestId, bool isCompleted)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Requests SET IsCompleted = $isCompleted WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", requestId.ToString("D"));
        command.Parameters.AddWithValue("$isCompleted", isCompleted ? 1 : 0);
        return command.ExecuteNonQuery() == 1;
    }

    public bool Delete(Guid requestId)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Requests WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", requestId.ToString("D"));
        return command.ExecuteNonQuery() == 1;
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private void InitializeDatabase()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Requests (
                Id TEXT NOT NULL PRIMARY KEY,
                TMDbId INTEGER NOT NULL DEFAULT 0,
                Title TEXT NOT NULL,
                Year INTEGER NULL,
                PosterUrl TEXT NULL,
                RequestedBy TEXT NOT NULL,
                UserId TEXT NULL,
                Username TEXT NULL,
                Created TEXT NOT NULL,
                IsCompleted INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS Votes (
                RequestId TEXT NOT NULL,
                UserId TEXT NOT NULL,
                Username TEXT NULL,
                Created TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                VoteType INTEGER NOT NULL DEFAULT 1,
                PRIMARY KEY (RequestId, UserId),
                FOREIGN KEY (RequestId) REFERENCES Requests (Id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS ProblemReports (
                Id TEXT NOT NULL PRIMARY KEY,
                RequestId TEXT NOT NULL,
                UserId TEXT NOT NULL,
                Username TEXT NOT NULL,
                Details TEXT NOT NULL,
                Created TEXT NOT NULL,
                IsResolved INTEGER NOT NULL DEFAULT 0,
                FOREIGN KEY (RequestId) REFERENCES Requests (Id) ON DELETE CASCADE
            );

            CREATE INDEX IF NOT EXISTS IX_Votes_RequestId ON Votes (RequestId);
            CREATE INDEX IF NOT EXISTS IX_ProblemReports_RequestId_IsResolved
                ON ProblemReports (RequestId, IsResolved);
            """;
        command.ExecuteNonQuery();

        EnsureColumnExists(connection, "Requests", "UserId", "TEXT NULL");
        EnsureColumnExists(connection, "Requests", "Username", "TEXT NULL");
        EnsureColumnExists(connection, "Requests", "TMDbId", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumnExists(connection, "Requests", "PosterUrl", "TEXT NULL");
        EnsureColumnExists(connection, "Requests", "IsCompleted", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumnExists(connection, "Votes", "Username", "TEXT NULL");
        EnsureColumnExists(connection, "Votes", "VoteType", "INTEGER NOT NULL DEFAULT 1");
    }

    private static void EnsureColumnExists(
        SqliteConnection connection,
        string tableName,
        string columnName,
        string columnDefinition)
    {
        using var checkCommand = connection.CreateCommand();
        checkCommand.CommandText = $"PRAGMA table_info({tableName});";
        using var reader = checkCommand.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        reader.Close();
        using var alterCommand = connection.CreateCommand();
        alterCommand.CommandText = $"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnDefinition};";
        alterCommand.ExecuteNonQuery();
    }
}
