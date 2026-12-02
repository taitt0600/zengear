using FluentValidation;
using Microsoft.EntityFrameworkCore;
using ZenGear.Data;
using ZenGear.Data.Entities.Audit.Enums;

namespace ZenGear.Services.Audit.ActivityLog;

/// <summary>
/// Searches the activity of one account (R-SEC-17, DEC-134 (2)): the events it did, those done on it, or both, in a range
/// of at most 92 days, newest first, paged by cursor on <c>(occurred_at, id)</c> (no offset). Who may read whose activity
/// is checked by the caller (Identity).
/// </summary>
public sealed class ActivitySearchService(ZenGearDbContext db, IValidator<ActivitySearchRequest> validator)
{
    /// <exception cref="ValidationException">An invalid request (400).</exception>
    public async Task<ActivitySearchResult> SearchAsync(Guid accountId, ActivitySearchRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        // Npgsql writes a timestamptz only from offset zero: a range sent with another offset is the same instants.
        var from = request.From!.Value.ToUniversalTime();
        var to = request.To!.Value.ToUniversalTime();

        var events = db.ActivityEvents.AsNoTracking().Where(e => e.OccurredAt >= from && e.OccurredAt < to);
        events = request.Scope switch
        {
            ActivityScope.By => events.Where(e => e.ActorUserId == accountId),
            ActivityScope.On => events.Where(e => e.TargetType == ActivityTargetType.User && e.TargetId == accountId),
            _ => events.Where(e => e.ActorUserId == accountId
                || (e.TargetType == ActivityTargetType.User && e.TargetId == accountId)),
        };

        // Each value once: the parameter array holds at most the members of the enum, however long the list sent.
        if (request.Actions is { Count: > 0 } sentActions)
        {
            var actions = sentActions.Distinct().ToList();
            events = events.Where(e => actions.Contains(e.Action));
        }

        if (request.Areas is { Count: > 0 } sentAreas)
        {
            var areas = sentAreas.Distinct().ToList();
            events = events.Where(e => areas.Contains(e.Area));
        }

        if (ActivityCursor.TryParse(request.Cursor, out var after))
        {
            events = events.Where(e =>
                EF.Functions.LessThan(ValueTuple.Create(e.OccurredAt, e.Id), ValueTuple.Create(after.OccurredAt, after.Id)));
        }

        var rows = await events
            .OrderByDescending(e => e.OccurredAt).ThenByDescending(e => e.Id)
            .Take(request.PageSize + 1)
            .Select(e => new ActivityEventRow(e.Id, e.OccurredAt, e.Action, e.Area, e.TargetType, e.TargetId, e.Metadata))
            .ToListAsync(cancellationToken);

        if (rows.Count <= request.PageSize)
        {
            return new ActivitySearchResult(rows, null);
        }

        rows.RemoveAt(rows.Count - 1);
        var last = rows[^1];
        return new ActivitySearchResult(rows, new ActivityCursor(last.OccurredAt, last.Id).Encode());
    }
}
