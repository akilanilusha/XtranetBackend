using Microsoft.AspNetCore.Authorization;

namespace IdentityService.Infrastructure.Auth
{
    public class UnifiedPermissionRequirement : IAuthorizationRequirement
    {
        // Use an Array instead of a String
        public string[] PossiblePermissions { get; }

        // Use 'params' to accept multiple arguments
        public UnifiedPermissionRequirement(params string[] permissions)
        {
            PossiblePermissions = permissions;
        }
    }
}