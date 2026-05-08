/**
 * 文件產生頁面組件 - AI 驅動的遷移文件自動產生系統
 * 
 * 功能概述：
 * - 系統管理界面風格的文件產生頁面
 * - 左側導航欄 + 主要內容區域布局
 * - 多種文件範本選擇（系統規格文件、功能清單、分析結果）
 * - 即時文件產生進度追蹤
 * - SignalR 即時通訊監控背景任務
 * - 自動 PDF 下載和檔案管理
 * - 支援批次文件產生和個別下載
 * 
 * 技術特色：
 * - 與首頁一致的系統管理界面風格
 * - 使用 SignalR 進行即時進度更新
 * - 整合自訂 PDF 下載器
 * - 背景任務狀態監控
 * - 檔案類型智能識別和命名
 * - 錯誤處理和重試機制
 */
"use client"

// 強制動態渲染,避免在建置時預渲染
export const dynamic = 'force-dynamic'

import { useState, Suspense, useRef, useMemo } from "react"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Progress } from "@/components/ui/progress"
import { Badge } from "@/components/ui/badge"
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs"
import { Alert, AlertDescription } from "@/components/ui/alert"
import { Checkbox } from "@/components/ui/checkbox"
import { 
  FileText, 
  Download, 
  RefreshCw, 
  Settings, 
  CheckCircle, 
  Clock, 
  FileCode, 
  Upload, 
  BarChart3, 
  Code, 
  Activity,
  X,
  ArrowLeft,
  ArrowRight
} from "lucide-react"
import Link from "next/link"
import { useSearchParams } from "next/navigation"
import { PDFDownloader } from "@/lib/downloader"
import { ReportStatusClient, ProgressInfo } from "@/lib/signalr_report_client_new";
import { fetchApi } from "@/lib/api";
import { TopNavigation } from "@/components/top-navigation"
import { useToast } from "@/hooks/use-toast"

/**
 * 文件範本介面
 * 定義可供產生的文件類型和屬性
 */
interface DocumentTemplate {
  id: string                                        // 唯一識別碼
  name: string                                      // 顯示名稱
  description: string                               // 詳細描述
  type: "sa" | "feature" | "test" | "analysis"      // 文件類型分類
  selected: boolean                                 // 是否被選中
}

/**
 * 已產生文件介面
 * 追蹤產生完成的文件狀態和下載連結
 */
interface GeneratedDocument {
  id: string
  name: string
  type: "sa" | "feature" | "test" | "analysis"
  generatedAt: Date
  status: "generating" | "ready" | "error"          // 產生狀態
  progress: number                                  // 產生進度 (0-100)
  downloadUrl?: string                              // 下載連結（可選）
  previewUrl?: string                               // 預覽連結（可選）
}

function DocumentationPageContent() {
  // ==================== Toast 通知 ====================
  const { toast } = useToast()
  
  // ==================== URL 參數和路由管理 ====================
  const searchParams = useSearchParams()                               // Next.js URL 查詢參數
  const fileIdRaw = searchParams.get("fileId")                        // 從 URL 取得檔案 ID
  const fileId = fileIdRaw && fileIdRaw !== 'null' ? fileIdRaw : null // 過濾 "null" 字符串
  
  // ==================== 文件範本狀態管理 ====================
  const [templates, setTemplates] = useState<DocumentTemplate[]>([
    {
      id: "sa-doc",
      name: "系統規格文件 (SA)",
      description: "目前系統架構、相依性和遷移需求的完整分析",
      type: "sa",
      selected: true,                                                 // 預設選中
    },
    // {
    //   id: "feature-list",
    //   name: "系統功能清單",
    //   description: "Web Forms 功能到 Razor Pages 對應的詳細對應與實作指引",
    //   type: "feature",
    //   selected: false,                                                 // 預設不選中
    // },
    {
      id: "analysis-results",
      name: "中介分析文件",
      description: "系統分析過程中產生的詳細分析結果",
      type: "analysis",
      selected: true,                                                // 預設選中
    },
  ])
  
  // ==================== 文件產生狀態管理 ====================
  const [isGenerating, setIsGenerating] = useState(false)            // 是否正在產生文件
  const [jobId, setJobId] = useState<string | null>(null)            // 背景任務 ID

  // ==================== SA 文件專用進度狀態 ====================
  const [saProgress, setSaProgress] = useState<ProgressInfo | null>(null)  // SA 文件進度資訊
  const [isSaGenerating, setIsSaGenerating] = useState(false)              // SA 文件是否正在產生

  /**
   * 切換文件範本選擇狀態
   * 
   * @param id - 範本 ID
   */
  const toggleTemplate = (id: string) => {
    setTemplates((prev) =>
      prev.map((template) => (template.id === id ? { ...template, selected: !template.selected } : template)),
    )
  }

  /**
   * 主要文件產生函數
   * 根據選擇的範本類型，調用不同的 API 端點產生文件
   */
  const generateDocuments = async () => {
    const selectedTemplates = templates.filter((t) => t.selected)      // 取得已選擇的範本
    if (selectedTemplates.length === 0) return                        // 沒有選擇任何範本就返回

    setIsGenerating(true)                                              // 設定產生中狀態

    try {
      const jobIds: string[] = []                                      // 收集背景任務 ID

      // === 處理系統規格文件 (SA) ===
      const hasSaDoc = selectedTemplates.some(t => t.id === 'sa-doc')
      if (hasSaDoc) {
        setIsSaGenerating(true)                                        // 設置 SA 文件產生狀態
        const result = await fetchApi(`Document/generate-sa/${fileId}`, {
          method: "POST",
          headers: {
            "Content-Type": "application/json",
          },
        })
        if (result?.jobId) {
          jobIds.push(result.jobId)                                    // 收集任務 ID
        }
      }

      // === 處理系統功能清單文件 ===
      const hasFeatureList = selectedTemplates.some(t => t.id === 'feature-list')
      if (hasFeatureList) {
        const result = await fetchApi(`Document/generate-module-list/${fileId}`, {
          method: "POST",
          headers: {
            "Content-Type": "application/json",
          },
        })
        if (result?.jobId) {
          jobIds.push(result.jobId)                                    // 收集任務 ID
        }
      }

      // === 處理中介分析文件 ===
      const hasAnalysisResults = selectedTemplates.some(t => t.id === 'analysis-results')
      if (hasAnalysisResults) {
        // 中介分析文件使用 fetch 方式下載，確保攜帶完整的瀏覽器上下文
        const currentDate = new Date().toISOString().slice(0, 10);
        const filename = `分析結果_${currentDate}.json`;

        try {
          // 使用 fetch API 下載，攜帶瀏覽器指紋相關的 headers
          const response = await fetch(`/api/Document/download-analysis-results/${fileId}`, {
            method: 'GET',
            credentials: 'include', // 確保攜帶 cookies
          });

          if (!response.ok) {
            throw new Error(`HTTP error! status: ${response.status}`);
          }

          const blob = await response.blob();
          const url = window.URL.createObjectURL(blob);
          const link = document.createElement('a');
          link.href = url;
          link.download = filename;
          link.style.display = 'none';
          document.body.appendChild(link);
          link.click();
          document.body.removeChild(link);
          window.URL.revokeObjectURL(url);
          console.log(`Download completed: ${filename}`);
        } catch (error) {
          console.error('Download error:', error);
          toast({
            variant: "destructive",
            title: "下載失敗",
            description: error instanceof Error ? error.message : "無法下載分析結果，請稍後再試。"
          })
        }
      }

      // === 背景任務監聽處理 ===
      if (jobIds.length > 0 && client) {
        // 設定主要監聽的任務 ID（目前只監聽第一個任務）
        setJobId(jobIds[0])
        await client.start(jobIds[0])                                  // 啟動 SignalR 監聽

        // 為其他任務創建額外的 SignalR 客戶端（如果有多個任務）
        if (jobIds.length > 1) {
          for (let i = 1; i < jobIds.length; i++) {
            const additionalClient = createSignalRClient()
            await additionalClient.start(jobIds[i])
          }
        }
        return                                                         // 等待 SignalR 回調處理完成
      }

      // === 處理只選擇中介文件的情況 ===
      const onlyAnalysisSelected = selectedTemplates.length === 1 && selectedTemplates[0].id === 'analysis-results'
      if (onlyAnalysisSelected) {
        // 中介文件已經在上面直接下載了，延遲設定完成狀態以提供用戶反饋
        setTimeout(() => setIsGenerating(false), 1000)
        return
      }
    } catch (error) {
      console.error('生成文件時發生錯誤:', error)
    }

    setIsGenerating(false)                                             // 重置產生狀態
  }

  /**
   * 創建 SignalR 客戶端
   * 用於即時監控文件產生進度和處理下載
   * 
   * @returns SignalR 客戶端實例
   */
  const createSignalRClient = () => {
    // 確保只在客戶端環境創建
    if (typeof window === 'undefined') {
      throw new Error('SignalR client can only be created in browser environment');
    }
    
    const apiBase = process.env.NEXT_PUBLIC_API_BASE_URL || window.location.origin;
    return new ReportStatusClient(
      `${apiBase}/reportHub`,
      
      // === 下載完成回調函數 ===
      (downloadUrl) => {
        // 根據下載 URL 智能判斷文件類型並設定合適的檔名
        let filename = "document.pdf";                                 // 預設檔名
        const currentDate = new Date().toISOString().slice(0, 10);     // 當前日期格式 YYYY-MM-DD

        console.log("Download URL:", downloadUrl);                     // 除錯日誌

        if (downloadUrl) {
          // === 檔案類型判斷邏輯 ===
          if (downloadUrl.includes("/download-sa/") || downloadUrl.includes("SystemArchitectureDocument")) {
            filename = `系統架構文件_${currentDate}.pdf`;
          } else if (downloadUrl.includes("/download-module-list/") || downloadUrl.includes("ModuleListDocument")) {
            filename = `功能模組清單_${currentDate}.pdf`;
          } else {
            // 如果 URL 判斷失敗，嘗試從 URL 路徑推斷檔案類型
            const urlParts = downloadUrl.split('/');
            const lastPart = urlParts[urlParts.length - 1];
            if (lastPart.includes('module') || lastPart.includes('Module')) {
              filename = `功能模組清單_${currentDate}.pdf`;
            } else if (lastPart.includes('sa') || lastPart.includes('Architecture')) {
              filename = `系統架構文件_${currentDate}.pdf`;
            }
          }
        }

        console.log("Download filename:", filename);                   // 除錯日誌

        // === 使用 PDF 下載器執行下載 ===
        PDFDownloader.getInstance().downloadFromURL(downloadUrl!, {
          onProgress: (progress) => {
            console.log(`Download progress: ${progress}%`);
          },
          onError: (error) => {
            console.error(`Download error: ${error}`);
          },
          onSuccess: () => {
            console.log(`Download successful: ${filename}`);
            // 下載成功後清除 SA 文件相關狀態
            setIsSaGenerating(false);
            setSaProgress(null);
          },
          filename: filename,
        });
      },
      
      // === 狀態變更回調函數 ===
      (status) => {
        console.log("目前報告狀態:", status);
        // 當文件產生完成或失敗時，重置所有相關狀態
        if (status === "Completed" || status === "Failed") {
          setIsGenerating(false);
          setIsSaGenerating(false);
          setSaProgress(null);
        }
      },
      
      // === 進度更新回調函數 ===
      (progressInfo) => {
        // 更新 SA 文件的詳細進度資訊
        console.log("SA 文件進度更新:", progressInfo);
        setSaProgress(progressInfo);
      }
    );
  }

  // 使用 useRef 確保 SignalR 客戶端只創建一次，並只在客戶端環境創建
  const clientRef = useRef<ReportStatusClient | null>(null)
  
  // 獲取 SignalR 客戶端（延遲初始化）
  const getClient = () => {
    if (!clientRef.current && typeof window !== 'undefined') {
      clientRef.current = createSignalRClient()
    }
    return clientRef.current
  }
  
  const client = getClient()

  /**
   * 根據文件類型取得對應的顏色樣式
   * 
   * @param type - 文件類型
   * @returns Tailwind CSS 類別字串
   */
  const getTypeColor = (type: string) => {
    switch (type) {
      case "sa":
        return "bg-blue-100 text-blue-800"        // 系統分析 - 藍色
      case "feature":
        return "bg-green-100 text-green-800"      // 功能對應 - 綠色
      case "test":
        return "bg-purple-100 text-purple-800"    // 測試 - 紫色
      case "analysis":
        return "bg-orange-100 text-orange-800"    // 分析結果 - 橘色
      default:
        return "bg-gray-100 text-gray-800"        // 預設 - 灰色
    }
  }

  /**
   * 根據文件類型取得對應的中文標籤
   * 
   * @param type - 文件類型
   * @returns 中文標籤字串
   */
  const getTypeLabel = (type: string) => {
    switch (type) {
      case "sa":
        return "系統分析文件"
      case "feature":
        return "功能對應"
      case "test":
        return "測試"
      case "analysis":
        return "程式結構文件"
      default:
        return "文件"
    }
  }
  
  // 計算已選擇的文件範本數量
  const selectedCount = templates.filter((t) => t.selected).length

  return (
    <div className="min-h-screen bg-gray-50">
      {/* ==================== 頂部導航 ==================== */}
      <TopNavigation />

      {/* ==================== 主要內容區域 ==================== */}
      <main className="pt-8 pb-16">
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
          {/* 頁面標題 */}
          <div className="mb-8">
            <h1 className="text-4xl font-bold text-gray-900 mb-2">文件產生</h1>
            <p className="text-base text-gray-600">產生轉碼相關技術文件</p>
          </div>

          {/* 錯誤提示：沒有 fileId */}
          {!fileId && (
            <Alert className="mb-8 border-red-200 bg-red-50">
              <AlertDescription className="text-red-800">
                <div className="flex items-center justify-between">
                  <span>請先上傳並分析專案，才能產生文件。</span>
                  <Link href="/">
                    <Button variant="outline" size="sm" className="ml-4">
                      返回首頁
                    </Button>
                  </Link>
                </div>
              </AlertDescription>
            </Alert>
          )}

          {/* ==================== 主要內容容器 ==================== */}
          <div className="space-y-8">
            {/* 產生進度狀態列 - 僅在產生時顯示 */}
            {isGenerating && (
              <div className="bg-gradient-to-r from-blue-50 to-indigo-50 rounded-lg p-4 border border-blue-100 shadow-sm">
                <div className="flex items-center justify-between">
                  <div className="flex items-center space-x-4">
                    <div className="relative w-10 h-10">
                      <div className="w-10 h-10 border-4 border-blue-200 border-t-blue-600 rounded-full animate-spin"></div>
                      <div className="absolute inset-0 flex items-center justify-center">
                        <FileText className="w-4 h-4 text-blue-600" />
                      </div>
                    </div>
                    <div>
                      <p className="text-base font-semibold text-gray-900">
                        {isSaGenerating ? "正在產生系統規格文件..." : "正在處理文件..."}
                      </p>
                      {isSaGenerating && saProgress && (
                        <p className="text-sm text-gray-600 mt-0.5">
                          {Math.round(saProgress.progress)}% - {saProgress.currentSection}
                        </p>
                      )}
                    </div>
                  </div>
                </div>
                
                {/* 詳細進度條 */}
                {isSaGenerating && saProgress && (
                  <div className="mt-4 pt-4 border-t border-blue-200">
                    <div className="flex items-center justify-between text-sm text-gray-600 mb-2">
                      <span>整體進度：{saProgress.completedSections}/{saProgress.totalSections} 章節</span>
                      <span className="font-semibold text-blue-600">{Math.round(saProgress.progress)}%</span>
                    </div>
                    <Progress value={saProgress.progress} className="h-2.5" />
                  </div>
                )}
              </div>
            )}

            {/* 文件選擇區域 */}
            <div className="grid grid-cols-1 lg:grid-cols-3 gap-8">
              {/* 左側：文件範本列表 */}
              <div className="lg:col-span-2 space-y-6">
                <div className="flex items-center justify-between">
                  <h3 className="text-xl font-bold text-gray-900 flex items-center gap-2">
                    <CheckCircle className="w-5 h-5 text-green-600" />
                    選擇要產生的文件
                  </h3>
                  <Badge variant="outline" className="px-3 py-1">
                    已選 {selectedCount} 項
                  </Badge>
                </div>

                <div className="grid gap-4">
                  {templates.map((template) => (
                    <div
                      key={template.id}
                      className={`
                        relative p-4 rounded-xl border-2 transition-all cursor-pointer hover:shadow-md
                        ${template.selected 
                          ? "border-aiec-primary bg-blue-50" 
                          : "border-gray-200 bg-white hover:border-blue-300"}
                      `}
                      onClick={() => toggleTemplate(template.id)}
                    >
                      <div className="flex items-start gap-4">
                        <div className="pt-1">
                          <Checkbox 
                            checked={template.selected}
                            className="data-[state=checked]:bg-aiec-primary data-[state=checked]:border-aiec-primary"
                          />
                        </div>
                        <div className="flex-1">
                          <div className="flex items-center justify-between mb-1">
                            <h4 className={`font-semibold ${template.selected ? "text-aiec-primary" : "text-gray-900"}`}>
                              {template.name}
                            </h4>
                            <Badge className={`${getTypeColor(template.type)} border-0`}>
                              {getTypeLabel(template.type)}
                            </Badge>
                          </div>
                          <p className="text-sm text-gray-600 leading-relaxed">
                            {template.description}
                          </p>
                        </div>
                      </div>
                    </div>
                  ))}
                </div>
              </div>

              {/* 右側：操作與說明 */}
              <div className="space-y-6">
                <Card className="border-0 shadow-lg bg-white">
                  <CardHeader>
                    <CardTitle className="text-lg">操作面板</CardTitle>
                    <CardDescription>
                      確認選擇後開始產生
                    </CardDescription>
                  </CardHeader>
                  <CardContent className="space-y-4">
                    <Button 
                      className="w-full bg-aiec-primary hover:bg-aiec-primary-hover text-white py-6 text-lg shadow-lg transition-transform active:scale-95"
                      onClick={generateDocuments}
                      disabled={isGenerating || selectedCount === 0}
                    >
                      {isGenerating ? (
                        <>
                          <RefreshCw className="w-5 h-5 mr-2 animate-spin" />
                          處理中...
                        </>
                      ) : (
                        <>
                          <Settings className="w-5 h-5 mr-2" />
                          開始產生文件
                        </>
                      )}
                    </Button>

                    {/* <div className="bg-gray-50 rounded-lg p-4 text-sm text-gray-600 space-y-2">
                      <p className="font-medium flex items-center gap-2">
                        <Clock className="w-4 h-4 text-gray-400" />
                        預估時間：
                      </p>
                      <ul className="list-disc list-inside pl-1 space-y-1 text-xs">
                        <li>系統規格文件：約 3-5 分鐘</li>
                        <li>分析結果文件：即時下載</li>
                      </ul>
                    </div> */}
                  </CardContent>
                </Card>

                {/* 下載說明 */}
                <Card className="border-gray-200">
                  <CardHeader className="pb-3">
                    <CardTitle className="text-base flex items-center gap-2">
                      <Download className="w-4 h-4 text-gray-500" />
                      下載說明
                    </CardTitle>
                  </CardHeader>
                  <CardContent className="text-sm text-gray-600">
                    <p>
                      文件產生完成後，瀏覽器將會自動下載 PDF 或 JSON 檔案。請確保允許此網站的彈出視窗。
                    </p>
                  </CardContent>
                </Card>

                {/* 手動下載區域 */}
                {fileId && (
                  <Card className="border-gray-200">
                    <CardHeader className="pb-3">
                      <CardTitle className="text-base flex items-center gap-2">
                        <FileText className="w-4 h-4 text-gray-500" />
                        手動下載
                      </CardTitle>
                      <CardDescription>
                        如果自動下載失敗，可使用以下按鈕
                      </CardDescription>
                    </CardHeader>
                    <CardContent className="space-y-3">
                      <Button 
                        variant="outline" 
                        size="sm" 
                        className="w-full justify-start"
                        onClick={() => {
                          const apiBase = process.env.NEXT_PUBLIC_API_BASE_URL || window.location.origin;
                          const currentDate = new Date().toISOString().slice(0, 10);
                          PDFDownloader.getInstance().downloadFromURL(
                            `${apiBase}/api/Document/download-sa-by-fileid/${fileId}`,
                            {
                              filename: `系統架構文件_${currentDate}.pdf`,
                              onError: (error) => console.error('SA 文件下載失敗:', error),
                              onSuccess: () => console.log('SA 文件下載成功')
                            }
                          );
                        }}
                      >
                        <FileCode className="w-4 h-4 mr-2" />
                        下載系統規格文件 (SA)
                      </Button>
                      <Button 
                        variant="outline" 
                        size="sm" 
                        className="w-full justify-start"
                        onClick={async () => {
                          const currentDate = new Date().toISOString().slice(0, 10);
                          const filename = `分析結果_${currentDate}.json`;
                          
                          try {
                            // 使用 fetchApi 取得 response 對象
                            const response = await fetchApi<Response>(`document/download-analysis-results/${fileId}`, {
                              method: 'GET',
                              credentials: 'include',
                              rawResponse: true,
                            });

                            const blob = await response.blob();
                            const url = window.URL.createObjectURL(blob);
                            const link = document.createElement('a');
                            link.href = url;
                            link.download = filename;
                            link.style.display = 'none';
                            document.body.appendChild(link);
                            link.click();
                            document.body.removeChild(link);
                            window.URL.revokeObjectURL(url);
                            
                            toast({
                              title: "下載成功",
                              description: `已下載 ${filename}`
                            });
                          } catch (error) {
                            console.error('下載失敗:', error);
                            toast({
                              variant: "destructive",
                              title: "下載失敗",
                              description: error instanceof Error ? error.message : "無法下載分析結果"
                            });
                          }
                        }}
                      >
                        <BarChart3 className="w-4 h-4 mr-2" />
                        下載中介分析文件 (JSON)
                      </Button>
                    </CardContent>
                  </Card>
                )}
              </div>
            </div>

            {/* ==================== 底部導航區域 ==================== */}
            {fileId && (
              <div className="mt-8 bg-gradient-to-r from-white via-gray-50 to-white border-t-2 border-gray-200 rounded-2xl shadow-2xl p-6">
                <div className="flex justify-between items-center flex-wrap gap-4">
                  <div className="flex items-center space-x-4">
                    <Link href={`/analysis?fileId=${fileId}`}>
                      <Button variant="outline" size="lg" className="px-8 py-6 text-base shadow-md hover:shadow-lg transition-all">
                        <ArrowLeft className="w-5 h-5 mr-2" />
                        返回專案分析
                      </Button>
                    </Link>
                  </div>
                  
                  <div className="flex items-center space-x-4">
                    <Link href={`/feature-list?fileId=${fileId}`}>
                      <Button size="lg" className="bg-aiec-primary hover:bg-aiec-primary-hover text-white px-8 py-6 text-base shadow-xl hover:shadow-2xl transition-all">
                        下一步：功能清單
                        <ArrowRight className="w-5 h-5 ml-2" />
                      </Button>
                    </Link>
                  </div>
                </div>
              </div>
            )}
          </div>
        </div>
      </main>
    </div>
  )
}

export default function DocumentationPage() {
  return (
    <Suspense fallback={
      <div className="flex items-center justify-center min-h-screen">
        <div className="text-center">
          <div className="animate-spin rounded-full h-12 w-12 border-b-2 border-primary mx-auto mb-4"></div>
          <p className="text-muted-foreground">載入中...</p>
        </div>
      </div>
    }>
      <DocumentationPageContent />
    </Suspense>
  )
}
