namespace ZenGear.Services.Identity.Permissions;

/// <summary>
/// The permission keys checked by the endpoints (<c>resource.action</c>, DEC-095). A key is stored in
/// <c>permissions</c>: renaming one later drops the grants the Admin gave it (AUT-05), so treat names as permanent.
/// </summary>
public static class PermissionKeys
{
    /// <summary>Create a staff account and give it roles (STF-01).</summary>
    public const string StaffCreate = "staff.create";

    /// <summary>Read a staff account (STF-01).</summary>
    public const string StaffRead = "staff.read";

    /// <summary>Disable and restore a staff account (STF-02).</summary>
    public const string StaffDisable = "staff.disable";

    /// <summary>
    /// Change the name, work phone and joined date of a staff account and replace its roles (STF-11, R-USR-20); also
    /// opens the list of assignable roles (DEC-160).
    /// </summary>
    public const string StaffUpdate = "staff.update";

    /// <summary>
    /// Approve or reject a staff account created by someone else (STF-09, R-USR-17, DEC-128 (1)); a holder creates
    /// accounts ACTIVE at once.
    /// </summary>
    public const string StaffApprove = "staff.approve";

    /// <summary>Read the activity of a staff account in the caller's manageable scope (STF-13, R-SEC-17, DEC-134 (2)).</summary>
    public const string StaffActivityRead = "staff.activity.read";

    /// <summary>Read the edit form of the business location and change it (LOC-01).</summary>
    public const string BusinessLocationUpdate = "business_location.update";

    /// <summary>Read the brands (PRD-02).</summary>
    public const string BrandRead = "brand.read";

    /// <summary>Create a brand (PRD-02).</summary>
    public const string BrandCreate = "brand.create";

    /// <summary>Rename, retire and restore a brand (PRD-02).</summary>
    public const string BrandUpdate = "brand.update";

    /// <summary>Read the product series (PRD-03).</summary>
    public const string ProductSeriesRead = "product_series.read";

    /// <summary>Create a product series (PRD-03).</summary>
    public const string ProductSeriesCreate = "product_series.create";

    /// <summary>Rename, move to another brand, retire and restore a product series (PRD-03).</summary>
    public const string ProductSeriesUpdate = "product_series.update";

    /// <summary>Read the roles, their permissions and manageable roles, and the permission list (AUT-05).</summary>
    public const string RoleRead = "role.read";

    /// <summary>Create a role (AUT-05).</summary>
    public const string RoleCreate = "role.create";

    /// <summary>Change a role's name, permissions, discount and manageable roles (AUT-05).</summary>
    public const string RoleUpdate = "role.update";

    /// <summary>Delete a role no user holds (AUT-05).</summary>
    public const string RoleDelete = "role.delete";
}
