using CodeUpdateAIBackEnd.Services;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace CodeUpdateAIBackEnd.Tests.SecurityTests
{
    /// <summary>
    /// 🔐 FileId 安全性測試
    /// 
    /// 驗證修補建議的實作：
    /// 1. 強制實作授權檢查：fileId 所關聯的「使用者ID」與當前 Session 中的「登入用戶ID」相匹配
    /// 2. 專案生命週期管理：REVOKED 狀態標記與拒絕存取
    /// 3. 適當的錯誤碼回應：HTTP 403 Forbidden 或 HTTP 404 Not Found
    /// </summary>
    public class FileIdSecurityTests
    {
        private readonly FileIdSecurityService _service;
        private readonly Mock<ILogger<FileIdSecurityService>> _loggerMock;

        public FileIdSecurityTests()
        {
            _loggerMock = new Mock<ILogger<FileIdSecurityService>>();
            _service = new FileIdSecurityService(_loggerMock.Object);
        }

        #region 場景 A：未授權存取測試

        /// <summary>
        /// 測試：使用不同的 SessionId 存取 FileId 應該失敗
        /// </summary>
        [Fact]
        public void ValidateAccess_DifferentSession_ShouldFail()
        {
            // Arrange
            var fileId = Guid.NewGuid().ToString();
            var originalSessionId = "session-user-A";
            var attackerSessionId = "session-user-B";

            // 註冊 FileId（綁定到原始使用者的 Session）
            _service.RegisterFileId(fileId, originalSessionId, "userA");

            // Act - 攻擊者嘗試使用不同的 Session 存取
            var result = _service.ValidateAccess(fileId, attackerSessionId);

            // Assert
            Assert.False(result.IsValid);
            Assert.Contains("驗證失敗", result.ErrorMessage);
        }

        /// <summary>
        /// 測試：使用正確的 SessionId 存取 FileId 應該成功
        /// </summary>
        [Fact]
        public void ValidateAccess_SameSession_ShouldSucceed()
        {
            // Arrange
            var fileId = Guid.NewGuid().ToString();
            var sessionId = "session-user-A";

            _service.RegisterFileId(fileId, sessionId, "userA");

            // Act
            var result = _service.ValidateAccess(fileId, sessionId);

            // Assert
            Assert.True(result.IsValid);
        }

        #endregion

        #region 場景 B：REVOKED 狀態測試

        /// <summary>
        /// 測試：REVOKED 狀態的 FileId 應該拒絕存取（即使是檔案擁有者）
        /// </summary>
        [Fact]
        public void ValidateAccess_RevokedFileId_ShouldFail()
        {
            // Arrange
            var fileId = Guid.NewGuid().ToString();
            var sessionId = "session-user-A";

            _service.RegisterFileId(fileId, sessionId, "userA");

            // 模擬使用者執行「清空歷史紀錄」操作
            _service.RevokeFileId(fileId);

            // Act - 即使是原始擁有者也無法存取已撤銷的 FileId
            var result = _service.ValidateAccess(fileId, sessionId);

            // Assert
            Assert.False(result.IsValid);
            Assert.Contains("撤銷", result.ErrorMessage);
        }

        /// <summary>
        /// 測試：RevokeFileId 應該將 FileId 標記為 REVOKED 而非刪除
        /// </summary>
        [Fact]
        public void RevokeFileId_ShouldMarkAsRevoked_NotDelete()
        {
            // Arrange
            var fileId = Guid.NewGuid().ToString();
            var sessionId = "session-user-A";

            _service.RegisterFileId(fileId, sessionId, "userA");

            // Act
            _service.RevokeFileId(fileId);

            // Assert
            Assert.True(_service.IsFileIdRevoked(fileId));
        }

        /// <summary>
        /// 測試：批次撤銷使用者的所有 FileId
        /// </summary>
        [Fact]
        public void RevokeAllFileIdsForUser_ShouldRevokeAllUserFiles()
        {
            // Arrange
            var userId = "userA";
            var fileId1 = Guid.NewGuid().ToString();
            var fileId2 = Guid.NewGuid().ToString();
            var fileId3 = Guid.NewGuid().ToString();

            _service.RegisterFileId(fileId1, "session1", userId);
            _service.RegisterFileId(fileId2, "session2", userId);
            _service.RegisterFileId(fileId3, "session3", "userB"); // 其他使用者

            // Act
            var revokedCount = _service.RevokeAllFileIdsForUser(userId);

            // Assert
            Assert.Equal(2, revokedCount);
            Assert.True(_service.IsFileIdRevoked(fileId1));
            Assert.True(_service.IsFileIdRevoked(fileId2));
            Assert.False(_service.IsFileIdRevoked(fileId3)); // 其他使用者的檔案不受影響
        }

        #endregion

        #region 場景 C：錯誤碼驗證

        /// <summary>
        /// 測試：REVOKED 狀態應該返回包含「撤銷」的錯誤訊息（對應 HTTP 403）
        /// </summary>
        [Fact]
        public void ValidateAccess_Revoked_ErrorMessageContainsRevoked()
        {
            // Arrange
            var fileId = Guid.NewGuid().ToString();
            _service.RegisterFileId(fileId, "session", "user");
            _service.RevokeFileId(fileId);

            // Act
            var result = _service.ValidateAccess(fileId, "session");

            // Assert
            Assert.False(result.IsValid);
            Assert.Contains("撤銷", result.ErrorMessage);
            // Controller 會根據此判斷返回 403 Forbidden
        }

        /// <summary>
        /// 測試：Session 不匹配應該返回「驗證失敗」錯誤訊息（對應 HTTP 404）
        /// </summary>
        [Fact]
        public void ValidateAccess_SessionMismatch_ErrorMessageContainsValidationFailed()
        {
            // Arrange
            var fileId = Guid.NewGuid().ToString();
            _service.RegisterFileId(fileId, "originalSession", "user");

            // Act
            var result = _service.ValidateAccess(fileId, "differentSession");

            // Assert
            Assert.False(result.IsValid);
            Assert.Contains("驗證失敗", result.ErrorMessage);
            // Controller 會根據此判斷返回 404 Not Found
        }

        #endregion

        #region 路徑遍歷防護測試

        /// <summary>
        /// 測試：包含路徑遍歷字元的 FileId 應該被拒絕
        /// </summary>
        [Theory]
        [InlineData("../../../etc/passwd")]
        [InlineData("..\\..\\windows\\system32")]
        [InlineData("valid-id/../secret")]
        [InlineData("id/with/slashes")]
        [InlineData("id\\with\\backslashes")]
        public void IsValidFileIdFormat_PathTraversal_ShouldFail(string maliciousFileId)
        {
            // Act
            var isValid = _service.IsValidFileIdFormat(maliciousFileId);

            // Assert
            Assert.False(isValid);
        }

        /// <summary>
        /// 測試：有效的 FileId 格式應該通過
        /// </summary>
        [Theory]
        [InlineData("550e8400-e29b-41d4-a716-446655440000")] // GUID
        [InlineData("valid-file-id-123")]
        [InlineData("file_id_with_underscores")]
        public void IsValidFileIdFormat_ValidFormats_ShouldPass(string validFileId)
        {
            // Act
            var isValid = _service.IsValidFileIdFormat(validFileId);

            // Assert
            Assert.True(isValid);
        }

        #endregion
    }
}
