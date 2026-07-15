using Microsoft.AspNetCore.Identity;

namespace Identity2.Models.Entities
{
    // Add profile data for application users by adding properties to the ApplicationUser class
    public class ApplicationUser : IdentityUser
    {
        public bool IsActive { get; set; } = true;
        public bool IsDeleted { get; set; } = false;
    }
}
