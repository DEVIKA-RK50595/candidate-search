using System.Security.Claims;
using CandidateSearch.Api.Data;
using CandidateSearch.Api.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CandidateSearch.Api.Controllers;

[ApiController]
[Route("api/candidates")]
[Authorize]
public sealed class CandidatesController(AppDbContext db) : ControllerBase
{
    public sealed record CandidateProfileResponse(
        long Id,
        Guid TenantId,
        string Email,
        string FullName,
        DateOnly DateOfBirth,
        string Gender,
        string Location,
        string Education,
        DateTimeOffset CreatedAt,
        DateTimeOffset? LastLoginAt
    );

    [HttpGet("me")]
    [ProducesResponseType(typeof(CandidateProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CandidateProfileResponse>> Me(CancellationToken ct)
    {
        var sub = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!long.TryParse(sub, out var candidateId))
            return Unauthorized();

        var candidate = await db.Candidates
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == candidateId, ct);

        if (candidate is null)
            return NotFound();

        return Ok(new CandidateProfileResponse(
            candidate.Id,
            candidate.TenantId,
            candidate.Email,
            candidate.FullName,
            candidate.DateOfBirth,
            candidate.Gender,
            candidate.Location,
            candidate.Education,
            candidate.CreatedAt,
            candidate.LastLoginAt
        ));
    }

    [HttpGet]
    [HttpGet("search")]
    [ProducesResponseType(typeof(CandidateSearchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CandidateSearchResponse>> Search(
        [FromQuery] CandidateSearchQuery query,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] int? minAge = null,
        [FromQuery] int? maxAge = null,
        [FromQuery] DateOnly? createdFrom = null,
        [FromQuery] DateOnly? createdTo = null,
        [FromQuery] DateOnly? lastLoginFrom = null,
        [FromQuery] DateOnly? lastLoginTo = null,
        [FromQuery] string? sortBy = "createdAt",
        [FromQuery] string? sortOrder = "desc",
        CancellationToken ct = default)
    {
        // 1. Get logged-in candidate's ID from the JWT token
        var sub = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!long.TryParse(sub, out var currentCandidateId))
            return Unauthorized();

        page = page < 1 ? 1 : page;
        pageSize = Math.Clamp(pageSize > 0 ? pageSize : query.Limit, 1, 100);

        // 2. Start query and EXCLUDE the logged-in user in PostgreSQL
        var q = db.Candidates
            .AsNoTracking()
            .Where(c => c.Id != currentCandidateId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(c =>
                c.FullName.ToLower().Contains(term) ||
                c.Email.ToLower().Contains(term));
        }

        // Multi-select education (normalized so "BTech", "b.tech", "B. Tech" match "B.Tech")
        if (!string.IsNullOrWhiteSpace(query.Education))
        {
            var normalizedEducations = query.Education
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(NormalizeEducation)
                .Where(e => e.Length > 0)
                .Distinct()
                .ToList();

            if (normalizedEducations.Count == 1)
            {
                var edu = normalizedEducations[0];
                q = q.Where(c =>
                    c.Education != null &&
                    c.Education
                        .ToLower()
                        .Replace(".", "")
                        .Replace(" ", "")
                        .Replace("-", "") == edu);
            }
            else if (normalizedEducations.Count > 1)
            {
                q = q.Where(c =>
                    c.Education != null &&
                    normalizedEducations.Contains(
                        c.Education
                            .ToLower()
                            .Replace(".", "")
                            .Replace(" ", "")
                            .Replace("-", "")));
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Location))
        {
            var loc = query.Location.Trim().ToLower();
            q = q.Where(c => c.Location.ToLower().Contains(loc));
        }

        if (!string.IsNullOrWhiteSpace(query.Gender))
        {
            var gender = query.Gender.Trim();
            q = q.Where(c => c.Gender == gender);
        }

        // Explicit DOB range (keeps compatibility with existing query DTO)
        if (query.MinDob.HasValue)
            q = q.Where(c => c.DateOfBirth >= query.MinDob.Value);

        if (query.MaxDob.HasValue)
            q = q.Where(c => c.DateOfBirth <= query.MaxDob.Value);

        // Age range (minAge / maxAge from frontend)
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (minAge.HasValue && minAge.Value >= 0)
        {
            var latestDob = today.AddYears(-minAge.Value);
            q = q.Where(c => c.DateOfBirth <= latestDob);
        }

        if (maxAge.HasValue && maxAge.Value >= 0)
        {
            var earliestDob = today.AddYears(-(maxAge.Value + 1)).AddDays(1);
            q = q.Where(c => c.DateOfBirth >= earliestDob);
        }

        // CreatedAt date range
        if (createdFrom.HasValue)
        {
            var fromUtc = new DateTimeOffset(createdFrom.Value.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            q = q.Where(c => c.CreatedAt >= fromUtc);
        }

        if (createdTo.HasValue)
        {
            var toExclusiveUtc = new DateTimeOffset(createdTo.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            q = q.Where(c => c.CreatedAt < toExclusiveUtc);
        }

        // LastLoginAt date range
        if (lastLoginFrom.HasValue)
        {
            var fromUtc = new DateTimeOffset(lastLoginFrom.Value.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            q = q.Where(c => c.LastLoginAt.HasValue && c.LastLoginAt.Value >= fromUtc);
        }

        if (lastLoginTo.HasValue)
        {
            var toExclusiveUtc = new DateTimeOffset(lastLoginTo.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            q = q.Where(c => c.LastLoginAt.HasValue && c.LastLoginAt.Value < toExclusiveUtc);
        }

        // 3. Count ALL matching rows (excluding self) BEFORE paging
        var totalCount = await q.CountAsync(ct);

        // 4. Dynamic sorting (keeps NULL LastLoginAt values at the end for both asc and desc)
        var isAsc = string.Equals(sortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        q = (sortBy?.ToLowerInvariant()) switch
        {
            "lastloginat" => isAsc
                ? q.OrderByDescending(c => c.LastLoginAt.HasValue)
                    .ThenBy(c => c.LastLoginAt)
                    .ThenBy(c => c.Id)
                : q.OrderByDescending(c => c.LastLoginAt.HasValue)
                    .ThenByDescending(c => c.LastLoginAt)
                    .ThenByDescending(c => c.Id),

            // Age ascending = youngest first = latest DateOfBirth first
            "age" => isAsc
                ? q.OrderByDescending(c => c.DateOfBirth).ThenBy(c => c.Id)
                : q.OrderBy(c => c.DateOfBirth).ThenByDescending(c => c.Id),

            _ => isAsc
                ? q.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
                : q.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
        };

        // 5. Fetch the requested page
        var items = await q
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new CandidateSummaryDto(
                c.Id,
                c.Email,
                c.FullName,
                c.DateOfBirth,
                c.Gender,
                c.Location,
                c.Education,
                c.CreatedAt,
                c.LastLoginAt
            ))
            .ToListAsync(ct);

        var hasMore = page * pageSize < totalCount;
        var last = items.LastOrDefault();

        return Ok(new CandidateSearchResponse(
            items,
            page,
            pageSize,
            totalCount,
            hasMore ? last?.CreatedAt : null,
            hasMore ? last?.Id : null,
            hasMore
        ));
    }

    private static string NormalizeEducation(string value) =>
        value
            .Trim()
            .ToLowerInvariant()
            .Replace(".", string.Empty)
            .Replace(" ", string.Empty)
            .Replace("-", string.Empty);
}