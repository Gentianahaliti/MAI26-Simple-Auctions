namespace SimpleAuctions.DTOs;

public record UserResponseDto(int Id, string Email, string FirstName, string LastName, bool IsAdmin);
