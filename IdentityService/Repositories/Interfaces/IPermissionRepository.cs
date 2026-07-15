using IdentityService.Models.Entities;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace IdentityService.Repositories.Interfaces
{
    public interface IPermissionRepository
    {
        Task<List<Permission>> GetAllAsync();
        Task<List<Permission>> GetByAreaAsync(string area);
        Task<Permission> GetByKeyAsync(string permissionKey);
        Task<List<string>> GetUniqueAreasAsync();

        Task<List<string>> GetUserPermissionsAsync(string userId);


    }
}