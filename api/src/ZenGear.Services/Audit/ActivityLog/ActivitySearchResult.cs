namespace ZenGear.Services.Audit.ActivityLog;

/// <summary>One page of a search, newest first.</summary>
/// <param name="NextCursor">The cursor of the next page; null at the end.</param>
public sealed record ActivitySearchResult(IReadOnlyList<ActivityEventRow> Items, string? NextCursor);
