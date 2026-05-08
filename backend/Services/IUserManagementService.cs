using System.Collections.Generic;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    public interface IUserManagementService
    {
        IEnumerable<UserDto> GetAllUsers();
        IEnumerable<RoleDto> GetAllRoles();
    }
}