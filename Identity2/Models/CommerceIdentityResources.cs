using IdentityServer4.Models;


namespace Identity2.Models
{
    /// <summary>
    /// Define Commerce identity resources
    /// </summary>
    public static class CommerceIdentityResources
    {
        /// <summary>
        /// Define Commerce ID scope with information about user access
        /// </summary>
        public class Commerce : IdentityResource
        {
            public Commerce()
            {
                Name = "commerce-id";
                DisplayName = "Commerce ID scope";
                Required = true;
                Enabled = true;
                UserClaims.Add(CommerceClaims.ValidTenants);
                UserClaims.Add(CommerceClaims.CommerceRole);
            }
        }
    }
}
