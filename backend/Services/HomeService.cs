using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    public class HomeService : IHomeService
    {
        public HomeViewModel GetHomeViewModel()
        {
            return new HomeViewModel
            {
                Title = "Welcome to MyEnterpriseApp",
                WelcomeMessage = "This is the home page."
            };
        }
    }
}