namespace IdentityService.Models.Entities
{
    /// <summary>
    /// Coarse, platform-level category for a user (distinct from the per-tenant
    /// operational role assigned via UserTenantRole). Not yet wired onto
    /// ApplicationUser — this is the prerequisite type for that future column.
    /// </summary>
    public enum SystemRole
    {
        Platform_Admin,
        Accomm_Owner,
        Activity_Owner,
        Business_Staff,
    }
}
