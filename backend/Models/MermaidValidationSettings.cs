namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// 🎨 Mermaid 驗證設定模型
    /// 
    /// 功能概述：
    /// - 定義 Mermaid 圖表的驗證設定
    /// - 包含圖表類型、驗證規則等
    /// - 支援 Mermaid 圖表生成和驗證
    /// 
    /// 使用場景：
    /// - Mermaid 圖表生成
    /// - 圖表驗證和檢查
    /// - 文檔生成支援
    /// 
    /// 特色功能：
    /// - 多種圖表類型支援
    /// - 驗證規則配置
    /// - 圖表品質控制
    /// </summary>
    public class MermaidValidationSettings
    {
        /// <summary>
        /// �O�_�ҥ� CLI ���ҡ]�ݭn�w�� mmdc�^
        /// </summary>
        public bool EnableCliValidation { get; set; } = true;

        /// <summary>
        /// �� CLI ���ҥ��ѮɡA�O�_���ըϥ� GPT-4.1 Nano �i��״_
        /// </summary>
        public bool EnableGptFix { get; set; } = true;

        /// <summary>
        /// �O�_�O�s�״_�᪺ Markdown �ɮ�
        /// </summary>
        public bool SaveFixedMarkdown { get; set; } = true;

        /// <summary>
        /// CLI ���ҹO�ɮɶ��]���^
        /// </summary>
        public int CliTimeoutSeconds { get; set; } = 30;

        /// <summary>
        /// �O�_�O���ԲӪ����ҵ��G
        /// </summary>
        public bool LogValidationResults { get; set; } = true;

        /// <summary>
        /// ���ҥ��ѮɬO�_�۰ʲ������~�϶�
        /// </summary>
        public bool AutoRemoveInvalidBlocks { get; set; } = true;

        /// <summary>
        /// �̤j�P�����Ҫ��϶��ƶq
        /// </summary>
        public int MaxConcurrentValidations { get; set; } = 5;
    }
}