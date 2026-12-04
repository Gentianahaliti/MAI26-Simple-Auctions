using MySqlConnector;
using SimpleAuctions.Models;

namespace SimpleAuctions.Repositories;

public class UserRepository(IConfiguration configuration)
{
    private readonly string connectionString = configuration.GetConnectionString("AuctionDatabase")
        ?? throw new InvalidOperationException("Missing ConnectionStrings:AuctionDatabase.");

    private static User ReadUser(MySqlDataReader reader)
        => new(
            reader.GetInt32("id"),
            reader.GetString("email"),
            reader.GetString("first_name"),
            reader.GetString("last_name"),
            reader.GetString("password_hash"),
            reader.GetBoolean("is_admin"));

    public async Task<User?> GetByEmail(string email)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            """
            SELECT id, email, first_name, last_name, password_hash, is_admin
            FROM users WHERE email = @email;
            """, connection);
        command.Parameters.AddWithValue("@email", email);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadUser(reader) : null;
    }

    public async Task<User?> GetById(int id)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            """
            SELECT id, email, first_name, last_name, password_hash, is_admin
            FROM users WHERE id = @id;
            """, connection);
        command.Parameters.AddWithValue("@id", id);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadUser(reader) : null;
    }

    public async Task<User> Create(string email, string firstName, string lastName, string passwordHash)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            """
            INSERT INTO users (email, first_name, last_name, password_hash)
            VALUES (@email, @firstName, @lastName, @passwordHash);
            """, connection);
        command.Parameters.AddWithValue("@email", email);
        command.Parameters.AddWithValue("@firstName", firstName);
        command.Parameters.AddWithValue("@lastName", lastName);
        command.Parameters.AddWithValue("@passwordHash", passwordHash);
        await command.ExecuteNonQueryAsync();
        // Nya användare är aldrig admin (is_admin DEFAULT 0).
        return new User(checked((int)command.LastInsertedId), email, firstName, lastName, passwordHash, false);
    }
}
