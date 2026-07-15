using IdentityServer4.Models;


namespace IdentityService.Models
{
    /// <summary>
    /// Defines API resources used by Xtranet
    /// </summary>
    public static class XtranetApiResources
    {
        /// <summary>
        /// Define scope controlling access to the Xtranet API
        /// </summary>
        public class Xtranet : ApiResource
        {
            public Xtranet()
            {
                Name = "xtranet";
                DisplayName = "Xtranet API";
                Enabled = true;
                UserClaims.Add(AppClaims.ValidTenants);
                UserClaims.Add(AppClaims.CommerceRole);
                Scopes.Add(XtranetScopes.Xtranet);
            }
        }
    }
}
