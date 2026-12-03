using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using ZenGear.Data;
using ZenGear.Data.Entities.Audit.Enums;
using ZenGear.Data.Entities.Identity;
using ZenGear.Data.Entities.Identity.Enums;
using ZenGear.Data.Externals.Auth;
using ZenGear.Services.Audit.ActivityLog;
using ZenGear.Services.Common;
using ZenGear.Services.Identity.Permissions;

namespace ZenGear.Services.Identity.StaffAccounts;

/// <summary>
/// Disables and restores staff accounts (STF-02, UC-006). A change of status records <c>staff.disabled</c> or
/// <c>staff.restored</c> in its save (R-SEC-17); a repeated disable or the restore of an ACTIVE account records nothing.
/// </summary>
public sealed class StaffStatusService(
    ZenGearDbContext db,
    IAuthProvider auth,
    StaffService staff,
    ActivityRecordService activity,
    IClock clock,
    ILogger<StaffStatusService> logger)
{
    /// <summary>
    /// Disables the staff account <paramref name="id"/> (STF-02). The access cache is bumped on commit, so the account
    /// is refused from its next request. Repeating the request is safe: a DISABLED account records a given left date
    /// and its sessions are revoked again, which is how a failed revoke (500) is retried.
    /// </summary>
    /// <param name="actorId">The signed-in staff member disabling the account.</param>
    /// <returns>Null when there is no staff account with this id.</returns>
    public async Task<StaffDto?> DisableAsync(Guid id, StaffDisableRequest request, Guid actorId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await FindStaffAsync(id, cancellationToken);
        if (user is null)
        {
            return null;
        }

        ThrowIfAnonymized(user);
        ThrowIfPending(user);

        if (id == actorId)
        {
            throw new BusinessRuleException("R-USR-12", "own-account-not-lockable");
        }

        var holdsAdmin = await staff.HoldsAdminRoleAsync(id, cancellationToken);
        if (holdsAdmin && !await staff.HoldsAdminRoleAsync(actorId, cancellationToken))
        {
            throw new BusinessRuleException("R-TX-11", "admin-account-not-lockable");
        }

        await EnsureManageableAsync(id, actorId, cancellationToken);

        if (request.LeftDate < user.StaffProfile!.JoinedDate)
        {
            throw LeftDateBeforeJoinedDate();
        }

        if (request.LeftDate > clock.Today)
        {
            throw new BusinessRuleException("R-USR-07", "left-date-in-future", nameof(StaffDisableRequest.LeftDate));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (holdsAdmin && user.Status == UserStatus.Active)
        {
            // Locks the ACTIVE Admins, this account among them, in their order: two Admins disabling each other wait.
            await ThrowIfLastActiveAdminAsync(id, cancellationToken);
        }

        await LockUnchangedAsync(user, cancellationToken);

        // From the save on the request token is no longer used: a client that disconnects during the commit could
        // otherwise leave the account DISABLED with its sessions alive and no 500 telling it to repeat.
        var action = ActivityOfDisable(user, request.LeftDate);
        user.Disable(request.LeftDate, actorId, clock.UtcNow);
        if (action is { } recorded)
        {
            activity.Record(recorded, actorId, ActivityTargetType.User, id);
        }

        // staff_profiles has no version: when the profile changes, the users row is written too, so that its version
        // moves for the next reader.
        if (db.Entry(user.StaffProfile).State == EntityState.Modified)
        {
            db.Entry(user).Property(u => u.UpdatedAt).IsModified = true;
        }

        try
        {
            await db.SaveChangesAsync(CancellationToken.None);
            await transaction.CommitAsync(CancellationToken.None);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.CheckViolation, ConstraintName: "ck_staff_profiles_left_date",
        })
        {
            throw LeftDateBeforeJoinedDate();
        }

        // After the commit: the account is already refused by status.
        if (user.FirebaseUid is { } uid)
        {
            await RevokeSessionsAsync(id, uid);
        }
        else
        {
            logger.LogWarning("Staff account {UserId} has no Firebase account: no session to revoke", id);
        }

        logger.LogInformation("Staff account {UserId} disabled by {ActorId}", id, actorId);
        return await staff.GetAsync(id, AfterStatusChange(actorId), CancellationToken.None);
    }

    /// <summary>
    /// The event a disable records, read before the change (R-SEC-17): <c>staff.disabled</c> for an ACTIVE account; on an
    /// account disabled already, <c>staff.updated</c> for a new left date (DEC-159), otherwise none.
    /// </summary>
    private static ActivityAction? ActivityOfDisable(User user, DateOnly? leftDate) => user.Status switch
    {
        UserStatus.Active => ActivityAction.StaffDisabled,
        _ when leftDate is { } date && date != user.StaffProfile!.LeftDate => ActivityAction.StaffUpdated,
        _ => null,
    };

    /// <summary>
    /// Restores the DISABLED staff account <paramref name="id"/> (STF-02); an ACTIVE account is returned unchanged, once
    /// the Admin (R-USR-12) and scope (R-SEC-12) checks have passed. Its sessions were revoked on disable: the staff
    /// member signs in again.
    /// </summary>
    /// <param name="actorId">The signed-in staff member restoring the account.</param>
    /// <returns>Null when there is no staff account with this id.</returns>
    public async Task<StaffDto?> RestoreAsync(Guid id, Guid actorId, CancellationToken cancellationToken)
    {
        var user = await FindStaffAsync(id, cancellationToken);
        if (user is null)
        {
            return null;
        }

        ThrowIfAnonymized(user);
        ThrowIfPending(user);

        if (await staff.HoldsAdminRoleAsync(id, cancellationToken) && !await staff.HoldsAdminRoleAsync(actorId, cancellationToken))
        {
            throw new BusinessRuleException("R-USR-12", "admin-account-not-restorable");
        }

        await EnsureManageableAsync(id, actorId, cancellationToken);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockUnchangedAsync(user, cancellationToken);
        if (user.Status == UserStatus.Disabled)
        {
            activity.Record(ActivityAction.StaffRestored, actorId, ActivityTargetType.User, id);
        }

        user.Restore(actorId, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(CancellationToken.None);

        logger.LogInformation("Staff account {UserId} restored by {ActorId}", id, actorId);
        return await staff.GetAsync(id, AfterStatusChange(actorId), CancellationToken.None);
    }

    /// <summary>
    /// The viewer of the account returned after a disable or restore: never PENDING (R-USR-17 refuses both), so its
    /// approval flags are null whatever the viewer's permissions.
    /// </summary>
    private static StaffViewer AfterStatusChange(Guid actorId) => new(actorId, MayApprove: false, MayCreate: false);

    /// <summary>A PENDING account is approved, rejected or withdrawn, never disabled or restored (R-USR-17, DEC-128 (3)).</summary>
    private static void ThrowIfPending(User user)
    {
        if (user.Status == UserStatus.Pending)
        {
            throw new BusinessRuleException("R-USR-17", "account-pending");
        }
    }

    /// <summary>Every role of the account <paramref name="id"/> is in the actor's manageable set (R-SEC-12); 409 otherwise.</summary>
    private async Task EnsureManageableAsync(Guid id, Guid actorId, CancellationToken cancellationToken)
    {
        var roleIds = await db.UserRoles.Where(ur => ur.UserId == id).Select(ur => ur.RoleId).ToListAsync(cancellationToken);
        await staff.EnsureManagesRolesOfAccountAsync(actorId, roleIds, cancellationToken);
    }

    /// <summary>
    /// Locks the account's users row until the transaction ends, before anything is written, and refuses with 409
    /// <c>concurrency-conflict</c> when its version changed since <paramref name="user"/> was read. Every change of a
    /// staff account locks that row first (STF-09, STF-11): the save writes staff_profiles before users, so a change
    /// that wrote the profile and then waited on the users row would deadlock with one holding it (40P01, a 500).
    /// </summary>
    /// <exception cref="DbUpdateConcurrencyException">The account changed since it was read.</exception>
    private async Task LockUnchangedAsync(User user, CancellationToken cancellationToken)
    {
        var versions = await db.Database
            .SqlQuery<long>($"""SELECT xmin::text::bigint AS "Value" FROM users WHERE id = {user.Id} FOR UPDATE""")
            .ToListAsync(cancellationToken);
        if (versions.Count != 1 || versions[0] != user.Version)
        {
            throw new DbUpdateConcurrencyException("The staff account changed since it was read.");
        }
    }

    private Task<User?> FindStaffAsync(Guid id, CancellationToken cancellationToken) =>
        db.Users.Include(u => u.StaffProfile)
            .SingleOrDefaultAsync(u => u.Id == id && u.StaffProfile != null, cancellationToken);

    /// <summary>
    /// Locks the ACTIVE accounts holding the Admin role until the transaction ends, in the order of their ids, and refuses
    /// when none is left besides <paramref name="id"/> (R-USR-12, R-SEC-02). Two Admins disabling each other at once: the
    /// second waits on the lock, then no longer counts the first one, now DISABLED, and is refused. The count is a
    /// statement of its own, read once the locks are granted: the locking statement re-checks only the rows it waited
    /// on (READ COMMITTED), so an Admin role removed meanwhile by a role change of STF-11 would still count there.
    /// </summary>
    private async Task ThrowIfLastActiveAdminAsync(Guid id, CancellationToken cancellationToken)
    {
        await db.Database.SqlQuery<Guid>($"""
            SELECT u.id AS "Value" FROM users u
            WHERE u.status = 'ACTIVE'
              AND EXISTS (SELECT 1 FROM user_roles ur JOIN roles r ON r.id = ur.role_id
                          WHERE ur.user_id = u.id AND r.name = {PermissionCatalog.AdminRoleName})
            ORDER BY u.id
            FOR UPDATE OF u
            """).ToListAsync(cancellationToken);

        var otherActiveAdmins = await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM users u
            WHERE u.status = 'ACTIVE' AND u.id <> {id}
              AND EXISTS (SELECT 1 FROM user_roles ur JOIN roles r ON r.id = ur.role_id
                          WHERE ur.user_id = u.id AND r.name = {PermissionCatalog.AdminRoleName})
            """).SingleAsync(cancellationToken);
        if (otherActiveAdmins == 0)
        {
            throw new BusinessRuleException("R-USR-12", "last-active-admin");
        }
    }

    private async Task RevokeSessionsAsync(Guid id, string uid)
    {
        try
        {
            await auth.RevokeSessionsAsync(uid, CancellationToken.None);
        }
        catch (Exception ex)
        {
            // CancellationToken.None is passed, so even a cancellation here is a failure (an HTTP timeout to Firebase).
            // Logged by the host as an unhandled exception (500): ids only, the caller repeats the disable.
            throw new InvalidOperationException(
                $"Staff account {id} is disabled but its sessions were not revoked: repeat the disable.", ex);
        }
    }

    private static void ThrowIfAnonymized(User user)
    {
        if (user.Status == UserStatus.Anonymized)
        {
            throw new BusinessRuleException("R-USR-03", "account-anonymized");
        }
    }

    private static BusinessRuleException LeftDateBeforeJoinedDate() =>
        new("R-USR-07", "left-date-before-joined-date", nameof(StaffDisableRequest.LeftDate));
}
