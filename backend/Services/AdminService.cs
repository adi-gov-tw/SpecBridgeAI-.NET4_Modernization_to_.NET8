using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    public class AdminService : IAdminService
    {
        public AdminDashboardViewModel GetDashboardData()
        {
            // 簡易示例資料
            return new AdminDashboardViewModel
            {
                TotalUsers = 42,
                ActiveSessions = 7,
                SystemStatus = "All systems operational"
            };
        }
    }
}