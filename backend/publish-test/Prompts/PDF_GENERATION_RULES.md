# 📄 PDF 報表生成規則 (PDF Generation Rules)

> **用途**: 為功能模組提供 PDF 報表下載功能的完整實作指南
> **觸發條件**: 功能清單中明確提到「PDF」、「下載」、「匯出」、「報表」等關鍵字
> **更新日期**: 2025-12-16

---

## 🎯 核心目標

**條件式生成**: 只有當功能清單（Feature List）中明確提到 PDF 下載相關功能時，才需要實作 PDF 報表功能。

### 觸發條件（檢查功能清單中是否包含以下關鍵字）

| 關鍵字 | 範例 |
|--------|------|
| PDF | 「下載 PDF」、「匯出 PDF」、「PDF 報表」 |
| 下載 | 「下載報表」、「下載功能」 |
| 匯出 | 「匯出資料」、「匯出報表」 |
| 報表 | 「薪資報表」、「查詢報表」 |
| 列印 | 「列印功能」、「列印報表」 |

### 判斷流程

```
1. 讀取功能清單 (Feature List)
2. 檢查功能描述中是否包含上述關鍵字
3. 如果有 → 生成 PDF 下載功能
4. 如果沒有 → 不生成 PDF 功能
```

---

## 📦 必要的 NuGet 套件

在專案的 `.csproj` 檔案中加入：

```xml
<ItemGroup>
  <PackageReference Include="QuestPDF" Version="2024.3.10" />
</ItemGroup>
```

---

## 📁 PDF 功能所需檔案

每個需要 PDF 功能的模組需要額外建立以下檔案：

| 檔案類型 | 檔案路徑 | 說明 |
|---------|---------|------|
| PDF 服務介面 | `Services/IPdfService.cs` | 定義 PDF 生成方法 |
| PDF 服務實作 | `Services/PdfService.cs` | 使用 QuestPDF 實作報表生成 |

---

## 1. IPdfService 介面模板

```csharp
using System.Collections.Generic;
using {{DefaultNamespace}}.Models;

namespace {{DefaultNamespace}}.Services
{
    /// <summary>
    /// PDF 生成服務介面
    /// </summary>
    public interface IPdfService
    {
        /// <summary>
        /// 生成薪資報表 PDF
        /// </summary>
        byte[] GenerateSalaryReportPdf(List<SalaryRecord> records, string? startDate, string? endDate);
        
        /// <summary>
        /// 生成表單查詢報表 PDF
        /// </summary>
        byte[] GenerateFormQueryReportPdf(List<FormQueryResultItem> records, string? startDate, string? endDate);
        
        // 根據模組需求擴展其他方法...
    }
}
```

---

## 2. PdfService 實作模板

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using {{DefaultNamespace}}.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace {{DefaultNamespace}}.Services
{
    /// <summary>
    /// PDF 生成服務實作
    /// </summary>
    public class PdfService : IPdfService
    {
        public PdfService()
        {
            // QuestPDF 社群授權設定 (免費使用)
            QuestPDF.Settings.License = LicenseType.Community;
        }

        public byte[] GenerateSalaryReportPdf(List<SalaryRecord> records, string? startDate, string? endDate)
        {
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(30);
                    page.DefaultTextStyle(x => x.FontSize(10));

                    // 頁首
                    page.Header().Element(c => ComposeHeader(c, "薪資查詢報表", startDate, endDate));

                    // 內容
                    page.Content().Element(c => ComposeSalaryContent(c, records));

                    // 頁尾
                    page.Footer().Element(ComposeFooter);
                });
            });

            return document.GeneratePdf();
        }

        public byte[] GenerateFormQueryReportPdf(List<FormQueryResultItem> records, string? startDate, string? endDate)
        {
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(30);
                    page.DefaultTextStyle(x => x.FontSize(10));

                    page.Header().Element(c => ComposeHeader(c, "表單查詢報表", startDate, endDate));
                    page.Content().Element(c => ComposeFormQueryContent(c, records));
                    page.Footer().Element(ComposeFooter);
                });
            });

            return document.GeneratePdf();
        }

        #region 共用元件

        private void ComposeHeader(IContainer container, string title, string? startDate, string? endDate)
        {
            container.Column(column =>
            {
                column.Item()
                    .AlignCenter()
                    .Text(title)
                    .FontSize(20)
                    .Bold();

                column.Item()
                    .AlignCenter()
                    .Text($"查詢期間：{startDate ?? "未指定"} 至 {endDate ?? "未指定"}")
                    .FontSize(12);

                column.Item()
                    .AlignRight()
                    .Text($"列印日期：{DateTime.Now:yyyy/MM/dd HH:mm}")
                    .FontSize(9);

                column.Item()
                    .PaddingTop(10)
                    .LineHorizontal(1);
            });
        }

        private void ComposeFooter(IContainer container)
        {
            container.AlignCenter().Text(x =>
            {
                x.Span("第 ");
                x.CurrentPageNumber();
                x.Span(" 頁，共 ");
                x.TotalPages();
                x.Span(" 頁");
            });
        }

        #endregion

        #region 薪資報表內容

        private void ComposeSalaryContent(IContainer container, List<SalaryRecord> records)
        {
            if (records == null || records.Count == 0)
            {
                container.AlignCenter().AlignMiddle().Text("沒有符合條件的資料").FontSize(14);
                return;
            }

            container.PaddingTop(10).Table(table =>
            {
                // 定義欄位寬度
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(1);    // 年月
                    columns.RelativeColumn(1);    // 員工編號
                    columns.RelativeColumn(1.2f); // 員工姓名
                    columns.RelativeColumn(1.2f); // 部門
                    columns.RelativeColumn(1);    // 職稱
                    columns.RelativeColumn(1.2f); // 應稅收入
                    columns.RelativeColumn(1.2f); // 扣除總額
                    columns.RelativeColumn(1.2f); // 實發薪資
                });

                // 表頭
                table.Header(header =>
                {
                    AddHeaderCell(header, "年月");
                    AddHeaderCell(header, "員工編號");
                    AddHeaderCell(header, "員工姓名");
                    AddHeaderCell(header, "部門");
                    AddHeaderCell(header, "職稱");
                    AddHeaderCell(header, "應稅收入", true);
                    AddHeaderCell(header, "扣除總額", true);
                    AddHeaderCell(header, "實發薪資", true);
                });

                // 資料列
                foreach (var record in records)
                {
                    AddDataCell(table, record.YearMonth ?? "");
                    AddDataCell(table, record.EmpId ?? "");
                    AddDataCell(table, record.EmpName ?? "");
                    AddDataCell(table, record.Department ?? "");
                    AddDataCell(table, record.JobTitle ?? "");
                    AddDataCell(table, record.TaxableTotal.ToString("N2"), true);
                    AddDataCell(table, record.DeductionTotal.ToString("N2"), true);
                    AddDataCell(table, record.NetPay.ToString("N2"), true);
                }

                // 合計列
                table.Cell().ColumnSpan(5).Background(Colors.Grey.Lighten3).Padding(5).AlignRight().Text("合計").Bold();
                AddSummaryCell(table, records.Sum(r => r.TaxableTotal).ToString("N2"));
                AddSummaryCell(table, records.Sum(r => r.DeductionTotal).ToString("N2"));
                AddSummaryCell(table, records.Sum(r => r.NetPay).ToString("N2"));
            });
        }

        #endregion

        #region 表單查詢報表內容

        private void ComposeFormQueryContent(IContainer container, List<FormQueryResultItem> records)
        {
            if (records == null || records.Count == 0)
            {
                container.AlignCenter().AlignMiddle().Text("沒有符合條件的資料").FontSize(14);
                return;
            }

            container.PaddingTop(10).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(1);    // 表單編號
                    columns.RelativeColumn(1.5f); // 表單名稱
                    columns.RelativeColumn(1);    // 申請人
                    columns.RelativeColumn(1);    // 申請日期
                    columns.RelativeColumn(1);    // 狀態
                });

                table.Header(header =>
                {
                    AddHeaderCell(header, "表單編號");
                    AddHeaderCell(header, "表單名稱");
                    AddHeaderCell(header, "申請人");
                    AddHeaderCell(header, "申請日期");
                    AddHeaderCell(header, "狀態");
                });

                foreach (var record in records)
                {
                    AddDataCell(table, record.Id.ToString());
                    AddDataCell(table, record.Name ?? "");
                    AddDataCell(table, record.Status ?? "");
                    AddDataCell(table, record.CreatedDate.ToString("yyyy-MM-dd"));
                    AddDataCell(table, record.Status ?? "");
                }
            });
        }

        #endregion

        #region 表格輔助方法

        private void AddHeaderCell(TableDescriptor.TableHeaderDescriptor header, string text, bool alignRight = false)
        {
            var cell = header.Cell().Background(Colors.Grey.Lighten2).Padding(5);
            if (alignRight)
                cell.AlignRight().Text(text).Bold();
            else
                cell.Text(text).Bold();
        }

        private void AddDataCell(TableDescriptor table, string text, bool alignRight = false)
        {
            var cell = table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten1).Padding(5);
            if (alignRight)
                cell.AlignRight().Text(text);
            else
                cell.Text(text);
        }

        private void AddSummaryCell(TableDescriptor table, string text)
        {
            table.Cell().Background(Colors.Grey.Lighten3).Padding(5).AlignRight().Text(text).Bold();
        }

        #endregion
    }
}
```

---

## 3. Controller 加入 PDF 下載 Action

在 Controller 中加入以下 Action：

```csharp
/// <summary>
/// 下載報表 PDF
/// </summary>
[HttpPost]
public IActionResult ExportPdf()
{
    try
    {
        // 從 TempData 取得查詢結果
        var recordsJson = TempData["QueryRecords"] as string;
        var startDate = TempData["StartDate"] as string;
        var endDate = TempData["EndDate"] as string;

        // 保留 TempData 以便重複下載
        TempData.Keep("QueryRecords");
        TempData.Keep("StartDate");
        TempData.Keep("EndDate");

        if (string.IsNullOrEmpty(recordsJson))
        {
            TempData["Error"] = "請先執行查詢後再下載 PDF";
            return RedirectToAction("Index");
        }

        var records = System.Text.Json.JsonSerializer.Deserialize<List<SalaryRecord>>(recordsJson);
        
        if (records == null || records.Count == 0)
        {
            TempData["Error"] = "沒有符合條件的資料可供下載";
            return RedirectToAction("Index");
        }

        // 生成 PDF
        var pdfBytes = _pdfService.GenerateSalaryReportPdf(records, startDate, endDate);
        
        var fileName = $"報表_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";
        
        return File(pdfBytes, "application/pdf", fileName);
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "生成 PDF 時發生錯誤");
        TempData["Error"] = "生成 PDF 時發生錯誤";
        return RedirectToAction("Index");
    }
}
```

---

## 4. View 加入下載按鈕

在查詢結果區塊加入下載按鈕：

```razor
<!-- 查詢結果區塊 -->
@if (Model?.Results != null && Model.Results.Any())
{
    <div class="mb-3">
        <!-- 標題與下載按鈕 -->
        <div class="d-flex justify-content-between align-items-center mb-2">
            <h5 class="mb-0">查詢結果</h5>
            <form method="post" asp-action="ExportPdf" class="d-inline">
                <button type="submit" class="btn btn-success">
                    <i class="bi bi-file-pdf"></i> 下載 PDF
                </button>
            </form>
        </div>
        
        <!-- 結果表格 -->
        <table class="table table-striped">
            <!-- ... 表格內容 ... -->
        </table>
    </div>
}
```

---

## 5. Program.cs DI 註冊

在 Program.cs 中註冊 PDF 服務：

```csharp
// 📄 註冊 PdfService (生成 PDF 報表)
builder.Services.AddScoped<IPdfService, PdfService>();
```

---

## 6. ViewModel 加入記錄模型

確保 ViewModel 包含可供 PDF 生成使用的記錄模型：

```csharp
/// <summary>
/// 薪資記錄模型 (供 PDF 生成使用)
/// </summary>
public class SalaryRecord
{
    public string? YearMonth { get; set; }
    public string? EmpId { get; set; }
    public string? EmpName { get; set; }
    public string? Department { get; set; }
    public string? JobTitle { get; set; }
    public decimal TaxableTotal { get; set; }
    public decimal DeductionTotal { get; set; }
    public decimal NetPay { get; set; }
}
```

---

## 🔴 強制規則檢查清單

生成 PDF 功能時必須確認：

```
□ .csproj 已加入 QuestPDF 套件引用
□ 建立 IPdfService.cs 介面
□ 建立 PdfService.cs 實作
□ Controller 注入 IPdfService
□ Controller 加入 ExportPdf Action
□ View 加入下載 PDF 按鈕
□ Program.cs 註冊 IPdfService
□ ViewModel 包含記錄模型類別
□ POST 查詢時將結果存入 TempData
□ PDF 包含標題、查詢期間、列印日期
□ PDF 包含頁碼（第 X 頁，共 Y 頁）
□ 數值欄位靠右對齊並顯示千分位
□ 包含合計列（若有數值欄位）
```

---

## 📋 適用模組對應表

| 模組名稱 | PDF 方法名稱 | 報表標題 |
|---------|-------------|---------|
| SalaryQuery | GenerateSalaryReportPdf | 薪資查詢報表 |
| FormQuery | GenerateFormQueryReportPdf | 表單查詢報表 |
| LeaveQuery | GenerateLeaveReportPdf | 請假查詢報表 |
| AttendanceQuery | GenerateAttendanceReportPdf | 出勤查詢報表 |

---

**更新日期**: 2025-12-16
**版本**: 1.0
