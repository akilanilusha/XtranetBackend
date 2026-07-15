// Copyright (c) Brock Allen & Dominick Baier. All rights reserved.
// Licensed under the Apache License, Version 2.0. See LICENSE in the project root for license information.

using Identity2.Infrastructure.Repository;
using Identity2.Models;
using Identity2.Models.Entities;
using IdentityModel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using static Identity2.Models.Permissions;
using static System.Net.Mime.MediaTypeNames;

namespace Identity2
{
    public class SeedData
    {
        public static void EnsureSeedData(string connectionString, IdentityOptions config)
        {
            var services = new ServiceCollection();
            services.AddLogging();

            services.AddDbContext<ApplicationDbContext>(options =>
               options.UseSqlServer(connectionString));

            services.AddIdentity<ApplicationUser, ApplicationRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>()
                .AddDefaultTokenProviders();

            using (var serviceProvider = services.BuildServiceProvider())
            {
                using (var scope = serviceProvider.GetRequiredService<IServiceScopeFactory>().CreateScope())
                {
                    var context = scope.ServiceProvider.GetService<ApplicationDbContext>();
                    context.Database.Migrate();

                    var userMgr = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

                    // Seed ONLY system roles (once)
                    SeedSystemRoles(roleManager).Wait();

                    // Seed ONLY default permissions for system roles (once)
                    SeedSystemRolePermissions(roleManager).Wait();

                    // Seed test users (existing logic - keep as-is for backward compatibility)
                    SeedTestUsers(userMgr, config);
                }
            }
        }

        /// <summary>
        /// Seed default system roles from hardcoded definitions
        /// These are the minimum required roles for the system to function
        /// </summary>
        private static async System.Threading.Tasks.Task SeedSystemRoles(RoleManager<ApplicationRole> roleManager)
        {
            var systemRoles = new[]
            {
                new ApplicationRole
                {
                    Name = "GlobalAdmin",
                    NormalizedName = "GLOBALADMIN",
                    DisplayName = "Globla Administrator",
                    Description = "Global administrator with access to all tenants",
                    HierarchyLevel = 0,
                    IsCrossTenant = true,
                    IsAssignable = false,
                    IsActive = true,
                },
                
            };

            foreach (var role in systemRoles)
            {
                try
                {
                    var existingRole = await roleManager.FindByNameAsync(role.Name);
                    if (existingRole == null)
                    {
                        Log.Information("Creating system role: {RoleName} with DisplayName: {DisplayName}, HierarchyLevel: {HierarchyLevel}",
                            role.Name, role.DisplayName, role.HierarchyLevel);

                        var result = await roleManager.CreateAsync(role);

                        if (result.Succeeded)
                        {
                            Log.Information("Successfully created system role: {RoleName}", role.Name);
                        }
                        else
                        {
                            foreach (var error in result.Errors)
                            {
                                Log.Error("Failed to create role {RoleName}. Error Code: {Code}, Description: {Description}",
                                    role.Name, error.Code, error.Description);
                            }
                        }
                    }
                    else
                    {
                        existingRole.DisplayName = role.DisplayName;
                        existingRole.Description = role.Description;
                        existingRole.HierarchyLevel = role.HierarchyLevel;
                        existingRole.IsCrossTenant = role.IsCrossTenant;
                        existingRole.IsAssignable = role.IsAssignable;
                        existingRole.IsActive = role.IsActive;

                        var updateResult = await roleManager.UpdateAsync(existingRole);

                        if (updateResult.Succeeded)
                        {
                            Log.Information("Updated existing system role: {RoleName}", role.Name);
                        }
                        else
                        {
                            Log.Error("Failed to update role {RoleName}. Errors: {Errors}",
                                role.Name, string.Join(", ", updateResult.Errors.Select(e => e.Description)));
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Exception occurred while seeding role {RoleName}", role.Name);
                }
            }
        }

        /// <summary>
        /// Seed default permissions for system roles
        /// </summary>
        private static async System.Threading.Tasks.Task SeedSystemRolePermissions(RoleManager<ApplicationRole> roleManager)
        {
            var rolePermissions = GetDefaultRolePermissions();

            foreach (var (roleName, permissions) in rolePermissions)
            {
                var role = await roleManager.FindByNameAsync(roleName);
                if (role == null)
                {
                    Log.Warning("Role {RoleName} not found, skipping permission seed", roleName);
                    continue;
                }

                var currentClaims = await roleManager.GetClaimsAsync(role);
                var expectedPermissions = permissions.ToHashSet();

                // Remove obsolete/revoked permissions
                foreach (var claim in currentClaims)
                {
                    if (claim.Type == CommerceClaims.Permission && !expectedPermissions.Contains(claim.Value))
                    {
                        await roleManager.RemoveClaimAsync(role, claim);
                        Log.Information("Removed revoked permission {Permission} from role {RoleName}", claim.Value, roleName);
                    }
                }

                // Add new permissions
                foreach (var permission in permissions)
                {
                    var hasPermission = currentClaims.Any(c => c.Type == CommerceClaims.Permission && c.Value == permission);
                    if (!hasPermission)
                    {
                        var claim = new Claim(CommerceClaims.Permission, permission);
                        await roleManager.AddClaimAsync(role, claim);
                        Log.Debug("Added permission {Permission} to role {RoleName}", permission, roleName);
                    }
                }
            }
        }

        /// <summary>
        /// Get default permissions for system roles
        /// </summary>
        private static Dictionary<string, string[]> GetDefaultRolePermissions()
        {
            return new Dictionary<string, string[]>
            {
                [Constants.OneTripAdmin] = new[]
                {
                    Permissions.Users.ViewAny,
                    Permissions.Users.CreateAny,
                    Permissions.Users.EditAny,
                    Permissions.Users.DeactivateAny,
                    Permissions.Users.View,
                    Permissions.Users.Create,
                    Permissions.Users.Edit,
                    Permissions.Users.Deactivate,

                    Permissions.Tenants.ViewConfig,
                    Permissions.Tenants.Create,
                    Permissions.Tenants.Edit,

                    Permissions.Accounts.Switch,

                    Permissions.Roles.ViewAny,
                    Permissions.Roles.CreateAny,
                    Permissions.Roles.EditAny,
                    Permissions.Roles.DeactivateAny,
                    Permissions.HealthCheck.View,


                },
                
            };
        }

        /// <summary>
        /// Seed test users (keep existing for backward compatibility)
        /// </summary>
        private static void SeedTestUsers(UserManager<ApplicationUser> userMgr, IdentityOptions config)
        {
            var onetripdev = userMgr.FindByNameAsync("onetripdev").Result;
            if (onetripdev == null)
            {
                try
                {
                    onetripdev = new ApplicationUser
                    {
                        UserName = "onetripdev",
                        Email = "onetripdev@gmail.com",
                        EmailConfirmed = true,
                    };
                    var result = userMgr.CreateAsync(onetripdev, "oneTripDev@12").Result;
                    if (!result.Succeeded)
                    {
                        throw new Exception(result.Errors.First().Description);
                    }

                    result = userMgr.AddClaimsAsync(onetripdev, new Claim[]{
                    new Claim(JwtClaimTypes.Name, "Alice Smith"),
                    new Claim(JwtClaimTypes.GivenName, "Alice"),
                    new Claim(JwtClaimTypes.FamilyName, "Smith"),
                    new Claim(CommerceClaims.CommerceRole, Constants.OneTripAdmin),
                    new Claim(CommerceClaims.ValidTenants, @"[""0000d16e-23d3-4fd3-aeed-0d234d790100"",""97aa1e21-488f-45e3-8a53-0979a3972ab8"",""728a5e9f-eb31-4fe9-8bba-492ae6b3e392""]"),
                    new Claim(CommerceClaims.ValidTenantNames, "Testing"),
                    }).Result;

                    if (!result.Succeeded)
                    {
                        throw new Exception(result.Errors.First().Description);
                    }

                    result = userMgr.AddToRoleAsync(onetripdev, Constants.OneTripAdmin).Result;

                    if (!result.Succeeded)
                    {
                        throw new Exception(result.Errors.First().Description);
                    }
                    Log.Debug("onetripdev created");
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Failed to create account for user onetripdev");
                }
            }
            else
            {
                Log.Debug("onetripdev already exists");
            }

            var alice = userMgr.FindByNameAsync("alice").Result;
            if (alice == null)
            {
                try
                {
                    alice = new ApplicationUser
                    {
                        UserName = "alice",
                        Email = "AliceSmith@email.com",
                        EmailConfirmed = true,
                    };
                    //config.PasswordAlice
                    var result = userMgr.CreateAsync(alice, config.PasswordAlice).Result;
                    if (!result.Succeeded)
                    {
                        throw new Exception(result.Errors.First().Description);
                    }

                    result = userMgr.AddClaimsAsync(alice, new Claim[]{
                    new Claim(JwtClaimTypes.Name, "Alice Smith"),
                    new Claim(JwtClaimTypes.GivenName, "Alice"),
                    new Claim(JwtClaimTypes.FamilyName, "Smith"),
                    new Claim(JwtClaimTypes.WebSite, "http://alice.com"),
                    new Claim(CommerceClaims.CommerceRole, Constants.Admin),
                    new Claim(CommerceClaims.ValidTenants, @"[""76C3013B-E0E6-47C5-94D4-EF87320280E3"",""0BF2B7EF-4167-40FA-9682-C6F56947EA15"",""4244A16D-B576-4A76-88B5-2B912E7E9C0B"", ""1129D16E-23D3-4FD3-AEED-0D234D790143""]"),
                }).Result;
                    if (!result.Succeeded)
                    {
                        throw new Exception(result.Errors.First().Description);
                    }
                    Log.Debug("alice created");
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Failed to create account for user alice");
                }
            }
            else
            {
                Log.Debug("alice already exists");
            }

            var bob = userMgr.FindByNameAsync("bob").Result;
            if (bob == null)
            {
                try
                {
                    bob = new ApplicationUser
                    {
                        UserName = "bob",
                        Email = "BobSmith@email.com",
                        EmailConfirmed = true
                    };
                    var result = userMgr.CreateAsync(bob, "Test@123").Result;
                    if (!result.Succeeded)
                    {
                        throw new Exception(result.Errors.First().Description);
                    }

                    result = userMgr.AddClaimsAsync(bob, new Claim[]{
                    new Claim(JwtClaimTypes.Name, "Bob Smith"),
                    new Claim(JwtClaimTypes.GivenName, "Bob"),
                    new Claim(JwtClaimTypes.FamilyName, "Smith"),
                    new Claim(JwtClaimTypes.WebSite, "http://bob.com"),
                    new Claim(CommerceClaims.CommerceRole, Constants.Admin),
                    new Claim(CommerceClaims.ValidTenants, @"[""76C3013B-E0E6-47C5-94D4-EF87320280E3""]"),
                }).Result;
                    if (!result.Succeeded)
                    {
                        throw new Exception(result.Errors.First().Description);
                    }
                    Log.Debug("bob created");
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Failed to create account for user bob");
                }
            }
            else
            {
                Log.Debug("bob already exists");
            }

            var hrs = userMgr.FindByNameAsync("hrs").Result;
            if (hrs == null)
            {
                try
                {
                    hrs = new ApplicationUser
                    {
                        UserName = "hrs",
                        Email = "hrs@example.com",
                        EmailConfirmed = true
                    };
                    //config.PasswordHurtigrutenSvalbard
                    var result = userMgr.CreateAsync(hrs, "Test@123").Result;
                    if (!result.Succeeded)
                    {
                        throw new Exception(result.Errors.First().Description);
                    }

                    result = userMgr.AddClaimsAsync(hrs, new Claim[]{
                    new Claim(JwtClaimTypes.Name, "Hurtigruten Svalbard"),
                    new Claim(JwtClaimTypes.GivenName, "Ola"),
                    new Claim(JwtClaimTypes.FamilyName, "Nordmann"),
                    new Claim(JwtClaimTypes.WebSite, "https://hurtigrutensvalbard.com"),
                    new Claim(CommerceClaims.CommerceRole, Constants.Admin),
                    new Claim(CommerceClaims.ValidTenants, @"[""96E168F9-8984-4158-BAD0-402DD3D3ED06""]"),
                }).Result;
                    if (!result.Succeeded)
                    {
                        throw new Exception(result.Errors.First().Description);
                    }
                    Log.Debug("hrs created");
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Failed to create account for user hrs");
                }
            }
            else
            {
                Log.Debug("hrs already exists");
            }

            var booknordics = userMgr.FindByNameAsync("booknordics").Result;
            if (booknordics == null)
            {
                try
                {
                    booknordics = new ApplicationUser
                    {
                        UserName = "booknordics",
                        Email = "commerceops@cenium.com",
                        EmailConfirmed = true
                    };
                    var result = userMgr.CreateAsync(booknordics, config.PasswordBooknordics).Result;
                    if (!result.Succeeded)
                    {
                        throw new Exception(result.Errors.First().Description);
                    }

                    result = userMgr.AddClaimsAsync(booknordics, new Claim[]{
                    new Claim(JwtClaimTypes.Name, "Booknordics"),
                    new Claim(JwtClaimTypes.GivenName, "Ola"),
                    new Claim(JwtClaimTypes.FamilyName, "Nordmann"),
                    new Claim(JwtClaimTypes.WebSite, "https://booknordics.com"),
                    new Claim(CommerceClaims.ValidTenants, @"[""BB3D369C-6DC4-407C-AF27-8888B550DC6C"", ""72178F25-B30C-4AA2-8840-964AF3D593B8"", ""97AA1E21-488F-45E3-8A53-0979A3972AB8""]"),
                    new Claim(CommerceClaims.CommerceRole, Constants.Admin),

                }).Result;
                    if (!result.Succeeded)
                    {
                        throw new Exception(result.Errors.First().Description);
                    }
                    Log.Debug("booknordics created");
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Failed to create account for user booknordics");
                }
            }
            else
            {
                Log.Debug("booknordics already exists");
            }

            var booksl = userMgr.FindByNameAsync("booksl").Result;
            if (booksl == null)
            {
                try
                {
                    booksl = new ApplicationUser
                    {
                        UserName = "booksl",
                        Email = "booksl@creativesoftware.com",
                        EmailConfirmed = true
                    };
                    var result = userMgr.CreateAsync(booksl, config.PasswordBooksl).Result;
                    if (!result.Succeeded)
                    {
                        throw new Exception(result.Errors.First().Description);
                    }

                    result = userMgr.AddClaimsAsync(booksl, new Claim[]{
                    new Claim(JwtClaimTypes.Name, "Booksl"),
                    new Claim(JwtClaimTypes.GivenName, "BookSL"),
                    new Claim(JwtClaimTypes.FamilyName, "BookSL"),
                    new Claim(JwtClaimTypes.WebSite, "https://booksrilanka.com"),
                    new Claim(CommerceClaims.ValidTenants, @"[""728A5E9F-EB31-4FE9-8BBA-492AE6B3E392""]"),
                    new Claim(CommerceClaims.CommerceRole, Constants.Admin),

                }).Result;
                    if (!result.Succeeded)
                    {
                        throw new Exception(result.Errors.First().Description);
                    }
                    Log.Debug("booksl created");
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Failed to create account for user booksl");
                }
            }
            else
            {
                Log.Debug("booksl already exists");
            }
        }
    }
}