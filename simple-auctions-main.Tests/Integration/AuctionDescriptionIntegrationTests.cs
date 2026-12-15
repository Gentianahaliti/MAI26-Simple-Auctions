using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;
using SimpleAuctions.Endpoints;
using SimpleAuctions.Models;
using SimpleAuctions.Repositories;

namespace simple_auctions_main.Tests.Integration;

/// <summary>
/// Rule B1 (sheet "Regler", row 26) - integration tests through the API:
///
///     Description is required, at most 2000 characters after trim (otherwise 400).
///
/// These tests check that the API uses the rule:
///     1. Start the API inside the test, and log in.
///     2. Try to create an auction with a missing, empty or too long description.
///     3. Check that the API answers 400, and that nothing was saved in the database.
///
/// Name, end time and start price are valid in every request, so that only the description is tested.
///
/// Requires the same test database as the other integration tests
/// (E1_TEST_CONNECTION_STRING).
/// </summary>
[Trait("Category", "Integration")]
[Trait("Rule", "B1")]
public class AuctionDescriptionIntegrationTests
{
    private const string TestPassword = "Description-Test-Password-123!";

    [Fact]
    public async Task MissingDescription_ReturnsBadRequest_AndNothingIsSaved()
    {
        // Arrange: connect to the test database
        string connectionString = GetTestConnectionString();
        await using MySqlConnection connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        // Every test gets its own prefix, so that its test data can be found and deleted afterwards
        string prefix = $"b1-{Guid.NewGuid():N}";
        string email = prefix + "-seller@example.test";
        string auctionName = prefix + "-missing";

        try
        {
            // Arrange: create a user, start the API and log in
            await InsertUserAsync(connection, email);
            await using WebApplication app = await StartApiAsync(connectionString);
            using HttpClient client = CreateClient(app);
            await LoginAsync(client, email);

            // The request has no description
            var newAuction = new { name = auctionName, endTime = "2030-01-01T12:00:00Z", startPrice = 10000m };

            // Act: try to create the auction through the API
            using HttpResponseMessage response = await client.PostAsJsonAsync("/api/auctions", newAuction);

            // Assert: the API answers 400 Bad Request
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            // Assert: no auction with this name was saved in the database
            int numberOfSavedAuctions = await CountAuctionsWithNameAsync(connection, auctionName);
            Assert.Equal(0, numberOfSavedAuctions);
        }
        finally
        {
            // Clean up: delete the test data, even if the test failed
            await DeleteTestDataAsync(connection, prefix);
        }
    }
}