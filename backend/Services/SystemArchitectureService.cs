using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models;
using Markdig;
using Microsoft.Extensions.Options;
using System.Text.RegularExpressions;
using PuppeteerSharp;
using PuppeteerSharp.Media;

public class SystemArchitectureService(IConfiguration configuration, IOpenAiService openAiService, ILogger<SystemArchitectureService> logger, IReportJobService reportJobService, IOptions<FileStorageSettings> fileStorageSettings) : ISystemArchitectureService
{
    private readonly IConfiguration _configuration = configuration;
    private readonly IOpenAiService _openAiService = openAiService;
    private readonly ILogger<SystemArchitectureService> _logger = logger;
    private readonly string _basePath = fileStorageSettings.Value.BasePath;
    private readonly IReportJobService _reportJobService = reportJobService;

    public async Task<byte[]> GenerateSystemArchitectureDocumentAsync(string fileId)
    {
        string jobId = Guid.NewGuid().ToString();
        _reportJobService.UpdateJobStatus(jobId, JobStatus.Processing);

        try
        {
            string designDocPath = Path.Combine(_basePath, "CodeUpdateAIManifests", fileId, "system_design_document.md");
            if (!File.Exists(designDocPath))
            {
                throw new FileNotFoundException("System design document not found.", designDocPath);
            }
            string designDocContent = await File.ReadAllTextAsync(designDocPath);

            string promptBasePath = _configuration.GetValue<string>("PromptSettings:BasePath") ?? throw new InvalidOperationException("PromptSettings:BasePath is not configured.");
            string prompt = await File.ReadAllTextAsync(Path.Combine(promptBasePath, "FinalSaDocumentPrompt.txt"));
            string finalPrompt = prompt.Replace("{{systemDesignDocument}}", designDocContent);

            string markdown = await _openAiService.GetAnalysisAsync([finalPrompt]);

            // Insert line breaks based on heading patterns before converting to HTML
            string normalizedMarkdown = InsertLineBreaksForTitles(markdown);

            var htmlContent = Markdown.ToHtml(normalizedMarkdown);
            byte[] pdfBytes = await GeneratePdfFromHtmlAsync(htmlContent);

            string tempPdfDir = Path.Combine(_basePath, "CodeUpdateAIPdfs");
            Directory.CreateDirectory(tempPdfDir);
            string pdfFileName = $"SystemArchitectureDocument_{jobId}.pdf";
            string pdfFilePath = Path.Combine(tempPdfDir, pdfFileName);
            await File.WriteAllBytesAsync(pdfFilePath, pdfBytes);

            _reportJobService.UpdateJobStatus(jobId, JobStatus.Completed, pdfFilePath);

            return pdfBytes;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate System Architecture Document for job {jobId}.", jobId);
            _reportJobService.UpdateJobStatus(jobId, JobStatus.Failed, errorMessage: "系統架構文件生成失敗，請查看日誌");
            throw;
        }
    }

    private string InsertLineBreaksForTitles(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText)) return rawText;

        var pattern = @"(?<=\n?)(?=(##\s)|(?<!\d)(\b\d+(\.\d+)+\b))";
        var processed = Regex.Replace(rawText, pattern, "\n");
        processed = Regex.Replace(processed, @"(\n\s*){2,}", "\n\n");
        return processed;
    }

    public async Task<byte[]> GeneratePdfFromHtmlAsync(string htmlContent)
    {
        ArgumentNullException.ThrowIfNull(htmlContent);

        var htmlWithStyles = @$"
<!DOCTYPE html>
<html lang='zh-Hant'>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <script src='https://cdn.jsdelivr.net/npm/mermaid@10/dist/mermaid.min.js'></script>
    <script>
        document.addEventListener('DOMContentLoaded', function() {{
            mermaid.initialize({{ 
                startOnLoad: true, 
                theme: 'default',
                themeVariables: {{
                    primaryColor: '#f4f4f4',
                    primaryTextColor: '#333',
                    primaryBorderColor: '#666',
                    lineColor: '#666'
                }}
            }});
        }});
    </script>
    <style>
        body {{
            font-family: 'Microsoft JhengHei', 'Segoe UI', sans-serif;
            line-height: 1.6;
            font-size: 12pt;
            margin: 20px;
            color: #333;
            max-width: none;
        }}
        h1, h2, h3 {{
            color: #2a2a2a;
            page-break-after: avoid;
        }}
        h1 {{
            font-size: 20pt;
            border-bottom: 2px solid #666;
            padding-bottom: 5px;
        }}
        h2 {{
            font-size: 16pt;
            border-left: 4px solid #2a2a2a;
            padding-left: 8px;
            margin-top: 30px;
        }}
        h3 {{
            font-size: 14pt;
            margin-top: 20px;
        }}
        ul, ol {{
            margin-left: 30px;
        }}
        table {{
            border-collapse: collapse;
            width: 100%;
            table-layout: auto; /* 自動調整欄寬 */
            word-wrap: break-word; /* 允許文字換行 */
            font-size: 10pt; /* 表格使用較小字體 */
        }}
        table, th, td {{
            border: 1px solid #ccc;
            padding: 6px;
        }}
        th {{
            background-color: #f5f5f5;
            white-space: nowrap; /* 表頭不換行 */
        }}
        td {{
            word-break: break-word; /* 長文字自動斷行 */
            max-width: 250px; /* 限制單格最大寬度 */
        }}
        .mermaid {{
            text-align: center;
            margin: 20px 0;
            page-break-inside: avoid;
        }}
        pre, code {{
            font-family: 'Consolas', 'Monaco', monospace;
        }}
        @page {{
            margin: 2cm;
            size: A4;
        }}
        @media print {{
            body {{ print-color-adjust: exact; }}
        }}
    </style>
</head>
<body>
{htmlContent}
</body>
</html>";

        // 檢查是否有環境變數指定的 Chromium 路徑 (Docker 環境)
        var executablePath = Environment.GetEnvironmentVariable("PUPPETEER_EXECUTABLE_PATH");
        
        if (string.IsNullOrEmpty(executablePath))
        {
            // 本地開發環境：下載 Chromium
            var browserFetcher = new BrowserFetcher();
            await browserFetcher.DownloadAsync();
        }
        
        var launchOptions = new LaunchOptions
        {
            Headless = true,
            Args = ["--no-sandbox", "--disable-setuid-sandbox", "--disable-dev-shm-usage", "--disable-gpu"]
        };
        
        // 如果有指定執行路徑，使用它（Docker 環境）
        if (!string.IsNullOrEmpty(executablePath))
        {
            launchOptions.ExecutablePath = executablePath;
        }
        
        var browser = await Puppeteer.LaunchAsync(launchOptions);

        try
        {
            var page = await browser.NewPageAsync();
            await page.SetContentAsync(htmlWithStyles);
            
            await Task.Delay(3000);
            
            // 🔧 修正：使用 A4 橫向格式，避免寬表格被截斷
            var pdfBytes = await page.PdfDataAsync(new PdfOptions
            {
                Format = PaperFormat.A4,
                Landscape = true, // 橫向格式，避免寬表格被截斷
                PrintBackground = true,
                MarginOptions = new MarginOptions
                {
                    Top = "1.5cm",
                    Bottom = "1.5cm",
                    Left = "1cm",
                    Right = "1cm"
                }
            });
            
            await page.CloseAsync();
            
            return pdfBytes;
        }
        finally
        {
            await browser.CloseAsync();
        }
    }
}
