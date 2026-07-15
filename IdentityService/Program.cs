using Azure.Extensions.AspNetCore.Configuration.Secrets;
using Azure.Identity;
using Azure.Security.KeyVault.Secrets;
using IdentityService.Infrastructure.Repository;
using Microsoft.ApplicationInsights.Extensibility;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using System;
using System.IO;


namespace IdentityService
{
    public static class Program
    {
        private static readonly string ApplicationInsightsConnectionString = "ApplicationInsights:ConnectionString";


        public static int Main(string[] args)
        {
            Log.Logger = new LoggerConfiguration()
                .ReadFrom.Configuration(GetBootstrapLoggerConfiguration())
                .CreateBootstrapLogger();

            try
            {
                Log.Information("Building host...");
                var host = CreateHostBuilder(args).Build();

                using (var scope = host.Services.CreateScope())
                {
                    var services = scope.ServiceProvider;

                    // Run database migrations
                    var db = services.GetRequiredService<ApplicationDbContext>();
                    db.Database.Migrate();

                    // Seed permissions table from Permissions.cs static class
                    try
                    {
                        Log.Information("Seeding permissions table...");
                        var permissionLogger = services.GetRequiredService<ILogger<PermissionSeeder>>();
                        var permissionSeeder = new PermissionSeeder(db, permissionLogger);
                        permissionSeeder.SeedPermissionsAsync().Wait();
                        Log.Information("Done seeding permissions table.");
                    }
                    catch (Exception ex)
                    {
                        Log.Error(ex, "An error occurred while seeding permissions");
                        // Don't throw - allow application to continue even if seeding fails
                    }
                }

                // This always seeds the database but checks to not overwrite entries already existing in the db
                Log.Information("Seeding database...");
                var config = host.Services.GetRequiredService<IConfiguration>();
                var identityConfig = config.GetSection(IdentityOptions.Identity).Get<IdentityOptions>();
                var connectionString = identityConfig.ConnectionString;
                SeedData.EnsureSeedData(connectionString, identityConfig);
                Log.Information("Done seeding database.");

                Log.Information("Starting host...");
                host.Run();
                return 0;
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "Host terminated unexpectedly.");
                return 1;
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }


        private static IHostBuilder CreateHostBuilder(string[] args)
        {
            Log.Information("Configuring web host ...");

            return Host
                .CreateDefaultBuilder(args)
                .ConfigureAppConfiguration((context, builder) =>
                {
                    Log.Information("Configuring app configuration IConfiguration ...");
                    var builtConfig = builder.Build();
                    AddCustomAzureKeyVault(builder, builtConfig);
                })
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder.CaptureStartupErrors(true)
                              .UseStartup<Startup>();
                })
                .UseSerilog((context, loggerConfig) =>
                {
                    Log.Information("Configuring Serilog ...");
                    var connectionString = context.Configuration.GetValue(ApplicationInsightsConnectionString, string.Empty);
                    loggerConfig
                        .ReadFrom.Configuration(context.Configuration)
                        .WriteTo.ApplicationInsights(new TelemetryConfiguration { ConnectionString = connectionString }, TelemetryConverter.Traces);
                });
        }


        private static IConfiguration GetBootstrapLoggerConfiguration()
        {
            var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");

            var builder = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json", false, true)
                .AddJsonFile($"appsettings.{environment}.json", true, true);
            return builder.Build();
        }


        public static void AddCustomAzureKeyVault(IConfigurationBuilder configurationBuilder, IConfiguration config)
        {
            if (config.GetValue("UseVault", true))
            {
                var keyVaultName = config["KeyVaultName"];
                var keyVaultUri = new Uri($"https://{keyVaultName}.vault.azure.net/");
                var clientId = config["AzureAdApplication"];
                var clientSecret = config["AzureAdPassword"];
                var tenantId = config["AzureAccountTenantId"];

                Log.Information("Using Azure Key Vault {AzureKeyVault}", keyVaultName);

                if (string.IsNullOrWhiteSpace(keyVaultName) || string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
                {
                    Log.Fatal("Missing configuration for accessing Azure Key Vault. Configuration settings KeyVaultName, AzureAdApplication, and AzureAdPassword must be set. Disable Key Vault by setting UseVault to false.");
                    throw new Exception("Cannot configure Azure Key Vault.");
                }

                if (string.IsNullOrWhiteSpace(tenantId))
                {
                    Log.Fatal("Tenant id cannot be null.");
                    throw new ArgumentNullException(nameof(tenantId), "Tenant id cannot be null.");
                }

                var clientSecretCredential = new ClientSecretCredential(tenantId, clientId, clientSecret);
                var secretClient = new SecretClient(keyVaultUri, clientSecretCredential);

                configurationBuilder.AddAzureKeyVault(secretClient, new KeyVaultSecretManager());
            }
        }


    }
}
