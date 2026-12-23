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
    [ProducesResponseType(typeof(CandidateSearchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CandidateSearchResponse>> Search(
        [FromQuery] CandidateSearchQuery query,
        CancellationToken ct)
    {
        var limit = Math.Clamp(query.Limit, 1, 100);

        var q = db.Candidates.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(c =>
                c.FullName.ToLower().Contains(term) ||
                c.Email.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(query.Education))
        {
            var edu = query.Education.Trim();
            q = q.Where(c => c.Education == edu);
        }

        if (!string.IsNullOrWhiteSpace(query.Location))
        {
            var loc = query.Location.Trim();
            q = q.Where(c => c.Location == loc);
        }

        if (!string.IsNullOrWhiteSpace(query.Gender))
        {
            var gender = query.Gender.Trim();
            q = q.Where(c => c.Gender == gender);
        }

        if (query.MinDob.HasValue)
            q = q.Where(c => c.DateOfBirth >= query.MinDob.Value);

        if (query.MaxDob.HasValue)
            q = q.Where(c => c.DateOfBirth <= query.MaxDob.Value);

        if (query.CursorCreatedAt.HasValue && query.CursorId.HasValue)
        {
            var cTime = query.CursorCreatedAt.Value;
            var cId = query.CursorId.Value;
            q = q.Where(c =>
                c.CreatedAt < cTime ||
                (c.CreatedAt == cTime && c.Id < cId));
        }

        var rows = await q
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.Id)
            .Take(limit + 1)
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

        var hasMore = rows.Count > limit;
        var items = hasMore ? rows.Take(limit).ToList() : rows;
        var last = items.LastOrDefault();

        return Ok(new CandidateSearchResponse(
            items,
            hasMore ? last?.CreatedAt : null,
            hasMore ? last?.Id : null,
            hasMore
        ));
    }
}