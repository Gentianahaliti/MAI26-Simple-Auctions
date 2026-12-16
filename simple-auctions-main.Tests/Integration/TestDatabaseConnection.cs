using MySqlConnector;

namespace simple_auctions_main.Tests.Integration;

internal static class TestDatabaseConnection
{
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

        bool isApprovedRemoteTestDatabase =
            settings.Server == "77.42.0.155" &&
            settings.Port == 3366 &&
            settings.Database == "user04";

        if (!isLocalTestDatabase && !(remoteDatabaseOptedIn && isApprovedRemoteTestDatabase))
        {
            throw new InvalidOperationException(
                "Tests only run against the local test database or the explicitly approved remote test database.");
        }

        return settings.ConnectionString;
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
