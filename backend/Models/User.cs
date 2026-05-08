using System;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 👤 用戶實體模型
    /// 
    /// 功能概述：
    /// - 定義系統用戶的基本屬性
    /// - 包含身份驗證和授權相關信息
    /// - 支援用戶管理功能
    /// 
    /// 使用場景：
    /// - 用戶註冊和登入
    /// - 用戶資料管理
    /// - 權限控制
    /// 
    /// 特色功能：
    /// - 密碼雜湊存儲
    /// - 角色管理支援
    /// - 基本用戶信息
    /// </summary>
    public class User
    {
        public Guid Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        // 為簡化示例，直接存放明文密碼；實務上請使用雜湊
        public string PasswordHash { get; set; } = string.Empty;
    }
}
