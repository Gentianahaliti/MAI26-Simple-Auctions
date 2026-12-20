using MySqlConnector;

namespace simple_auctions_main.Tests.Integration;

internal static class TestDatabaseConnection
{
    // The approved remote test database can be overridden without a code change
    // via the environment variable E1_APPROVED_REMOTE_TEST_DATABASE
    // (format: host:port/database). The default keeps CI working unchanged.
    internal const string DefaultApprovedRemoteTestDatabase = "77.42.0.155:3366/user04";
    internal const string ApprovedRemoteTestDatabaseVariable = "E1_APPROVED_REMOTE_TEST_DATABASE";

    internal static string GetConnectionString(string? connectionString, string? allowRemote)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Set E1_TEST_CONNECTION_STRING to the test database.");

        var settings = ParseConnectionString(connectionString);
        bool isLocalTestDatabase =
            settings.Server == "127.0.0.1" &&
            settings.Port == 3307 &&
            settings.Database == "simple_auctions";

        bool remoteDatabaseOptedIn = string.Equals(
            allowRemote,
            "true",
            StringComparison.OrdinalIgnoreCase);

        bool isApprovedRemoteTestDatabase = IsApprovedRemote(settings, GetApprovedRemoteTestDatabase());

        if (!isLocalTestDatabase && !(remoteDatabaseOptedIn && isApprovedRemoteTestDatabase))
        {
            throw new InvalidOperationException(
                "Tests only run against the local test database or the explicitly approved remote test database.");
        }

        return settings.ConnectionString;
    }

    // Reads the approved remote test database from E1_APPROVED_REMOTE_TEST_DATABASE
    // (format: host:port/database), falling back to the default so CI works unchanged.
    internal static string GetApprovedRemoteTestDatabase()
    {
        return Environment.GetEnvironmentVariable(ApprovedRemoteTestDatabaseVariable)
            is string configured && !string.IsNullOrWhiteSpace(configured)
                ? configured
                : DefaultApprovedRemoteTestDatabase;
    }

    // Pure matching logic, separated from environment variable reading so it can be
    // unit tested without mutating process-wide state.
    internal static bool IsApprovedRemote(MySqlConnectionStringBuilder settings, string approved)
    {
        string[] parts = approved.Split(':', '/');
        if (parts.Length != 3 ||
            !uint.TryParse(parts[1], out uint port))
        {
            throw new InvalidOperationException(
                $"{ApprovedRemoteTestDatabaseVariable} must be in the format host:port/database.");
        }

        return settings.Server == parts[0] &&
               settings.Port == port &&
               settings.Database == parts[2];
    }

    private static MySqlConnectionStringBuilder ParseConnectionString(string connectionString)
    {
        if (!connectionString.StartsWith("mysql://", StringComparison.OrdinalIgnoreCase))
            return new MySqlConnectionStringBuilder(connectionString);

        if (!Uri.TryCreate(connectionString, UriKind.Absolute, out Uri? uri) ||
            uri.Scheme != "mysql" ||
            !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new InvalidOperationException(
                "E1_TEST_CONNECTION_STRING must be a valid MySQL connection string or mysql:// URI.");
        }

        string[] credentials = uri.UserInfo.Split(':', 2);
        string database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
        if (credentials.Length != 2 ||
            string.IsNullOrWhiteSpace(credentials[0]) ||
            string.IsNullOrWhiteSpace(database))
        {
            throw new InvalidOperationException(
                "The MySQL URI must include a username, password, and database.");
        }

        return new MySqlConnectionStringBuilder
        {
            Server = uri.Host,
            Port = checked((uint)uri.Port),
            Database = database,
            UserID = Uri.UnescapeDataString(credentials[0]),
            Password = Uri.UnescapeDataString(credentials[1])
        };
    }
}