using System.ComponentModel.DataAnnotations;

namespace CandidateSearch.Api.DTOs;

public sealed record RegisterRequest(
    [Required, EmailAddress] string Email,
    [Required, MinLength(8), RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d)(?=.*[^A-Za-z\d]).+$",
        ErrorMessage = "Password must include a letter, a number, and a special character.")]
    string Password,
    [Required, MaxLength(150)] string FullName,
    [Required] DateOnly DateOfBirth,
    [Required, MaxLength(30)] string Gender,
    [Required, MaxLength(120)] string Location,
    [Required, MaxLength(40)] string Education,
    string? TenantSlug = null
);

public sealed record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password,
    string? TenantSlug = null
);

public sealed record AuthResponse(string Token, int ExpiresIn);