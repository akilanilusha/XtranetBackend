using IdentityService.Models;
using IdentityService.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;


namespace IdentityService.Infrastructure.Repository
{
    public class PermissionSeeder
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<PermissionSeeder> _logger;

        public PermissionSeeder(ApplicationDbContext context, ILogger<PermissionSeeder> logger)
        {
            _context = context;
            _logger = logger;
        }

        // Seeds all permissions from the Permissions.cs static class into the database
        public async Task SeedPermissionsAsync()
        {
            _logger.LogInformation("Starting permission seeding...");

            var permissions = ExtractPermissionsFromStaticClass();
            var validPermissionKeys = permissions.Select(p => p.PermissionKey).ToHashSet();

            // Remove obsolete permissions from the database
            var obsoleteDbPermissions = await _context.Permissions
                .Where(p => !validPermissionKeys.Contains(p.PermissionKey))
                .ToListAsync();

            if (obsoleteDbPermissions.Any())
            {
                _logger.LogInformation("Removing {Count} obsolete permissions from database...", obsoleteDbPermissions.Count);
                _context.Permissions.RemoveRange(obsoleteDbPermissions);
            }

            // Add new permissions
            foreach (var permission in permissions)
            {
                var exists = await _context.Permissions
                    .AnyAsync(p => p.PermissionKey == permission.PermissionKey);

                if (!exists)
                {
                    _context.Permissions.Add(permission);
                    _logger.LogDebug("Adding permission: {PermissionKey} ({Area}.{Action})",
                        permission.PermissionKey, permission.Area, permission.Action);
                }
            }

            var saved = await _context.SaveChangesAsync();
            _logger.LogInformation("Permission seeding completed. {Count} changes saved.", saved);
        }

        // Extracts all permission constants from the Permissions static class using reflection
        private List<Permission> ExtractPermissionsFromStaticClass()
        {
            var permissions = new List<Permission>();
            var permissionsType = typeof(Permissions);

            // Get all nested classes (Dashboard, OrderManagement, Users, etc.)
            var nestedClasses = permissionsType.GetNestedTypes(BindingFlags.Public | BindingFlags.Static);

            foreach (var nestedClass in nestedClasses)
            {
                var areaName = nestedClass.Name; // e.g., "OrderManagement"

                // Get all const string fields in the nested class
                var fields = nestedClass.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
                    .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(string));

                foreach (var field in fields)
                {
                    var permissionKey = field.GetValue(null)?.ToString(); // e.g., "permissions.order_manage.view"
                    var actionName = field.Name; // e.g., "View"

                    if (!string.IsNullOrEmpty(permissionKey))
                    {
                        permissions.Add(new Permission
                        {
                            PermissionKey = permissionKey,
                            Area = areaName,
                            Action = actionName,
                            Description = GenerateDescription(areaName, actionName),
                            CreatedAt = DateTime.UtcNow
                        });
                    }
                }
            }

            return permissions;
        }

        // Generates a human-readable description for a permission
        private string GenerateDescription(string area, string action)
        {
            // Convert PascalCase to readable text
            var readableArea = SplitCamelCase(area);
            var readableAction = action.ToLower();

            return action switch
            {
                "View" => $"View {readableArea} data",
                "ViewAny" => $"View {readableArea} across all tenants",
                "Create" => $"Create new {readableArea}",
                "CreateAny" => $"Create {readableArea} in any tenant",
                "Edit" => $"Edit {readableArea}",
                "EditAny" => $"Edit {readableArea} in any tenant",
                "Delete" => $"Delete {readableArea}",
                "Deactivate" => $"Deactivate {readableArea}",
                "DeactivateAny" => $"Deactivate {readableArea} in any tenant",
                "DownloadCsv" => $"Download {readableArea} as CSV",
                "Import" => $"Import {readableArea} data",
                "Configure" => $"Configure {readableArea} settings",
                "Process" => $"Process {readableArea}",
                "Cancel" => $"Cancel {readableArea}",
                "AvailabilitySearch" => $"Search {readableArea} availability",
                _ => $"{action} {readableArea}"
            };
        }

        // Converts PascalCase to space-separated words
        private string SplitCamelCase(string input)
        {
            return System.Text.RegularExpressions.Regex.Replace(input, "(\\B[A-Z])", " $1");
        }
    }
}
