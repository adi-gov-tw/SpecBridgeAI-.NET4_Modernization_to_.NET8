using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    public interface IAuthService
    {
        JwtTokenResponse? ValidateCredentials(string username, string password);
    }
}
