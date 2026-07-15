using Microsoft.AspNetCore.Identity;

namespace IdentityService.Models.Entities
{
    // Add profile data for application users by adding properties to the ApplicationUser class
    public class ApplicationUser : IdentityUser
    {
        public bool IsActive { get; set; } = true;
        public bool IsDeleted { get; set; } = false;

        /// <summary>
        /// Coarse, platform-level category for this user (Platform_Admin,
        /// Accomm_Owner, Activity_Owner, Business_Staff). Not a source of
        /// fine-grained permissions — those come from the role assigned per
        /// tenant via UserTenantRole.
        /// </summary>
        public SystemRole SystemRole { get; set; }
    }
}
