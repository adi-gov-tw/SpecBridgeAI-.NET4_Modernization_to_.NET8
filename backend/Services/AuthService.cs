using System;
using Microsoft.Extensions.Configuration;
using CodeUpdateAIBackEnd.Models;

namespace CodeUpdateAIBackEnd.Services
{
    public class AuthService : IAuthService
    {
        private readonly IConfiguration _configuration;
        
        public AuthService(IConfiguration configuration)
        {
            _configuration = configuration;
        }
        
        public JwtTokenResponse? ValidateCredentials(string username, string password)
        {
            // 🔐 安全性：從配置檔案讀取驗證資訊，不使用硬編碼密碼
            // 實務上應該查詢資料庫並驗證密碼雜湊
            var adminUsername = _configuration["Auth:AdminUsername"];
            var adminPasswordHash = _configuration["Auth:AdminPasswordHash"];
            
            // 如果配置不存在，不允許登入
            if (string.IsNullOrEmpty(adminUsername) || string.IsNullOrEmpty(adminPasswordHash))
            {
                return null;
            }
            
            // 🔐 使用 BCrypt 或類似的密碼雜湊驗證
            // 這裡簡化為比較 SHA256 雜湊（實務應使用 BCrypt）
            var passwordHash = ComputePasswordHash(password);
            if (username == adminUsername && passwordHash == adminPasswordHash)
            {
                return new JwtTokenResponse
                {
                    AccessToken = "sample-token-" + Guid.NewGuid().ToString(),
                    Expiration = DateTime.UtcNow.AddHours(1)
                };
            }

            return null;
        }
        
        /// <summary>
        /// 計算密碼雜湊（實務應使用 BCrypt）
        /// </summary>
        private static string ComputePasswordHash(string password)
        {
            using var sha256 = System.Security.Cryptography.SHA256.Create();
            var bytes = System.Text.Encoding.UTF8.GetBytes(password);
            var hash = sha256.ComputeHash(bytes);
            return Convert.ToBase64String(hash);
        }
    }
}
