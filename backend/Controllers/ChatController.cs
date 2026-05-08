using Microsoft.AspNetCore.Mvc;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Controllers
{
    /// <summary>
    /// 💬 AI 聊天控制器
    /// 
    /// 功能概述：
    /// - 提供 AI 聊天助手功能
    /// - 專門針對 .NET 代碼轉換問題
    /// - 支援上下文對話
    /// 
    /// 主要端點：
    /// - POST /api/chat/send - 發送聊天訊息
    /// 
    /// 依賴服務：
    /// - ILLMProviderService - LLM 提供者服務
    /// 
    /// 特色功能：
    /// - 專業的 .NET 轉換助手提示詞
    /// - 支援對話歷史上下文
    /// - 繁體中文回應
    /// - 詳細的日誌記錄
    /// 
    /// 內建模型：
    /// - ChatRequest - 聊天請求模型
    /// - ChatResponse - 聊天回應模型
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class ChatController : ControllerBase
    {
        private readonly ILLMProviderService _llmProvider;
        private readonly ILogger<ChatController> _logger;

        public ChatController(ILLMProviderService llmProvider, ILogger<ChatController> logger)
        {
            _llmProvider = llmProvider;
            _logger = logger;
        }

        [HttpPost("send")]
        public async Task<IActionResult> SendMessage([FromBody] ChatRequest request)
        {
            try
            {
                _logger.LogInformation("收到聊天訊息: {Message}", request.Message?.Length > 100 ? 
                    request.Message.Substring(0, 100) + "..." : request.Message);

                if (string.IsNullOrWhiteSpace(request.Message))
                {
                    return BadRequest(new { error = "訊息內容不能為空" });
                }

                // 建構針對程式碼轉換的提示詞
                var systemPrompt = @"你是一個專業的 .NET 程式碼轉換助手。你的任務是：

1. 幫助使用者解決 .NET Framework 到 .NET 8 轉換過程中遇到的問題
2. 提供程式碼修正建議和最佳實踐
3. 解釋轉換過程中的技術細節
4. 協助排除轉換錯誤

請用繁體中文回應，保持專業且友善的語調。如果涉及程式碼，請提供清晰的範例。

使用者問題：";

                var fullPrompt = systemPrompt + request.Message;

                // 如果有上下文（之前的對話），可以在這裡加入
                if (!string.IsNullOrEmpty(request.Context))
                {
                    fullPrompt = $"對話歷史：\n{request.Context}\n\n{fullPrompt}";
                }

                var response = await _llmProvider.SendRequestAsync(fullPrompt);

                if (string.IsNullOrEmpty(response))
                {
                    return StatusCode(500, new { error = "AI 服務暫時無法回應，請稍後再試" });
                }

                _logger.LogInformation("AI 回應長度: {Length} 字元", response.Length);

                return Ok(new ChatResponse
                {
                    Message = response,
                    Success = true,
                    Timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "聊天服務發生錯誤");
                return StatusCode(500, new { error = "聊天服務發生錯誤，請稍後再試" });
            }
        }
    }

    /// <summary>
    /// 聊天請求模型
    /// </summary>
    public class ChatRequest
    {
        /// <summary>
        /// 聊天訊息內容
        /// </summary>
        public string Message { get; set; } = string.Empty;
        
        /// <summary>
        /// 對話上下文（可選）
        /// </summary>
        public string? Context { get; set; }
    }

    /// <summary>
    /// 聊天回應模型
    /// </summary>
    public class ChatResponse
    {
        /// <summary>
        /// AI 回應訊息
        /// </summary>
        public string Message { get; set; } = string.Empty;
        
        /// <summary>
        /// 請求是否成功
        /// </summary>
        public bool Success { get; set; }
        
        /// <summary>
        /// 回應時間戳
        /// </summary>
        public DateTime Timestamp { get; set; }
    }
}
