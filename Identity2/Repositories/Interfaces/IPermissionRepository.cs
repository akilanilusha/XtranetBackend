using Identity2.Models.Entities;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Identity2.Repositories.Interfaces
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