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
}