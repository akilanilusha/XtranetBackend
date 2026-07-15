// Copyright (c) Brock Allen & Dominick Baier. All rights reserved.
// Licensed under the Apache License, Version 2.0. See LICENSE in the project root for license information.

using IdentityModel;
using IdentityService.Infrastructure.Repository;
using IdentityService.Models;
using IdentityService.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using static IdentityService.Models.Permissions;
using static System.Net.Mime.MediaTypeNames;

namespace IdentityService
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

                    // Seed the single bootstrap admin user and its global role assignment
                    SeedTestUsers(userMgr, roleManager, context, config);
                }
            }
        }

        /// <summary>
        /// Seed the single bootstrap system role. All other roles (General Manager,
        /// Front Desk, Accountant, etc.) are created later through the backend by
        /// whoever holds this role — they are not hardcoded here.
        /// </summary>
        private static async System.Threading.Tasks.Task SeedSystemRoles(RoleManager<ApplicationRole> roleManager)
        {
            var systemRoles = new[]
            {
                new ApplicationRole
                {
                    Name = Constants.GlobalAdmin,
                    NormalizedName = "GLOBALADMIN",
                    DisplayName = "Global Administrator",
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
                    if (claim.Type == AppClaims.Permission && !expectedPermissions.Contains(claim.Value))
                    {
                        await roleManager.RemoveClaimAsync(role, claim);
                        Log.Information("Removed revoked permission {Permission} from role {RoleName}", claim.Value, roleName);
                    }
                }

                // Add new permissions
                foreach (var permission in permissions)
                {
                    var hasPermission = currentClaims.Any(c => c.Type == AppClaims.Permission && c.Value == permission);
                    if (!hasPermission)
                    {
                        var claim = new Claim(AppClaims.Permission, permission);
                        await roleManager.AddClaimAsync(role, claim);
                        Log.Debug("Added permission {Permission} to role {RoleName}", permission, roleName);
                    }
                }
            }
        }

        /// <summary>
        /// Get default permissions for system roles. Only GlobalAdmin is seeded —
        /// every other role is created later through the backend, with its own
        /// permission set assigned via POST /v0/rolepermissions/assign.
        /// </summary>
        private static Dictionary<string, string[]> GetDefaultRolePermissions()
        {
            return new Dictionary<string, string[]>
            {
                [Constants.GlobalAdmin] = new[]
                {
                    Permissions.Dashboard.View,

                    Permissions.Users.View,
                    Permissions.Users.Create,
                    Permissions.Users.Edit,
                    Permissions.Users.Deactivate,
                    Permissions.Users.ViewAny,
                    Permissions.Users.CreateAny,
                    Permissions.Users.EditAny,
                    Permissions.Users.DeactivateAny,

                    Permissions.Roles.ViewAny,
                    Permissions.Roles.CreateAny,
                    Permissions.Roles.EditAny,
                    Permissions.Roles.DeactivateAny,

                    Permissions.Tenants.ViewConfig,
                    Permissions.Tenants.Create,
                    Permissions.Tenants.Edit,

                    Permissions.Settings.View,
                    Permissions.Settings.Edit,

                    Permissions.Reports.View,
                    Permissions.Reports.DownloadCsv,

                    Permissions.Permission.View,

                    Permissions.HealthCheck.View,
                },
            };
        }

        /// <summary>
        /// Seed the single bootstrap admin user and assign it the GlobalAdmin
        /// role via a UserTenantRole row with TenantId = null (global/cross-tenant)
        /// — not UserManager.AddToRoleAsync. AspNetUserRoles is no longer the
        /// authorization-relevant assignment mechanism.
        /// </summary>
        private static void SeedTestUsers(UserManager<ApplicationUser> userMgr, RoleManager<ApplicationRole> roleManager, ApplicationDbContext context, IdentityOptions config)
        {
            var xtranetAdmin = userMgr.FindByNameAsync("xtranet-admin").Result;
            if (xtranetAdmin == null)
            {
                try
                {
                    xtranetAdmin = new ApplicationUser
                    {
                        UserName = "xtranet-admin",
                        Email = "xtranet-admin@example.com",
                        EmailConfirmed = true,
                        SystemRole = SystemRole.Platform_Admin,
                    };

                    // TODO: local dev only. Move to IdentityOptions/Key Vault before deployment.
                    var result = userMgr.CreateAsync(xtranetAdmin, "XtranetAdmin@123").Result;
                    if (!result.Succeeded)
                    {
                        throw new Exception(result.Errors.First().Description);
                    }

                    result = userMgr.AddClaimsAsync(xtranetAdmin, new Claim[]{
                        new Claim(JwtClaimTypes.Name, "Xtranet Admin"),
                        new Claim(JwtClaimTypes.GivenName, "Xtranet"),
                        new Claim(JwtClaimTypes.FamilyName, "Admin"),
                    }).Result;

                    if (!result.Succeeded)
                    {
                        throw new Exception(result.Errors.First().Description);
                    }

                    Log.Debug("xtranet-admin created");
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Failed to create account for user xtranet-admin");
                    return;
                }
            }
            else
            {
                Log.Debug("xtranet-admin already exists");
            }

            var globalAdminRole = roleManager.FindByNameAsync(Constants.GlobalAdmin).Result;
            if (globalAdminRole == null)
            {
                Log.Warning("Role {RoleName} not found, cannot assign it to xtranet-admin", Constants.GlobalAdmin);
                return;
            }

            var existingAssignment = context.UserTenantRoles
                .FirstOrDefault(utr => utr.UserId == xtranetAdmin.Id && utr.TenantId == null);

            if (existingAssignment == null)
            {
                context.UserTenantRoles.Add(new UserTenantRole
                {
                    UserId = xtranetAdmin.Id,
                    TenantId = null,
                    RoleId = globalAdminRole.Id,
                });
                context.SaveChanges();
                Log.Information("Assigned role {RoleName} to xtranet-admin (global)", Constants.GlobalAdmin);
            }
            else if (existingAssignment.RoleId != globalAdminRole.Id)
            {
                existingAssignment.RoleId = globalAdminRole.Id;
                context.SaveChanges();
                Log.Information("Updated xtranet-admin's global role assignment to {RoleName}", Constants.GlobalAdmin);
            }
            else
            {
                Log.Debug("xtranet-admin already assigned {RoleName} (global)", Constants.GlobalAdmin);
            }
        }
    }
}