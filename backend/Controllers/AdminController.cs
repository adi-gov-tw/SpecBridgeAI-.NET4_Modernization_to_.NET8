using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using CodeUpdateAIBackEnd.Services;

namespace CodeUpdateAIBackEnd.Controllers
{
    /// <summary>
    /// 🛡️ 管理員控制器
    /// 
    /// 功能概述：
    /// - 提供管理員儀表板
    /// - 系統管理功能入口
    /// 
    /// 主要端點：
    /// - GET /Admin - 管理員儀表板
    /// 
    /// 權限要求：
    /// - [Authorize(Roles = "Admin")] - 僅管理員可訪問
    /// 
    /// 依賴服務：
    /// - IAdminService - 管理員服務
    /// 
    /// 特色功能：
    /// - 管理員專用儀表板
    /// - 系統統計與監控
    /// </summary>
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly IAdminService _adminService;

        public AdminController(IAdminService adminService)
        {
            _adminService = adminService;
        }

        public IActionResult Index()
        {
            var model = _adminService.GetDashboardData();
            return View(model);
        }
    }
}