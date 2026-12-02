using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ZenGear.Data;
using ZenGear.Data.Entities.Audit.Enums;
using ZenGear.Services.Audit.ActivityLog;
using ZenGear.Services.Common;
using ZenGear.Services.Identity.Permissions;
using ZenGear.Services.Identity.Roles;

namespace ZenGear.Services.Identity.StaffAccounts;

/// <summary>
/// The activity of a staff account (STF-13, R-SEC-17, DEC-134 (2), DEC-158): who may read it, then the search of Audit,
/// then each target as the reader may see it (DEC-158 (5), R-USR-14).
/// </summary>
public sealed class StaffActivityService(ZenGearDbContext db, StaffService staff, ActivitySearchService search)
{
    private static readonly JsonSerializerOptions MetadataJson = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// The activity of the staff account <paramref name="staffId"/>, for a holder of <c>staff.activity.read</c>: an
    /// account holding the Admin role is hidden from a reader who does not (R-USR-14, null as for no account), and every
    /// role of the account must be in the reader's manageable set (R-SEC-12, 409).
    /// </summary>
    /// <param name="permissionKeys">The keys the reader's roles grant, as authorization read them for this request.</param>
    /// <returns>Null when there is no staff account the reader may see with this id.</returns>
    public async Task<StaffActivityPageDto?> SearchAsync(Guid staffId, ActivitySearchRequest request, Guid actorId,
        IEnumerable<string> permissionKeys, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(u => u.Id == staffId && u.StaffProfile != null, cancellationToken))
        {
            return null;
        }

        var readerIsAdmin = await staff.HoldsAdminRoleAsync(actorId, cancellationToken);
        if (!readerIsAdmin && await staff.HoldsAdminRoleAsync(staffId, cancellationToken))
        {
            return null;
        }

        var roleIds = await db.UserRoles.Where(ur => ur.UserId == staffId).Select(ur => ur.RoleId).ToListAsync(cancellationToken);
        await staff.EnsureManagesRolesOfAccountAsync(actorId, roleIds, cancellationToken);

        var page = await search.SearchAsync(staffId, request, cancellationToken);
        return await ToDtoAsync(page, staffId, new Reader(readerIsAdmin, permissionKeys), cancellationToken);
    }

    /// <summary>The caller's own activity (POST /me/activity/search); a customer account has none (409, DEC-158 (2)).</summary>
    /// <param name="permissionKeys">The keys the caller's roles grant, as authorization read them for this request.</param>
    public async Task<StaffActivityPageDto> SearchOwnAsync(Guid actorId, ActivitySearchRequest request,
        IEnumerable<string> permissionKeys, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(u => u.Id == actorId && u.StaffProfile != null, cancellationToken))
        {
            throw new BusinessRuleException("R-SEC-17", "staff-account-required");
        }

        var page = await search.SearchAsync(actorId, request, cancellationToken);
        var reader = new Reader(await staff.HoldsAdminRoleAsync(actorId, cancellationToken), permissionKeys);
        return await ToDtoAsync(page, actorId, reader, cancellationToken);
    }

    /// <summary>The targets of one page in two queries, one for the users and one for the roles, never one per row.</summary>
    private async Task<StaffActivityPageDto> ToDtoAsync(ActivitySearchResult page, Guid viewedId, Reader reader,
        CancellationToken cancellationToken)
    {
        var userIds = TargetIds(page, ActivityTargetType.User).Where(id => id != viewedId).ToList();
        var users = await db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new TargetUser(u.Id, u.Name, db.UserRoles.Any(ur => ur.UserId == u.Id
                && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == PermissionCatalog.AdminRoleName))))
            .ToDictionaryAsync(u => u.Id, cancellationToken);

        var roleIds = TargetIds(page, ActivityTargetType.Role).ToList();
        var roles = await db.Roles.AsNoTracking()
            .Where(r => roleIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, r => r.Name, cancellationToken);

        var items = page.Items
            .Select(e => new StaffActivityDto(e.Id, e.OccurredAt, e.Action, e.Area, Target(e, viewedId, reader, users, roles)))
            .ToList();
        return new StaffActivityPageDto(items, page.NextCursor);
    }

    private static IEnumerable<Guid> TargetIds(ActivitySearchResult page, ActivityTargetType type) =>
        page.Items.Where(e => e.TargetType == type && e.TargetId is not null).Select(e => e.TargetId!.Value).Distinct();

    /// <summary>
    /// DEC-158 (5): the viewed account is <c>self</c>; another account is named when the reader holds <c>staff.read</c>
    /// and, for an account holding the Admin role, the Admin role too (R-USR-14), otherwise hidden without id; a role is
    /// named; what no longer exists is deleted, a role with the name recorded by <c>role.deleted</c>.
    /// </summary>
    private static StaffActivityTargetDto? Target(ActivityEventRow e, Guid viewedId, Reader reader,
        Dictionary<Guid, TargetUser> users, Dictionary<Guid, string> roles)
    {
        if (e is not { TargetType: { } type, TargetId: { } id })
        {
            return null;
        }

        if (type == ActivityTargetType.Role)
        {
            return roles.TryGetValue(id, out var roleName)
                ? new StaffActivityTargetDto(type, StaffActivityTargetDisplay.Named, id, roleName)
                : new StaffActivityTargetDto(type, StaffActivityTargetDisplay.Deleted, null, DeletedRoleName(e));
        }

        if (id == viewedId)
        {
            return new StaffActivityTargetDto(type, StaffActivityTargetDisplay.Self, id, null);
        }

        if (!users.TryGetValue(id, out var user))
        {
            return new StaffActivityTargetDto(type, StaffActivityTargetDisplay.Deleted, null, null);
        }

        return reader.MayReadStaff && (reader.IsAdmin || !user.HoldsAdmin)
            ? new StaffActivityTargetDto(type, StaffActivityTargetDisplay.Named, id, user.Name)
            : new StaffActivityTargetDto(type, StaffActivityTargetDisplay.Hidden, null, null);
    }

    private static string? DeletedRoleName(ActivityEventRow e) =>
        e.Action == ActivityAction.RoleDeleted && e.Metadata is { } metadata
            ? JsonSerializer.Deserialize<RoleDeletedMetadata>(metadata, MetadataJson)?.RoleName
            : null;

    private sealed record TargetUser(Guid Id, string Name, bool HoldsAdmin);

    private sealed record Reader(bool IsAdmin, bool MayReadStaff)
    {
        public Reader(bool isAdmin, IEnumerable<string> permissionKeys)
            : this(isAdmin, permissionKeys.Contains(PermissionKeys.StaffRead, StringComparer.Ordinal))
        {
        }
    }
}
