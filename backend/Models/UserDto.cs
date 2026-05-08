using System;
using System.Collections.Generic;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 👤 用戶資料傳輸物件
    /// 
    /// 功能概述：
    /// - 定義用戶資料的傳輸格式
    /// - 包含用戶基本信息和角色
    /// - 支援用戶資料傳輸和展示
    /// 
    /// 使用場景：
    /// - API 用戶資料傳輸
    /// - 用戶信息展示
    /// - 用戶管理功能
    /// 
    /// 特色功能：
    /// - 安全的資料傳輸
    /// - 角色信息包含
    /// - 用戶基本信息
    /// </summary>
    public class UserDto
    {
        public Guid Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public List<string> Roles { get; set; } = new List<string>();
    }
}
