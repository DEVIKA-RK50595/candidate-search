using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CandidateSearch.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace CandidateSearch.Api.Services;

public sealed class JwtTokenService(IConfiguration config)
{
    public (string Token, int ExpiresInSeconds) GenerateToken(Candidate candidate)
    {
        var jwt = config.GetSection("Jwt");
        var issuer = jwt["Issuer"] ?? throw new InvalidOperationException("Jwt:Issuer missing");
        var audience = jwt["Audience"] ?? throw new InvalidOperationException("Jwt:Audience missing");
        var signingKey = jwt["SigningKey"] ?? throw new InvalidOperationException("Jwt:SigningKey missing");
        var expiresInSeconds = int.TryParse(jwt["ExpiresInSeconds"], out var seconds) && seconds > 0
            ? seconds
            : 3600;

        var now = DateTimeOffset.UtcNow;
        var expiresAt = now.AddSeconds(expiresInSeconds);

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, candidate.Id.ToString()),
            new(ClaimTypes.NameIdentifier, candidate.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, candidate.Email),
            new("tenant_id", candidate.TenantId.ToString())
        };

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials
        );

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresInSeconds);
    }
}