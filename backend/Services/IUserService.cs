using System.Collections.Generic;
using System.Security.Claims;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    public interface IUserService
    {
        bool CreateUser(RegisterViewModel model);
        User? GetCurrentUser(ClaimsPrincipal principal);
        IEnumerable<User> GetAllUsers();
    }
}
