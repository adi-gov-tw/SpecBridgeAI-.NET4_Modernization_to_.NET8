using System.Collections.Generic;
using System.Linq;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    public class UserManagementService : IUserManagementService
    {
        private readonly IUserService _userService;

        public UserManagementService(IUserService userService)
        {
            _userService = userService;
        }

        public IEnumerable<UserDto> GetAllUsers()
        {
            return _userService.GetAllUsers()
                .Select(u => new UserDto
                {
                    Id = u.Id,
                    Username = u.Username,
                    Email = u.Email,
                    Roles = new List<string> { "User" } // 簡化示例
                });
        }

        public IEnumerable<RoleDto> GetAllRoles()
        {
            // 簡易硬編碼角色
            return new List<RoleDto>
            {
                new RoleDto { Id = 1, Name = "Admin", Description = "System administrator" },
                new RoleDto { Id = 2, Name = "User", Description = "Regular user" }
            };
        }
    }
}