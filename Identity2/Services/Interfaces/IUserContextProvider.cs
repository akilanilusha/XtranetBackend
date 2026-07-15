namespace Identity2.Services.Interfaces
{
    public interface IUserContextProvider
    {
        string GetCurrentUserId();
        string GetCurrentUserRole();
        string GetCurrentUserTenants();
        (string userId, string role, string tenants) GetCurrentUserContext();
    }
}
