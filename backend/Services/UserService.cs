using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    public class UserService : IUserService
    {
        // 為示範使用,使用記憶體集合作為資料來源
        private static readonly List<User> _users = new List<User>();

        public bool CreateUser(RegisterViewModel model)
        {
            if (_users.Any(u => u.Username == model.Username))
                return false;

            var user = new User
            {
                Id = System.Guid.NewGuid(),
                Username = model.Username,
                Email = model.Email,
                // 密碼在真實環境應該加鹽雜湊
                PasswordHash = model.Password
            };
            _users.Add(user);
            return true;
        }

        public User? GetCurrentUser(ClaimsPrincipal principal)
        {
            var username = principal.Identity?.Name;
            return _users.FirstOrDefault(u => u.Username == username);
        }

        public IEnumerable<User> GetAllUsers()
        {
            return _users;
        }
    }
}
