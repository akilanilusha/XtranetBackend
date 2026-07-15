using Identity2.Models;
using IdentityServer4;
using IdentityServer4.Models;
using System.Collections.Generic;
using System.Linq;


namespace Identity2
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
                new CommerceIdentityResources.Commerce(),
            };

        public static IEnumerable<ApiScope> ApiScopes =>
            new ApiScope[]
            {
                new ApiScope(CommerceScopes.Commerce, "Commerce service", new[] { CommerceClaims.ValidTenants, CommerceClaims.CommerceRole }),
                new ApiScope(CommerceScopes.ChoiceECommerce, "Choice eCommerce Service"),
                new ApiScope(CommerceScopes.Orders, "Order Service"),
                new ApiScope(CommerceScopes.Content, "Content"),
                new ApiScope(CommerceScopes.Trip, "Trip", new[] { CommerceClaims.ValidTenants, CommerceClaims.CommerceRole }),
                new ApiScope(CommerceScopes.AiService, "AI Service", new[] { CommerceClaims.ValidTenants, CommerceClaims.CommerceRole })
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
                new CommerceApiResources.Commerce(),
                new CommerceApiResources.Orders(),
                new CommerceApiResources.ChoiceECommerce(),
                new CommerceApiResources.Content(),
                new CommerceApiResources.Trip(),
                new ApiResource(CommerceScopes.AiService, "AI Service API")
                {
                    Scopes = { CommerceScopes.AiService }
                }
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
                        CommerceScopes.CommerceId,
                        CommerceScopes.Commerce,
                        CommerceScopes.Orders,
                        CommerceScopes.Content,
                        CommerceScopes.AiService,
                    },
                },

                // Postman
                new Client
                {
                    ClientId = "postman",
                    ClientName = "Postman",
                    RequireClientSecret = false,
                    AllowedGrantTypes = GrantTypes.Code,
                    AllowOfflineAccess = true,
                    RequirePkce = false,
                    RedirectUris = {
                        "https://oauth.pstmn.io/v1/callback",
                    },
                    AllowedScopes =
                    {
                        IdentityServerConstants.StandardScopes.OpenId,
                        IdentityServerConstants.StandardScopes.Profile,
                        CommerceScopes.Commerce,
                        CommerceScopes.Orders,
                        CommerceScopes.Content,
                        CommerceScopes.Trip,
                    },
                    /* Keep this for Local long time imports */
                   //AccessTokenLifetime = 14400, //4 hours
                   //Identity token life time is 7200 seconds (2 hour)
                   // IdentityTokenLifetime = 14400
                },

                // Swagger client - Commerce
                new Client
                {
                    ClientId = "commerceswaggerui",
                    ClientName = "Commerce Swagger UI",
                    AllowedGrantTypes = GrantTypes.Implicit,
                    AllowAccessTokensViaBrowser = true,
                    RedirectUris =
                    {
                        "http://localhost:5210/swagger/oauth2-redirect.html",
                        "https://aks.nordicadventuregroup.com/commerce/swagger/oauth2-redirect.html"
                    },
                    PostLogoutRedirectUris =
                    {
                        "http://localhost:5210/swagger/index.html",
                        "https://aks.nordicadventuregroup.com/commerce/swagger/index.html"
                    },
                    AllowedScopes =
                    {
                        IdentityServerConstants.StandardScopes.OpenId,
                        CommerceScopes.Commerce,
                    }
                },

                // Swagger client - Order Management
                new Client
                {
                    ClientId = "ordersswaggerui",
                    ClientName = "OrderManagement Swagger UI",
                    AllowedGrantTypes = GrantTypes.Implicit,
                    AllowAccessTokensViaBrowser = true,
                    RedirectUris = {
                        $"http://localhost:5240/swagger/oauth2-redirect.html"
                    },
                    PostLogoutRedirectUris = {
                        $"http://localhost:5240/swagger/index.html"
                    },
                    AllowedScopes =
                    {
                        IdentityServerConstants.StandardScopes.OpenId,
                        CommerceScopes.Orders,
                    }
                },

                // Swagger client - Content
                new Client
                {
                    ClientId = "contentswaggerui",
                    ClientName = "Content Swagger UI",
                    AllowedGrantTypes = GrantTypes.Implicit,
                    AllowAccessTokensViaBrowser = true,
                    RedirectUris = {
                        $"http://localhost:5250/swagger/oauth2-redirect.html"
                    },
                    PostLogoutRedirectUris = {
                        $"http://localhost:5250/swagger/index.html"
                    },
                    AllowedScopes =
                    {
                        IdentityServerConstants.StandardScopes.OpenId,
                        CommerceScopes.Content,
                        CommerceScopes.Commerce,
                    }
                },
                
                // Swagger client - Trip.com
                new Client
                {
                    ClientId = "tripswaggerui",
                    ClientName = "Trip Swagger UI",
                    AllowedGrantTypes = GrantTypes.Implicit,
                    AllowAccessTokensViaBrowser = true,
                    RedirectUris = {
                        $"http://localhost:5252/swagger/oauth2-redirect.html"
                    },
                    PostLogoutRedirectUris = {
                        $"http://localhost:5252/swagger/index.html"
                    },
                    AllowedScopes =
                    {
                       IdentityServerConstants.StandardScopes.OpenId,
                       CommerceScopes.Trip,
                       CommerceScopes.Commerce,
                    }
                },
                
                // Swagger client - AI Service
                new Client
                {
                    ClientId = "aiserviceswaggerui",
                    ClientName = "AI Service Swagger UI",
                    AllowedGrantTypes = GrantTypes.Implicit,
                    AllowAccessTokensViaBrowser = true,
                    RedirectUris = {
                        $"http://localhost:5090/swagger/oauth2-redirect.html"
                    },
                    PostLogoutRedirectUris = {
                        $"http://localhost:5090/swagger/index.html"
                    },
                    AllowedScopes =
                    {
                       IdentityServerConstants.StandardScopes.OpenId,
                       CommerceScopes.AiService,
                       CommerceScopes.Commerce,
                    }
                },

                // Azure API Management client
                new Client
                {
                    ClientId = "apimanagement",
                    ClientName = "Azure API Management",
                    AllowAccessTokensViaBrowser = true,
                    AllowedGrantTypes = GrantTypes.ImplicitAndClientCredentials,
                    ClientSecrets = config.ApiManagerSecret.Select(s => new Secret(s.Sha256())).ToList(),
                    RedirectUris = {
                        $"https://portal.cenium.cloud/docs/services/commerce-auth-service/console/oauth2/implicit/callback"
                    },
                    AllowedScopes =
                    {
                        IdentityServerConstants.StandardScopes.OpenId,
                        IdentityServerConstants.StandardScopes.Profile,
                        CommerceScopes.Commerce,
                        CommerceScopes.ChoiceECommerce,
                        CommerceScopes.Orders,
                        CommerceScopes.Content,
                        CommerceScopes.Trip,
                    },
                    AllowOfflineAccess = true
                },
            };
    }
}
