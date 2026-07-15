using IdentityServer4.Models;


namespace IdentityService.Models
{
    /// <summary>
    /// Define Xtranet identity resources
    /// </summary>
    public static class XtranetIdentityResources
    {
        /// <summary>
        /// Define Xtranet ID scope with information about user access
        /// </summary>
        public class Xtranet : IdentityResource
        {
            public Xtranet()
            {
                Name = "xtranet-id";
                DisplayName = "Xtranet ID scope";
                Required = true;
                Enabled = true;
                UserClaims.Add(AppClaims.ValidTenants);
                UserClaims.Add(AppClaims.CommerceRole);
            }
        }
    }
}
