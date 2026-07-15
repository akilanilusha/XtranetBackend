using IdentityServer4;
using IdentityServer4.Models;
using IdentityService.Models;
using System.Collections.Generic;
using System.Linq;


namespace IdentityService
{
    public static class Config
    {
        /// <summary>
        /// Configures OpenID Connect scopes
        /// </summary>
        /// <remarks>
        /// OpenID Connect protects identity resources (aka "scopes").  Claims defined on these scopes will be included
        /// in the identity token issued during auth.  Identity resoruce names must be unique and cannot be duplicated as API
        /// resources.
        /// </remarks>
        /// <seealso cref="https://brockallen.com/2019/02/25/scope-and-claims-design-in-identityserver/"/>
        public static IEnumerable<IdentityResource> IdentityResources =>
            new IdentityResource[]
            {
                new IdentityResources.OpenId(),
                new IdentityResources.Profile(),
                new XtranetIdentityResources.Xtranet(),
            };

        public static IEnumerable<ApiScope> ApiScopes =>
            new ApiScope[]
            {
                new ApiScope(XtranetScopes.Xtranet, "Xtranet service", new[] { AppClaims.ValidTenants, AppClaims.CommerceRole }),
            };

        /// <summary>
        /// Configures OAuth2 scopes
        /// </summary>
        /// <remarks>
        /// OAuth2 protects API resource (aka "scopes").  API resource names must be unique and cannot be duplicated as
        /// identity resources.        
        /// </remarks>
        public static IEnumerable<ApiResource> ApiResources =>
            new ApiResource[]
            {
                new XtranetApiResources.Xtranet(),
            };

        public static IEnumerable<Client> Clients(IdentityOptions config) =>
            new Client[]
            {
                // SPA client
                new Client
                {
                    ClientId = "commerce-management-app",
                    ClientName = "Commerce management app",
                    RequireClientSecret = false,
                    AllowedGrantTypes = GrantTypes.ResourceOwnerPasswordAndClientCredentials,
                    AllowOfflineAccess = true,
                    AllowedCorsOrigins = config.AdminClient.Origin,
                    RequireConsent = false,
                    AllowAccessTokensViaBrowser = true,
                    AuthorizationCodeLifetime = 300,
                    AccessTokenLifetime = 900,
                    RefreshTokenUsage = TokenUsage.OneTimeOnly,
                    RefreshTokenExpiration = TokenExpiration.Absolute,
                    AbsoluteRefreshTokenLifetime = 604800, // 7 days
                    SlidingRefreshTokenLifetime = 0,
                    AlwaysIncludeUserClaimsInIdToken = true,
                    AlwaysSendClientClaims = true,
                    AllowedScopes =
                    {
                        IdentityServerConstants.StandardScopes.OpenId,
                        IdentityServerConstants.StandardScopes.Profile,
                        XtranetScopes.XtranetId,
                        XtranetScopes.Xtranet,
                    },
                },
            };
    }
}
