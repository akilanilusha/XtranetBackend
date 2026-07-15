namespace IdentityService.Controllers.Dto.UserManage
{
    public class UserFilterRequest
    {
        /// <summary>
        /// Filter by role name
        /// </summary>
        public string Role { get; set; }

        /// <summary>
        /// Search by username (partial match)
        /// </summary>
        public string UserName { get; set; }

        /// <summary>
        /// Filter by tenant name
        /// </summary>
        public string TenantName { get; set; }

        /// <summary>
        /// Page number (starts from 1)
        /// </summary>
        public int Page { get; set; } = 1;

        /// <summary>
        /// Number of items per page
        /// </summary>
        public int PageSize { get; set; } = 20;
    }
}
