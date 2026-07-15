using Identity2.Authorization;
using Identity2.Authorization;
using Identity2.Infrastructure.Auth;
using Identity2.Infrastructure.Auth;
using Identity2.Infrastructure.Repository;
using Identity2.Infrastructure.Repository;
using Identity2.Models.Entities;
using Identity2.Models.Entities;
using Identity2.Repositories;
using Identity2.Repositories;
using Identity2.Repositories.Interfaces;
using Identity2.Repositories.Interfaces;
using Identity2.Services;
using Identity2.Services;
using Identity2.Services.Interfaces;
using Identity2.Services.Interfaces;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog;
using System;
using System;
using System.Linq;
using System.Linq;
using System.Threading.Tasks;
using System.Threading.Tasks;

namespace Identity2
{
    public class Startup
    {
        public IWebHostEnvironment Environment { get; }
        public IConfiguration Configuration { get; }

        readonly string allowSpecificOrigins = "_allowSpecificOrigins";

        public Startup(IWebHostEnvironment environment, IConfiguration configuration)
        {
            Environment = environment;
            Configuration = configuration;
        }

        public void ConfigureServices(IServiceCollection services)
        {
            System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler.DefaultInboundClaimTypeMap.Clear();
            var identityOptions = Configuration.GetSection(IdentityOptions.Identity).Get<IdentityOptions>();
            if (!identityOptions.ApiManagerSecret.Any())
            {
                Log.Warning("Configuration does not contain any secret for authorizing the API Manager");
            }

            services.Configure<IdentityOptions>(Configuration.GetSection(IdentityOptions.Identity));

            services.Configure<DataProtectionTokenProviderOptions>(options =>
                options.TokenLifespan = TimeSpan.FromHours(3)); // Password reset token lifespan


            // Add both MVC (for existing views) and API controllers (for React endpoints)
            services.AddControllersWithViews(); // For existing MVC login views
            services.AddControllers(); // For new API endpoints

            services.AddMemoryCache();

            services.AddHttpContextAccessor();

            services.AddSingleton<IEmailService, EmailService>();

            services.Configure<IdentityOptions>(Configuration.GetSection(IdentityOptions.Identity));

            services.AddHttpClient<IUserService, UserService>((sp, client) =>
            {
                var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<IdentityOptions>>().Value;
                client.BaseAddress = new Uri(options.CommerceUrl);
            });

            services.AddScoped<IAuthenticationTokenService, AuthenticationTokenService>();
            services.AddScoped<IPasswordService, PasswordService>();
            services.AddScoped<IUrlTokenService, UrlTokenService>();
            services.AddScoped<IEmailVerificationService, EmailVerificationService>();
            services.AddScoped<IPermissionService, PermissionService>();
            services.AddScoped<IRoleManagementService, RoleManagementService>();
            services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
            services.AddScoped<IAuthorizationHandler, LocalPermissionHandler>();
            services.AddScoped<IPermissionChecker, PermissionChecker>();
            services.AddScoped<IUserContextProvider, UserContextProvider>();

            services.AddScoped<IRoleRepository, RoleRepository>();
            services.AddScoped<IUserRepository, UserRepository>();

            services.AddScoped<IPermissionRepository, PermissionRepository>();
            services.AddScoped<IRolePermissionService, RolePermissionService>();


            // Database
            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(identityOptions.ConnectionString,
                    sqlServerOptionsAction: sqlOptions =>
                    {
                        sqlOptions.CommandTimeout(Constants.dbTimeout);
                        sqlOptions.EnableRetryOnFailure(
                            maxRetryCount: Constants.dbRetryCount,
                            maxRetryDelay: TimeSpan.FromSeconds(Constants.dbTimeout),
                            errorNumbersToAdd: null);
                    }));

            // Identity
            services.AddIdentity<ApplicationUser, ApplicationRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>()
                .AddRoles<ApplicationRole>()
                .AddDefaultTokenProviders();

            // Create a helper method for cookie events to avoid duplication
            Action<CookieAuthenticationOptions> configureCookieEvents = options =>
            {
                // Configure events to handle API requests differently
                options.Events.OnRedirectToLogin = context =>
                {
                    // Check if this is an API request (starts with /v0/auth)
                    if (context.Request.Path.StartsWithSegments("/v0"))
                    {
                        context.Response.StatusCode = 401;
                        return Task.CompletedTask;
                    }

                    // For non-API requests, use default redirect behavior
                    context.Response.Redirect(context.RedirectUri);
                    return Task.CompletedTask;
                };

                options.Events.OnRedirectToAccessDenied = context =>
                {
                    // Check if this is an API request
                    if (context.Request.Path.StartsWithSegments("/v0"))
                    {
                        context.Response.StatusCode = 403;
                        return Task.CompletedTask;
                    }

                    // For non-API requests, use default redirect behavior
                    context.Response.Redirect(context.RedirectUri);
                    return Task.CompletedTask;
                };
            };

            // Cookie Authentication (original flow)
            services.AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            })
            .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
            {
                options.Cookie.Name = "identityserver_cookie";
                options.Cookie.HttpOnly = true;
                options.SlidingExpiration = true;
                options.ExpireTimeSpan = TimeSpan.FromDays(30);

                // Apply the custom events
                configureCookieEvents(options);
            })

            .AddPolicyScheme("Bearer", "Bearer or Cookie", options =>
            {
                // If the request carries an Authorization: Bearer <token> header,
                // delegate to the real JWT handler; otherwise fall back to Cookie.
                options.ForwardDefaultSelector = context =>
                {
                    var authHeader = context.Request.Headers["Authorization"].FirstOrDefault();
                    if (authHeader?.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) == true)
                        return "JwtBearer";

                    return CookieAuthenticationDefaults.AuthenticationScheme;
                };
            })

            .AddJwtBearer("JwtBearer", options =>
            {
                // CHANGE 1: Read the Authority URL from configuration
                // In Dev, this will be "http://localhost:80"
                // In Prod, this will be "https://identity.onetrip.com"
                options.Authority = Configuration["IdentityServer:Authority"];

                options.RequireHttpsMetadata = false;
                options.MapInboundClaims = false;

                // Optional: Keep these logs to help you debug future issues
                options.Events = new Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerEvents
                {
                    OnAuthenticationFailed = context =>
                    {
                        Console.WriteLine("!!! AUTHENTICATION FAILED !!!");
                        Console.WriteLine($"Exception: {context.Exception.Message}");
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = context =>
                    {
                        // Only log success if needed to reduce noise
                        Console.WriteLine(">>> TOKEN VALIDATED SUCCESSFULLY <<<");
                        return Task.CompletedTask;
                    }
                };

                options.TokenValidationParameters = new Microsoft.IdentityModel.Tokens.TokenValidationParameters
                {
                    // CHANGE 2: Read the Strict Mode setting from configuration
                    // In Dev, this reads "false" (allowing the Docker bypass)
                    // In Prod, this reads "true" (enforcing security)
                    ValidateIssuer = bool.Parse(Configuration["IdentityServer:ValidateIssuer"] ?? "true"),

                    ValidateAudience = false,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero
                };
            });

            services.AddAuthorization(options =>
            {
                // ==============================================================================
                // 1. ACCOUNTS
                // ==============================================================================
                options.AddPolicy(PolicyConstants.CanSwitchAccounts, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.AccountsSwitch)));

                // ==============================================================================
                // 2. ADAPTERS
                // ==============================================================================
                options.AddPolicy(PolicyConstants.CanActiveStatusAdapters, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.AdaptersActiveStatus)));

                options.AddPolicy(PolicyConstants.CanConfigureAdapters, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.AdaptersConfigure)));

                options.AddPolicy(PolicyConstants.CanEditAdapters, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.AdaptersEdit)));

                options.AddPolicy(PolicyConstants.CanSyncAdapters, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.AdaptersSync)));

                options.AddPolicy(PolicyConstants.CanViewAdapters, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.AdaptersView)));

                // ==============================================================================
                // 3. ATTRIBUTES
                // ==============================================================================
                options.AddPolicy(PolicyConstants.CanCreateAttributes, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.AttributesCreate)));

                options.AddPolicy(PolicyConstants.CanDeleteAttributes, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.AttributesDelete)));

                options.AddPolicy(PolicyConstants.CanEditAttributes, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.AttributesEdit)));

                options.AddPolicy(PolicyConstants.CanViewAttributes, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.AttributesView)));

                // ==============================================================================
                // 4. COMMERCE (Availability)
                // ==============================================================================
                options.AddPolicy(PolicyConstants.CanSearchAvailability, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.AvailabilitySearch)));

                // ==============================================================================
                // 5. CANCELLATION REQUESTS
                // ==============================================================================
                options.AddPolicy(PolicyConstants.CanCreateCancellationRequests, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.CancellationRequestsCreate)));

                options.AddPolicy(PolicyConstants.CanDeleteCancellationRequests, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.CancellationRequestsDelete)));

                options.AddPolicy(PolicyConstants.CanEditCancellationRequests, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.CancellationRequestsEdit)));

                options.AddPolicy(PolicyConstants.CanViewCancellationRequests, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.CancellationRequestsView)));

                // ==============================================================================
                // 6. DASHBOARD
                // ==============================================================================
                options.AddPolicy(PolicyConstants.CanViewDashboard, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.DashboardView)));

                // ==============================================================================
                // 6. NEW ORDERS
                // ==============================================================================
                options.AddPolicy(PolicyConstants.CanCreateNewOrders, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.NewOrdersCreate)));

                options.AddPolicy(PolicyConstants.CanViewNewOrders, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.NewOrdersView)));

                // ==============================================================================
                // 7. ORDER MANAGEMENT
                // ==============================================================================
                options.AddPolicy(PolicyConstants.CanDownloadOrdersCsv, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.OrderManageDownloadCsv)));

                options.AddPolicy(PolicyConstants.CanEditOrders, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.OrderManageEdit)));

                options.AddPolicy(PolicyConstants.CanViewOrders, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.OrderManageView)));

                // ==============================================================================
                // 8. PRODUCT CATEGORIES
                // ==============================================================================
                options.AddPolicy(PolicyConstants.CanDownloadProductCategoriesCsv, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.ProductCategoriesDownloadCsv)));

                options.AddPolicy(PolicyConstants.CanEditProductCategories, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.ProductCategoriesEdit)));

                options.AddPolicy(PolicyConstants.CanViewProductCategories, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.ProductCategoriesView)));

                // ==============================================================================
                // 9. PRODUCTS
                // ==============================================================================
                options.AddPolicy(PolicyConstants.CanDownloadProductsCsv, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.ProductsDownloadCsv)));

                options.AddPolicy(PolicyConstants.CanEditProducts, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.ProductsEdit)));

                options.AddPolicy(PolicyConstants.CanImportProducts, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.ProductsImport)));

                options.AddPolicy(PolicyConstants.CanViewProducts, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.ProductsView)));

                // ==============================================================================
                // 10. REPORTS
                // ==============================================================================
                options.AddPolicy(PolicyConstants.CanDownloadReportsCsv, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.ReportsDownloadCsv)));

                options.AddPolicy(PolicyConstants.CanViewReports, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.ReportsView)));

                // ==============================================================================
                // 11. ROLES
                // ==============================================================================

                options.AddPolicy(PolicyConstants.CanCreateRoles, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.RolesCreateAny)));

                options.AddPolicy(PolicyConstants.CanDeactivateRoles, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.RolesDeactivateAny)));

                options.AddPolicy(PolicyConstants.CanEditRoles, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.RolesEditAny)));

                options.AddPolicy(PolicyConstants.CanViewRoles, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.RolesViewAny)));

                // ==============================================================================
                // 12. SETTINGS
                // ==============================================================================
                options.AddPolicy(PolicyConstants.CanEditSettings, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.SettingsEdit)));

                options.AddPolicy(PolicyConstants.CanViewSettings, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.SettingsView)));

                // ==============================================================================
                // 13. SUPPLIERS
                // ==============================================================================
                options.AddPolicy(PolicyConstants.CanCreateSuppliers, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.SuppliersCreate)));

                options.AddPolicy(PolicyConstants.CanDownloadSuppliersCsv, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.SuppliersDownloadCsv)));

                options.AddPolicy(PolicyConstants.CanEditSuppliers, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.SuppliersEdit)));

                options.AddPolicy(PolicyConstants.CanViewSuppliers, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.SuppliersView)));

                // ==============================================================================
                // 14. TENANTS
                // ==============================================================================
                options.AddPolicy(PolicyConstants.CanCreateTenants, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.TenantsCreate)));

                options.AddPolicy(PolicyConstants.CanEditTenants, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.TenantsEdit)));

                options.AddPolicy(PolicyConstants.CanViewTenantsConfig, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.TenantsViewConfig)));

                // ==============================================================================
                // 15. USERS
                // ==============================================================================
                // Note: We register the BASE permission. The handler automatically checks for ".any".
                options.AddPolicy(PolicyConstants.CanCreateUsers, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.UsersCreate)));

                options.AddPolicy(PolicyConstants.CanDeactivateUsers, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.UsersDeactivate)));

                options.AddPolicy(PolicyConstants.CanEditUsers, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.UsersEdit)));

                options.AddPolicy(PolicyConstants.CanViewUsers, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.UsersView)));

                // ==============================================================================
                // 16. HealthCheck
                // ==============================================================================
                options.AddPolicy(PolicyConstants.CanViewHealthCheck, p =>
                    p.AddRequirements(new UnifiedPermissionRequirement(PermissionConstants.HealthCheck)));

            });

            // IdentityServer (original configuration)
            var builder = services.AddIdentityServer(options =>
            {
                options.Events.RaiseErrorEvents = true;
                options.Events.RaiseInformationEvents = true;
                options.Events.RaiseFailureEvents = true;
                options.Events.RaiseSuccessEvents = true;

                options.EmitStaticAudienceClaim = false;
                Log.Information("Using issuer uri = {issuerUri}", identityOptions.IssuerUri);
                options.IssuerUri = identityOptions.IssuerUri;
            })
                .AddInMemoryIdentityResources(Config.IdentityResources)
                .AddInMemoryApiScopes(Config.ApiScopes)
                .AddInMemoryClients(Config.Clients(identityOptions))
                .AddInMemoryApiResources(Config.ApiResources)
                .AddAspNetIdentity<ApplicationUser>();

            // Cookie Policy (for React CORS)
            services.Configure<CookiePolicyOptions>(options =>
            {
                options.MinimumSameSitePolicy = SameSiteMode.Lax;
                options.Secure = Environment.IsDevelopment()
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;
            });



            // Configure all cookie options for cross-origin requests
            // This also applies to IdentityServer cookies
            services.ConfigureAll<CookieAuthenticationOptions>(options =>
                {
                    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                    options.Cookie.SameSite = SameSiteMode.Lax;

                    // Apply the custom events to ALL cookie authentication schemes
                    configureCookieEvents(options);
                });

            // IMPORTANT: Keep developer signing credential (as noted in original)
            // not recommended for production - you need to store your key material somewhere secure
            builder.AddDeveloperSigningCredential();

            services.AddLogging(builder => builder.AddSerilog(dispose: true));

            // CORS (for React frontend)
            services.AddCors(options =>
            {
                options.AddPolicy("DevelopmentCorsPolicy",
                    builder =>
                    {
                        builder
                        .WithOrigins("http://localhost:8000", "http://localhost:3000")
                        .AllowAnyHeader()
                        .AllowCredentials()
                        .AllowAnyMethod();
                    }
                );
            });

            services.AddCors(options =>
            {
                options.AddPolicy(allowSpecificOrigins,
                    builder =>
                    {
                        builder
                        .WithOrigins("https://aks.nordicadventuregroup.com", "https://aks.nordicadventuregroup.com:8000", "https://aks.nordicadventuregroup.com:80")
                        .AllowAnyHeader()
                        .AllowCredentials()
                        .AllowAnyMethod();
                    }
                );
            });
        }

        public void Configure(IApplicationBuilder app, ILogger<Startup> logger)
        {
            if (Environment.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
                app.UseDatabaseErrorPage();
            }

            app.UseCookiePolicy();
            app.UseStaticFiles();

            app.UseRouting();

            if (Environment.IsDevelopment())
            {
                app.UseCors("DevelopmentCorsPolicy");
                logger.LogInformation("Using CORS policy for development environment");
            }
            else
            {
                app.UseCors(allowSpecificOrigins);
                logger.LogInformation("Using CORS policy for production environment");
            }

            // HTTPS scheme override for production (original logic)
            if (!Environment.IsDevelopment())
            {
                logger.LogInformation("Overriding identityserver access scheme to https");
                app.Use((context, next) =>
                {
                    context.Request.Scheme = "https";
                    return next();
                });
            }

            app.UseAuthentication(); // This handles cookie authentication
            app.UseIdentityServer(); // This handles JWT token issuance
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapDefaultControllerRoute(); // For existing MVC controllers
                endpoints.MapControllers(); // For new API controllers
            });
        }
    }
}
