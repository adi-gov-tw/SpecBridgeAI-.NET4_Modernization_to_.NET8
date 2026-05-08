using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using CodeUpdateAIBackEnd.Services;

namespace CodeUpdateAIBackEnd.Controllers
{
    /// <summary>
    /// 👤 帳戶控制器
    /// 
    /// 功能概述：
    /// - 處理用戶個人帳戶相關功能
    /// - 提供個人資料管理
    /// 
    /// 主要端點：
    /// - GET /Account/Profile - 個人資料頁面
    /// 
    /// 權限要求：
    /// - [Authorize] - 需要登入
    /// 
    /// 依賴服務：
    /// - IUserService - 用戶服務
    /// 
    /// 特色功能：
    /// - 個人資料查看
    /// - 基於用戶身份的資料存取
    /// </summary>
    [Authorize]
    public class AccountController : Controller
    {
        private readonly IUserService _userService;

        public AccountController(IUserService userService)
        {
            _userService = userService;
        }

        public IActionResult Profile()
        {
            var user = _userService.GetCurrentUser(User);
            return View(user);
        }
    }
}