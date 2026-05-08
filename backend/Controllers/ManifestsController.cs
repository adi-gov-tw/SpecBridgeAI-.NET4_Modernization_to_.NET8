using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using CodeUpdateAIBackEnd.Models;
using System.IO;
using System.Collections.Generic;
using System.Linq;

namespace CodeUpdateAIBackEnd.Controllers
{
    /// <summary>
    /// 📋 文件清單控制器
    /// 
    /// 功能概述：
    /// - 管理系統文件清單
    /// - 提供文件目錄查詢
    /// 
    /// 主要端點：
    /// - GET /api/manifests/get - 獲取文件清單
    /// 
    /// 依賴服務：
    /// - IOptions<FileStorageSettings> - 檔案儲存設定
    /// 
    /// 特色功能：
    /// - 文件目錄自動掃描
    /// - 錯誤處理與日誌記錄
    /// - 配置化的檔案路徑管理
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class ManifestsController(IOptions<FileStorageSettings> fileStorageSettings) : ControllerBase
    {
        private readonly string _basePath = fileStorageSettings.Value.BasePath;
        [HttpGet("get")]
        public ActionResult<IEnumerable<string>> Get()
        {
            try
            {
                string manifestPath = Path.Combine(_basePath, "CodeUpdateAIManifests");
                if (!Directory.Exists(manifestPath))
                {
                    return Ok(new List<string>()); // 如果目錄不存在，返回空列表
                }

                var directoryNames = Directory.GetDirectories(manifestPath)
                                              .Select(path => new DirectoryInfo(path).Name)
                                              .ToList();

                return Ok(directoryNames);
            }
            catch (System.Exception)
            {
                // 考慮記錄錯誤日誌
                // _logger.LogError(ex, "Error getting directory names.");
                return StatusCode(500, "An error occurred while retrieving the directory list.");
            }
        }
    }
}
