namespace SimpleAuctions.DTOs;

public record CreateUserDto(
    string FirstName,
    string LastName,
    string Email,
    string Password);