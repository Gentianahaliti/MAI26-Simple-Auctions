namespace SimpleAuctions.DTOs;

public record UserResponseDto(int Id, string Email, bool IsAdmin = false);
