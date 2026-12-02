using Microsoft.EntityFrameworkCore;
using ZenGear.Data;
using ZenGear.Data.Entities.Audit.Enums;
using ZenGear.Services.Audit.ActivityLog;
using ZenGear.Services.Identity.Access.AccessCache;

namespace ZenGear.Services.Identity.Access;

public sealed class SignInService(ZenGearDbContext db, IAccessCache cache, ActivityRecordService activity)
{
    /// <summary>
    /// Records a new sign-in: sets <c>last_login_at</c> to <paramref name="authTime"/> only when it is
    /// later than the stored value, in one conditional UPDATE, so parallel first requests of a session
    /// record it once (R-SEC-11). <c>updated_at</c> is not touched: a sign-in is not an edit.
    /// A staff account also records <c>auth.sign_in</c> in the activity log, in the transaction of the UPDATE and only
    /// for the request that recorded the sign-in; a customer records nothing there (R-SEC-17, DEC-158 (2)).
    /// The UPDATE bypasses the change tracker, so the cached user is bumped here (R-SEC-07), after the commit, also
    /// when another request recorded the sign-in: the cached <c>last_login_at</c> is old either way.
    /// </summary>
    /// <returns>True for the one request that recorded the sign-in.</returns>
    public async Task<bool> RecordSignInAsync(Guid userId, DateTimeOffset authTime, CancellationToken cancellationToken)
    {
        bool recorded;
        if (await db.StaffProfiles.AnyAsync(p => p.UserId == userId, cancellationToken))
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            recorded = await UpdateLastLoginAsync(userId, authTime, cancellationToken);
            if (recorded)
            {
                activity.Record(ActivityAction.AuthSignIn, userId);
                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        else
        {
            recorded = await UpdateLastLoginAsync(userId, authTime, cancellationToken);
        }

        await cache.BumpAsync([AccessBump.User(userId)]);
        return recorded;
    }

    private async Task<bool> UpdateLastLoginAsync(Guid userId, DateTimeOffset authTime, CancellationToken cancellationToken) =>
        await db.Users
            .Where(u => u.Id == userId && (u.LastLoginAt == null || u.LastLoginAt < authTime))
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.LastLoginAt, authTime), cancellationToken) == 1;
}
