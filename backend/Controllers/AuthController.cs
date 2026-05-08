using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using CodeUpdateAIBackEnd.Services;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Controllers
{
    /// <summary>
    /// 🔐 身份驗證控制器
    /// 
    /// 功能概述：
    /// - 處理用戶登入、註冊、登出
    /// - 管理 JWT 令牌與 Cookie
    /// - 提供身份驗證相關的 MVC 視圖
    /// 
    /// 主要端點：
    /// - GET /Auth/Login - 登入頁面
    /// - POST /Auth/Login - 處理登入請求
    /// - GET /Auth/Register - 註冊頁面
    /// - POST /Auth/Register - 處理註冊請求
    /// - POST /Auth/Logout - 處理登出請求
    /// 
    /// 依賴服務：
    /// - IAuthService - 身份驗證服務
    /// - IUserService - 用戶服務
    /// 
    /// 特色功能：
    /// - 支援 JWT 令牌認證
    /// - Cookie 自動管理
    /// - 表單驗證與錯誤處理
    /// - 簡化的 MVC 架構
    /// </summary>
    public class AuthController : Controller
    {
        private readonly IAuthService _authService;
        private readonly IUserService _userService;

        public AuthController(IAuthService authService, IUserService userService)
        {
            _authService = authService;
            _userService = userService;
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        public IActionResult Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var token = _authService.ValidateCredentials(model.Username, model.Password);
            if (token == null)
            {
                ModelState.AddModelError(string.Empty, "Invalid username or password");
                return View(model);
            }

            // Set JWT token as cookie (simplified)
            Response.Cookies.Append("JwtToken", token.AccessToken);
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        public IActionResult Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var result = _userService.CreateUser(model);
            if (!result)
            {
                ModelState.AddModelError(string.Empty, "註冊失敗。使用者名稱可能已存在。");
                return View(model);
            }

            return RedirectToAction(nameof(Login));
        }

        [Authorize]
        public IActionResult Logout()
        {
            Response.Cookies.Delete("JwtToken");
            return RedirectToAction(nameof(Login));
        }
    }
}
