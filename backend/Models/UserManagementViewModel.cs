using System.Collections.Generic;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 👥 用戶管理視圖模型
    /// 
    /// 功能概述：
    /// - 定義用戶管理頁面的資料結構
    /// - 包含用戶列表和角色信息
    /// - 支援用戶管理功能
    /// 
    /// 使用場景：
    /// - 用戶管理頁面
    /// - 用戶列表展示
    /// - 用戶管理功能
    /// 
    /// 特色功能：
    /// - 用戶列表管理
    /// - 角色信息展示
    /// - 管理功能支援
    /// </summary>
    public class UserManagementViewModel
    {
        public IEnumerable<UserDto> Users { get; set; } = new List<UserDto>();
        public IEnumerable<RoleDto> Roles { get; set; } = new List<RoleDto>();
    }
}
