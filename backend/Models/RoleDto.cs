namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 🎭 角色資料傳輸物件
    /// 
    /// 功能概述：
    /// - 定義角色的基本資料結構
    /// - 包含角色名稱和描述
    /// - 支援角色管理功能
    /// 
    /// 使用場景：
    /// - 角色信息展示
    /// - 角色管理
    /// - 權限控制
    /// 
    /// 特色功能：
    /// - 角色基本信息
    /// - 角色描述
    /// - 權限管理支援
    /// </summary>
    public class RoleDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }
}
