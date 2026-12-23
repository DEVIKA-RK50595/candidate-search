using CandidateSearch.Api.Data;
using CandidateSearch.Api.DTOs;
using CandidateSearch.Api.Models;
using CandidateSearch.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CandidateSearch.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    AppDbContext db,
    IPasswordHasher<Candidate> passwordHasher,
    JwtTokenService jwtService
) : ControllerBase
{
    [HttpPost("register")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var tenantSlug = string.IsNullOrWhiteSpace(request.TenantSlug)
            ? "default"
            : request.TenantSlug.Trim().ToLowerInvariant();

        var tenant = await db.Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Slug == tenantSlug, ct);

        if (tenant is null)
            return BadRequest(new { error = "Invalid tenant." });

        var exists = await db.Candidates.IgnoreQueryFilters()
            .AnyAsync(c => c.TenantId == tenant.Id && c.Email == email, ct);

        if (exists)
            return Conflict(new { error = "Email is already registered." });

        var candidate = new Candidate
        {
            TenantId = tenant.Id,
            Email = email,
            FullName = request.FullName.Trim(),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender.Trim(),
            Location = request.Location.Trim(),
            Education = request.Education.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };
        candidate.PasswordHash = passwordHasher.HashPassword(candidate, request.Password);

        db.Candidates.Add(candidate);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Conflict(new { error = "Email is already registered." });
        }

        var (token, expiresIn) = jwtService.GenerateToken(candidate);
        return CreatedAtAction(nameof(Register), new AuthResponse(token, expiresIn));
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var tenantSlug = string.IsNullOrWhiteSpace(request.TenantSlug)
            ? "default"
            : request.TenantSlug.Trim().ToLowerInvariant();

        var candidate = await db.Candidates.IgnoreQueryFilters()
            .Include(c => c.Tenant)
            .FirstOrDefaultAsync(c => c.Tenant.Slug == tenantSlug && c.Email == email, ct);

        if (candidate is null)
            return Unauthorized(new { error = "Invalid email or password." });

        var verification = passwordHasher.VerifyHashedPassword(candidate, candidate.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
            return Unauthorized(new { error = "Invalid email or password." });

        candidate.LastLoginAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        var (token, expiresIn) = jwtService.GenerateToken(candidate);
        return Ok(new AuthResponse(token, expiresIn));
    }
}