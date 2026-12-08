// Repositories/Auth/IUserRepository.cs
using InventoryAPI.Models.Auth;

namespace InventoryAPI.Repositories.Auth
{
    public interface IUserRepository
    {
        Task<User?> GetByUsernameAsync(string username);
        Task<User?> GetByIdAsync(int id);
        Task<User> CreateAsync(User user);
        Task<bool> UsernameExistsAsync(string username);
        Task UpdateLastLoginAsync(int userId);
    }
}