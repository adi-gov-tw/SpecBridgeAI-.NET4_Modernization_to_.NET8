using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using CodeUpdateAIBackEnd.Services;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Controllers
{
    /// <summary>
    /// 👥 用戶管理控制器
    /// 
    /// 功能概述：
    /// - 管理系統用戶與角色
    /// - 提供管理員專用的用戶管理介面
    /// 
    /// 主要端點：
    /// - GET /UserManagement/Users - 用戶管理頁面
    /// - GET /UserManagement/Roles - 角色管理頁面
    /// 
    /// 權限要求：
    /// - [Authorize(Roles = "Admin")] - 僅管理員可訪問
    /// 
    /// 依賴服務：
    /// - IUserManagementService - 用戶管理服務
    /// 
    /// 特色功能：
    /// - 基於角色的訪問控制
    /// - MVC 視圖架構
    /// - 管理員專用功能
    /// </summary>
    [Authorize(Roles = "Admin")]
    public class UserManagementController : Controller
    {
        private readonly IUserManagementService _userManagementService;

        public UserManagementController(IUserManagementService userManagementService)
        {
            _userManagementService = userManagementService;
        }

        public IActionResult Users()
        {
            var model = _userManagementService.GetAllUsers();
            return View(model);
        }

        public IActionResult Roles()
        {
            var model = _userManagementService.GetAllRoles();
            return View(model);
        }
    }
}