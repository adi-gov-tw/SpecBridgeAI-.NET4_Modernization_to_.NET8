using Microsoft.AspNetCore.Mvc;
using CodeUpdateAIBackEnd.Services;

namespace CodeUpdateAIBackEnd.Controllers
{
    /// <summary>
    /// 🏠 首頁控制器
    /// 
    /// 功能概述：
    /// - 系統首頁處理
    /// - 提供首頁視圖與資料
    /// 
    /// 主要端點：
    /// - GET /Home/Index - 系統首頁
    /// 
    /// 依賴服務：
    /// - IHomeService - 首頁服務
    /// 
    /// 特色功能：
    /// - 簡潔的首頁架構
    /// - 首頁資料模型處理
    /// </summary>
    public class HomeController : Controller
    {
        private readonly IHomeService _homeService;

        public HomeController(IHomeService homeService)
        {
            _homeService = homeService;
        }

        public IActionResult Index()
        {
            var model = _homeService.GetHomeViewModel();
            return View(model);
        }
    }
}