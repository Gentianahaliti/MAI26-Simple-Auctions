using MySqlConnector;

namespace simple_auctions_main.Tests.Integration;

public class TestDatabaseConnectionTests
{
    [Fact]
    public void GetConnectionString_AllowsApprovedRemoteUriWhenOptedIn()
    {
        string connectionString = TestDatabaseConnection.GetConnectionString(
            "mysql://user04:placeholder-password@77.42.0.155:3366/user04",
            "true");

        var settings = new MySqlConnectionStringBuilder(connectionString);
        Assert.Equal("77.42.0.155", settings.Server);
        Assert.Equal(3366u, settings.Port);
        Assert.Equal("user04", settings.Database);
        Assert.Equal("user04", settings.UserID);
    }

    [Fact]
    public void GetConnectionString_RejectsRemoteUriWithoutOptIn()
    {
        Assert.Throws<InvalidOperationException>(() =>
            TestDatabaseConnection.GetConnectionString(
                "mysql://user04:placeholder-password@77.42.0.155:3366/user04",
                null));
    }

    [Fact]
    public void GetConnectionString_AllowsLocalTestDatabaseWithoutOptIn()
    {
        string connectionString = TestDatabaseConnection.GetConnectionString(
            "Server=127.0.0.1;Port=3307;Database=simple_auctions;User ID=test;Password=test",
            null);

        var settings = new MySqlConnectionStringBuilder(connectionString);
        Assert.Equal("127.0.0.1", settings.Server);
        Assert.Equal(3307u, settings.Port);
        Assert.Equal("simple_auctions", settings.Database);
    }

    // ---------- Approved remote test database override (E1_APPROVED_REMOTE_TEST_DATABASE) ----------

    [Fact]
    public void IsApprovedRemote_MatchesDefaultApprovedDatabase()
    {
        var settings = new MySqlConnectionStringBuilder
        {
            Server = "77.42.0.155",
            Port = 3366,
            Database = "user04"
        };

        Assert.True(TestDatabaseConnection.IsApprovedRemote(settings, TestDatabaseConnection.DefaultApprovedRemoteTestDatabase));
    }

    [Fact]
    public void IsApprovedRemote_MatchesCustomConfiguredDatabase()
    {
        var settings = new MySqlConnectionStringBuilder
        {
            Server = "test.example.org",
            Port = 3306,
            Database = "auctions_test"
        };

        Assert.True(TestDatabaseConnection.IsApprovedRemote(settings, "test.example.org:3306/auctions_test"));
    }

    [Fact]
    public void IsApprovedRemote_RejectsDifferentDatabase()
    {
        var settings = new MySqlConnectionStringBuilder
        {
            Server = "evil.example.org",
            Port = 3306,
            Database = "production"
        };

        Assert.False(TestDatabaseConnection.IsApprovedRemote(settings, "test.example.org:3306/auctions_test"));
    }

    [Fact]
    public void IsApprovedRemote_RejectsMalformedConfiguration()
    {
        var settings = new MySqlConnectionStringBuilder
        {
            Server = "test.example.org",
            Port = 3306,
            Database = "auctions_test"
        };

        Assert.Throws<InvalidOperationException>(() =>
            TestDatabaseConnection.IsApprovedRemote(settings, "not-a-valid-format"));
    }

    [Fact]
    public void DefaultApprovedRemoteTestDatabase_HasValidFormat()
    {
        // The default must be parseable as host:port/database so CI works without configuration.
        string[] parts = TestDatabaseConnection.DefaultApprovedRemoteTestDatabase.Split(':', '/');
        Assert.Equal(3, parts.Length);
        Assert.True(uint.TryParse(parts[1], out _));
    }
}