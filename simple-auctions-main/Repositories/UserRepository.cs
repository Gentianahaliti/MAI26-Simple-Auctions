using MySqlConnector;
using SimpleAuctions.Models;

namespace SimpleAuctions.Repositories;

public class UserRepository(IConfiguration configuration)
{
    private readonly string connectionString = configuration.GetConnectionString("AuctionDatabase")
        ?? throw new InvalidOperationException("Missing ConnectionStrings:AuctionDatabase.");

    public virtual async Task<User?> GetByEmail(string email)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            "SELECT id, email, password_hash, is_admin FROM users WHERE email = @email;", connection);
        command.Parameters.AddWithValue("@email", email);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync()
            ? new User(reader.GetInt32("id"), reader.GetString("email"), reader.GetString("password_hash"),
                reader.GetBoolean("is_admin"))
            : null;
    }

    public virtual async Task<User?> GetById(int id)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            "SELECT id, email, password_hash, is_admin FROM users WHERE id = @id;", connection);
        command.Parameters.AddWithValue("@id", id);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync()
            ? new User(reader.GetInt32("id"), reader.GetString("email"), reader.GetString("password_hash"),
                reader.GetBoolean("is_admin"))
            : null;
    }

    public virtual async Task<User> Create(string email, string passwordHash)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            "INSERT INTO users (email, password_hash, is_admin) VALUES (@email, @password, 0);", connection);
        command.Parameters.AddWithValue("@email", email);
        command.Parameters.AddWithValue("@password", passwordHash);
        await command.ExecuteNonQueryAsync();
        // Admin sätts aldrig via API:et – nya användare är alltid icke-admin.
        return new User(checked((int)command.LastInsertedId), email, passwordHash, false);
    }
}
