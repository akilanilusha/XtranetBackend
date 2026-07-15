using IdentityService.Controllers.Dto.Permission;
using IdentityService.Infrastructure.Repository;
using IdentityService.Models;
using IdentityService.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public class RolePermissionService : IRolePermissionService
{
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly ApplicationDbContext _context;

    public async Task<List<PermissionResponse>> GetAllPermissionsAsync()
    {
        // Fetch all permissions from DB (replace with your actual data source)
        return await _context.Permissions
    .Where(p => p.IsActive)
    .Select(p => new PermissionResponse
    {
        PermissionKey = p.PermissionKey,
        Description = p.Description,
        Action = p.Action,
        Area = p.Area
    }).ToListAsync();

    }


    public RolePermissionService(RoleManager<ApplicationRole> roleManager, ApplicationDbContext context)
    {
        _roleManager = roleManager;
        _context = context;
    }

    public async Task<List<PermissionGroupDto>> GetPermissionsForRoleAsync(string roleId)
    {
        var role = await _roleManager.FindByIdAsync(roleId);
        if (role == null) return new List<PermissionGroupDto>();

        var roleClaims = await _roleManager.GetClaimsAsync(role);
        var assignedKeys = roleClaims.Select(rc => rc.Value).ToHashSet();

        var allPermissions = await _context.Permissions.Where(p => p.IsActive).ToListAsync();

        var checkboxes = allPermissions.Select(p => new RolePermissionCheckboxDto
        {
            PermissionKey = p.PermissionKey,
            Action = p.Action,
            Description = p.Description,
            Area = p.Area,              // ✅ REQUIRED
            IsAssigned = assignedKeys.Contains(p.PermissionKey)
        }).ToList();


        var grouped = checkboxes
            .GroupBy(p => p.Area)
            .Select(g => new PermissionGroupDto
            {
                Area = g.Key,
                Permissions = g.ToList()
            }).ToList();


        return grouped;
    }

    public async Task AssignPermissionsAsync(AssignPermissionsToRoleDto dto)
    {
        var role = await _roleManager.FindByIdAsync(dto.RoleId);
        if (role == null) throw new Exception("Role not found");

        // CLEAR EXISTING PERMISSIONS
        var roleClaims = await _roleManager.GetClaimsAsync(role);
        // DELETES EVERYTHING
        foreach (var claim in roleClaims.Where(c => c.Type == AppClaims.Permission))
        {
            await _roleManager.RemoveClaimAsync(role, claim);
        }

        // ADDS ONLY WHAT SENT IN JSON
        foreach (var key in dto.PermissionKeys)
        {
            await _roleManager.AddClaimAsync(role, new System.Security.Claims.Claim(AppClaims.Permission, key));
        }
    }


}
