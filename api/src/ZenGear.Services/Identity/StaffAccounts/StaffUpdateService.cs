using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using ZenGear.Data;
using ZenGear.Data.Entities.Audit.Enums;
using ZenGear.Data.Entities.Identity;
using ZenGear.Data.Entities.Identity.Enums;
using ZenGear.Services.Audit.ActivityLog;
using ZenGear.Services.Common;

namespace ZenGear.Services.Identity.StaffAccounts;

/// <summary>
/// Changes the details and the roles of a staff account (STF-11, R-USR-20). Each change runs in one transaction that
/// first locks the account's row, so it never interleaves with an approval, a rejection or another change of the same
/// account; each refusal changes nothing. The checks, in order: the account exists (null), it is not ANONYMIZED (409,
/// R-USR-03), it is the version the caller saw (412, when <c>If-Match</c> is not <c>*</c>), it is not the caller's own
/// (409), it is in the caller's scope (409, R-SEC-12), so that an account outside it tells nothing more, then the rules
/// of the change (409). A change that alters something writes
/// the users row, so the version moves (DEC-140 (2)), and records its event in its transaction (<c>staff.updated</c>,
/// <c>staff.roles_changed</c>, R-SEC-17); one that alters nothing writes and records nothing.
/// </summary>
public sealed class StaffUpdateService(
    ZenGearDbContext db,
    StaffService staff,
    StaffAuthCompensation compensation,
    IValidator<StaffUpdateRequest> validator,
    IValidator<StaffRolesUpdateRequest> rolesValidator,
    ActivityRecordService activity,
    IClock clock,
    ILogger<StaffUpdateService> logger)
{
    /// <summary>
    /// Sets the name, joined date and work phone of a PENDING, ACTIVE or DISABLED staff account; the employee code,
    /// username and email stay (R-USR-24). A joined date after the left date is refused (R-USR-07).
    /// </summary>
    /// <param name="expectedVersion">The <c>If-Match</c> version; null for <c>If-Match: *</c>.</param>
    /// <param name="permissionKeys">The keys the actor's roles grant, as authorization read them for this request.</param>
    /// <returns>The account as it is now; null when there is no staff account with this id.</returns>
    /// <exception cref="DbUpdateConcurrencyException">The account changed since <paramref name="expectedVersion"/>.</exception>
    public async Task<StaffDto?> UpdateAsync(Guid id, uint? expectedVersion, StaffUpdateRequest request, Guid actorId,
        IEnumerable<string> permissionKeys, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            var user = await LockEditableAsync(id, expectedVersion, actorId, cancellationToken);
            if (user is null)
            {
                return null;
            }

            await staff.EnsureManagesRolesOfAccountAsync(actorId, user.UserRoles.Select(ur => ur.RoleId), cancellationToken);
            if (request.JoinedDate > user.StaffProfile!.LeftDate)
            {
                throw new BusinessRuleException("R-USR-07", "joined-date-after-left-date", nameof(StaffUpdateRequest.JoinedDate));
            }

            if (user.UpdateStaffDetails(request.Name ?? "", request.JoinedDate, request.WorkPhone, actorId, clock.UtcNow))
            {
                activity.Record(ActivityAction.StaffUpdated, actorId, ActivityTargetType.User, id);
                await db.SaveChangesAsync(CancellationToken.None);
                logger.LogInformation("Staff account {UserId} updated by {ActorId}", id, actorId);
            }

            await transaction.CommitAsync(CancellationToken.None);
        }

        return await staff.GetAsync(id, StaffViewer.Of(actorId, permissionKeys), CancellationToken.None);
    }

    /// <summary>
    /// Replaces the roles of a PENDING or ACTIVE staff account with the roles of the request, checked as at creation
    /// (R-SEC-01, R-USR-01, R-TX-11, R-SEC-12); a DISABLED account keeps its roles (R-USR-20). The database refuses
    /// at the commit a change that leaves no active Admin (R-SEC-02): 409 <c>last-admin-role</c>.
    /// </summary>
    /// <param name="expectedVersion">The <c>If-Match</c> version; null for <c>If-Match: *</c>.</param>
    /// <param name="permissionKeys">The keys the actor's roles grant, as authorization read them for this request.</param>
    /// <returns>The account as it is now; null when there is no staff account with this id.</returns>
    /// <exception cref="DbUpdateConcurrencyException">The account changed since <paramref name="expectedVersion"/>.</exception>
    public async Task<StaffDto?> ReplaceRolesAsync(Guid id, uint? expectedVersion, StaffRolesUpdateRequest request,
        Guid actorId, IEnumerable<string> permissionKeys, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await rolesValidator.ValidateAndThrowAsync(request, cancellationToken);

        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            var user = await LockEditableAsync(id, expectedVersion, actorId, cancellationToken);
            if (user is null)
            {
                return null;
            }

            // The scope before the status, as in UpdateAsync: an account outside it tells nothing of its status.
            await staff.EnsureManagesRolesOfAccountAsync(actorId, user.UserRoles.Select(ur => ur.RoleId), cancellationToken);
            if (user.Status == UserStatus.Disabled)
            {
                throw new BusinessRuleException("R-USR-20", "roles-of-disabled-account");
            }

            var roles = await staff.AssignableRolesAsync(request.RoleIds ?? [], actorId, cancellationToken);
            if (user.ReplaceRoles(roles, actorId, clock.UtcNow))
            {
                activity.Record(ActivityAction.StaffRolesChanged, actorId, ActivityTargetType.User, id);
                try
                {
                    await db.SaveChangesAsync(CancellationToken.None);
                    await transaction.CommitAsync(CancellationToken.None);
                }
                catch (Exception ex) when (Refusal(ex) is not null)
                {
                    db.ChangeTracker.Clear();
                    await compensation.RollbackQuietlyAsync(transaction);
                    throw Refusal(ex)!;
                }

                logger.LogInformation("Staff account {UserId} given roles {RoleIds} by {ActorId}", id,
                    roles.Select(r => r.Id).ToList(), actorId);
            }
            else
            {
                await transaction.CommitAsync(CancellationToken.None);
            }
        }

        return await staff.GetAsync(id, StaffViewer.Of(actorId, permissionKeys), CancellationToken.None);
    }

    /// <summary>
    /// Locks the account's row until the transaction ends, then loads it with its profile and roles: null when there is
    /// no staff account; 409 when it is ANONYMIZED (R-USR-03); 412 when its version is not
    /// <paramref name="expectedVersion"/>, which also becomes the concurrency token of the save; 409 when it is the
    /// caller's own account (R-USR-20: their name changes through the account page, their roles through someone else).
    /// </summary>
    private async Task<User?> LockEditableAsync(Guid id, uint? expectedVersion, Guid actorId,
        CancellationToken cancellationToken)
    {
        await db.Database.SqlQuery<Guid>($"""SELECT id AS "Value" FROM users WHERE id = {id} FOR UPDATE""")
            .ToListAsync(cancellationToken);
        var user = await db.Users.Include(u => u.StaffProfile).Include(u => u.UserRoles)
            .SingleOrDefaultAsync(u => u.Id == id && u.StaffProfile != null, cancellationToken);
        if (user is null)
        {
            return null;
        }

        if (user.Status == UserStatus.Anonymized)
        {
            throw new BusinessRuleException("R-USR-03", "account-anonymized");
        }

        if (expectedVersion is { } expected)
        {
            if (user.Version != expected)
            {
                throw new DbUpdateConcurrencyException("The staff account changed since it was read.");
            }

            db.Entry(user).Property(u => u.Version).OriginalValue = expected;
        }

        if (id == actorId)
        {
            throw new BusinessRuleException("R-USR-20", "own-account-not-editable");
        }

        return user;
    }

    /// <summary>
    /// The refusal a failed save or commit of a role change stands for, or null: the R-SEC-02 trigger, deferred to the
    /// commit, found no active Admin left (another change removed the other one meanwhile), or a role was deleted after
    /// the checks (AUT-05).
    /// </summary>
    private static Exception? Refusal(Exception ex) =>
        (ex as PostgresException ?? ex.InnerException as PostgresException) is
        {
            SqlState: PostgresErrorCodes.CheckViolation,
        } check && check.MessageText.StartsWith("R-SEC-02:", StringComparison.Ordinal)
            ? new BusinessRuleException("R-SEC-02", "last-admin-role", nameof(StaffRolesUpdateRequest.RoleIds))
            : StaffService.RoleDeleted(ex);
}
