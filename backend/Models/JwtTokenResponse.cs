using System;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 🎫 JWT 令牌回應模型
    /// 
    /// 功能概述：
    /// - 定義 JWT 令牌的回應格式
    /// - 包含令牌和過期時間信息
    /// - 支援身份驗證回應
    /// 
    /// 使用場景：
    /// - 登入成功後的回應
    /// - API 身份驗證
    /// - 令牌刷新
    /// 
    /// 特色功能：
    /// - 標準化的令牌格式
    /// - 過期時間管理
    /// - 安全的身份驗證
    /// </summary>
    public class JwtTokenResponse
    {
        public string AccessToken { get; set; } = string.Empty;
        public DateTime Expiration { get; set; }
    }
}
