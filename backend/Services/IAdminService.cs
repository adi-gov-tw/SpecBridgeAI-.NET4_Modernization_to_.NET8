using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    public interface IAdminService
    {
        AdminDashboardViewModel GetDashboardData();
    }
}