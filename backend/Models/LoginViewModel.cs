using System.ComponentModel.DataAnnotations;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 🔐 登入視圖模型
    /// 
    /// 功能概述：
    /// - 定義用戶登入表單的資料結構
    /// - 包含登入驗證所需的欄位
    /// - 支援表單驗證和錯誤處理
    /// 
    /// 使用場景：
    /// - 登入頁面表單綁定
    /// - 登入資料驗證
    /// - 身份驗證處理
    /// 
    /// 特色功能：
    /// - 表單驗證支援
    /// - 錯誤訊息顯示
    /// - 記住我功能
    /// </summary>
    public class LoginViewModel
    {
        [Required]
        [Display(Name = "使用者名稱")]
        public string Username { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [Display(Name = "密碼")]
        public string Password { get; set; } = string.Empty;
    }
}
