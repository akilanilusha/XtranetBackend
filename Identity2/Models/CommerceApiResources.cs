using IdentityServer4.Models;


namespace Identity2.Models
{
    /// <summary>
    /// Defines API resources used by Commerce
    /// </summary>
    public static class CommerceApiResources
    {
        /// <summary>
        /// Define scope controlling access to the Commerce API
        /// </summary>
        public class Commerce : ApiResource
        {
            public Commerce()
            {
                Name = "commerce";
                DisplayName = "Commerce API";
                Enabled = true;
                UserClaims.Add(CommerceClaims.ValidTenants);
                UserClaims.Add(CommerceClaims.CommerceRole);
                Scopes.Add(CommerceScopes.Commerce);
            }
        }

        /// <summary>
        /// Define scope controlling access to the Order API
        /// </summary>
        public class Orders : ApiResource
        {
            public Orders()
            {
                Name = "ordermanagement";
                DisplayName = "Order API";
                Enabled = true;
                Scopes.Add(CommerceScopes.Orders);
            }
        }



        /// <summary>
        /// Define scope controlling access to the Choice eCommerce API
        /// </summary>
        public class ChoiceECommerce : ApiResource
        {
            public ChoiceECommerce()
            {
                Name = "choiceecommerce";
                DisplayName = "ChoiceECommerce API";
                Enabled = true;
                Scopes.Add(CommerceScopes.ChoiceECommerce);
            }
        }

        /// <summary>
        /// Define scope controlling access to the Content API
        /// </summary>
        public class Content : ApiResource
        {
            public Content()
            {
                Name = "content";
                DisplayName = "Content API";
                Enabled = true;
                Scopes.Add(CommerceScopes.Content);
            }
        }

        /// <summary>
        /// Define scope controlling access to the Trip API
        /// </summary>
        public class Trip : ApiResource
        {
            public Trip()
            {
                Name = "trip";
                DisplayName = "Trip API";
                Enabled = true;
                Scopes.Add(CommerceScopes.Trip);
            }
        }
    }
}
