using Microsoft.AspNetCore.Mvc;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Controllers
{
    /// <summary>
    /// ❌ 錯誤控制器
    /// 
    /// 功能概述：
    /// - 處理系統錯誤頁面
    /// - 提供友好的錯誤訊息
    /// 
    /// 主要端點：
    /// - GET /Error/{statusCode} - 錯誤頁面
    /// 
    /// 特色功能：
    /// - HTTP 狀態碼處理
    /// - 自定義錯誤訊息
    /// - 錯誤視圖渲染
    /// 
    /// 內建模型：
    /// - ErrorViewModel - 錯誤視圖模型
    /// </summary>
    public class ErrorController : Controller
    {
        [Route("Error/{statusCode}")]
        public IActionResult HttpError(int statusCode)
        {
            var viewModel = new ErrorViewModel
            {
                StatusCode = statusCode,
                Message = statusCode == 404 ? "Page not found" : "An unexpected error occurred"
            };
            return View("Error", viewModel);
        }
    }
}