using System.ComponentModel.DataAnnotations;

namespace CandidateSearch.Api.DTOs;

public sealed record CandidateSearchQuery(
    string? Search = null,
    string? Education = null,
    string? Location = null,
    string? Gender = null,
    DateOnly? MinDob = null,
    DateOnly? MaxDob = null,
    DateTimeOffset? CursorCreatedAt = null,
    long? CursorId = null,
    [Range(1, 100)] int Limit = 20
);

public sealed record CandidateSummaryDto(
    long Id,
    string Email,
    string FullName,
    DateOnly DateOfBirth,
    string Gender,
    string Location,
    string Education,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt
);

public sealed record CandidateSearchResponse(
    IReadOnlyList<CandidateSummaryDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    DateTimeOffset? NextCursorCreatedAt = null,
    long? NextCursorId = null,
    bool HasMore = false
);