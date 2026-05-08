using System.ComponentModel.DataAnnotations;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 📝 註冊視圖模型
    /// 
    /// 功能概述：
    /// - 定義用戶註冊表單的資料結構
    /// - 包含註冊驗證所需的欄位
    /// - 支援密碼確認和表單驗證
    /// 
    /// 使用場景：
    /// - 註冊頁面表單綁定
    /// - 註冊資料驗證
    /// - 新用戶創建
    /// 
    /// 特色功能：
    /// - 密碼確認驗證
    /// - 表單驗證支援
    /// - 錯誤訊息顯示
    /// - 用戶資料完整性檢查
    /// </summary>
    public class RegisterViewModel
    {
        [Required]
        [Display(Name = "使用者名稱")]
        public string Username { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [Display(Name = "電子郵件")]
        public string Email { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [Display(Name = "密碼")]
        public string Password { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [Compare("Password", ErrorMessage = "密碼與確認密碼不相符")]
        [Display(Name = "確認密碼")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
