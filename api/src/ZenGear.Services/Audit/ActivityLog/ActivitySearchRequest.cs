using ZenGear.Data.Entities.Audit.Enums;

namespace ZenGear.Services.Audit.ActivityLog;

/// <summary>The search of an account's activity, in the body (R-SEC-17, DEC-134 (2)); newest first, paged by cursor.</summary>
/// <param name="From">Start of the range, included; required.</param>
/// <param name="To">End of the range, excluded; required, after <paramref name="From"/>, at most 92 days later.</param>
/// <param name="Actions">Only these actions; null or empty for all.</param>
/// <param name="Areas">Only these areas; null or empty for all.</param>
/// <param name="Scope">Done by the account, on it, or both (default).</param>
/// <param name="Cursor">The <c>nextCursor</c> of the previous page; null for the first page.</param>
/// <param name="PageSize">1 to 100, default 50.</param>
public sealed record ActivitySearchRequest(
    DateTimeOffset? From,
    DateTimeOffset? To,
    IReadOnlyList<ActivityAction>? Actions = null,
    IReadOnlyList<ActivityArea>? Areas = null,
    ActivityScope Scope = ActivityScope.All,
    string? Cursor = null,
    int PageSize = ActivitySearchRequest.DefaultPageSize)
{
    public const int DefaultPageSize = 50;

    public const int MaxPageSize = 100;

    /// <summary>The longest range one search covers (DEC-134 (2)).</summary>
    public static readonly TimeSpan MaxRange = TimeSpan.FromDays(92);
}
