using System.Text.Json;
using SimpleAuctions.DTOs;
using SimpleAuctions.Models;

namespace simple_auctions_main.Tests;

// A1: Användare har en admin-flagga. Admin läggs in via testdata, inte via registrering.
public class AdminFlagTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void User_IsNotAdmin_ByDefault()
    {
        var user = new User(1, "a@example.test", "hash");
        Assert.False(user.IsAdmin);
    }

    [Fact]
    public void User_CanBeAdmin_WhenSeeded()
    {
        var admin = new User(1, "admin@example.test", "hash", true);
        Assert.True(admin.IsAdmin);
    }

    [Theory]
    [InlineData("""{"email":"a@example.test","password":"secret123","isAdmin":true}""")]
    [InlineData("""{"email":"a@example.test","password":"secret123","is_admin":1}""")]
    public void Registration_IgnoresSubmittedAdminFlag(string json)
    {
        var dto = JsonSerializer.Deserialize<CreateUserDto>(json, Web)!;
        Assert.Equal("a@example.test", dto.Email);
        Assert.DoesNotContain(typeof(CreateUserDto).GetProperties(),
            p => p.Name.Contains("admin", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void UserResponse_DoesNotExposeAdminOrHash()
    {
        string json = JsonSerializer.Serialize(new UserResponseDto(1, "a@example.test"), Web);
        Assert.DoesNotContain("hash", json, StringComparison.OrdinalIgnoreCase);
    }
}
