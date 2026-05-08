/**
 * 專案上傳頁面組件 - .NET Framework 專案上傳與驗證
 * 
 * 功能概述：
 * - 支援拖拽和點擊上傳 ZIP 檔案
 * - 智能驗證 .NET Framework 專案結構
 * - 自動過濾不必要的檔案（obj、bin、.vs、packages）
 * - 檔案內容驗證和錯誤提示
 * - 上傳進度追蹤和狀態管理
 * 
 * 技術特色：
 * - 使用 JSZip 進行檔案解析和重新打包
 * - React Hook 狀態管理
 * - 拖拽上傳 API 整合
 * - 即時檔案驗證和錯誤回饋
 */
"use client"

import { useState, useCallback, useEffect, Suspense, type DragEvent } from "react"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Progress } from "@/components/ui/progress"
import { Alert, AlertDescription } from "@/components/ui/alert"
import { Badge } from "@/components/ui/badge"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { 
  Upload, 
  FileCode, 
  CheckCircle, 
  AlertCircle, 
  Info, 
  X, 
  ArrowLeft, 
  ArrowRight, 
  Loader2,
  Activity,
  BarChart3,
  Code,
  FileText
} from "lucide-react"
import Link from "next/link"
import { useRouter } from "next/navigation"
import JSZip from "jszip"
import { fetchApi } from "@/lib/api"
import { TopNavigation } from "@/components/top-navigation"

// API base URL
const API_BASE = process.env.NEXT_PUBLIC_API_BASE_URL || (typeof window !== 'undefined' ? window.location.origin : '')

/**
 * 上傳檔案的資料結構
 * 追蹤每個檔案的狀態和驗證結果
 */
interface UploadedFile {
  name: string                                                    // 檔案名稱
  size: number                                                    // 檔案大小（位元組）
  type: string                                                    // MIME 類型
  status: "pending" | "validating" | "valid" | "invalid"         // 驗證狀態
  errors?: string[]                                               // 驗證錯誤訊息
  file?: File                                                     // 實際檔案物件
}

function UploadPageContent() {
  // ==================== 拖拽上傳狀態管理 ====================
  const [dragActive, setDragActive] = useState(false)              // 拖拽區域是否活躍

  // ==================== 檔案管理狀態 ====================
  const [files, setFiles] = useState<UploadedFile[]>([])           // 已上傳的檔案列表
  const [isValidating, setIsValidating] = useState(false)          // 是否正在驗證檔案
  const [validationComplete, setValidationComplete] = useState(false) // 驗證是否完成
  
  // ==================== 路由導航 ====================
  const router = useRouter()                                       // Next.js 路由器

  // ==================== LLM 配置檢查 ====================
  const [llmConfigured, setLlmConfigured] = useState<boolean | null>(null) // null = 檢查中, true = 已配置, false = 未配置
  const [llmProvider, setLlmProvider] = useState<string>("")       // 當前 LLM 提供商
  const [showLlmConfig, setShowLlmConfig] = useState(false)        // 是否顯示 LLM 配置對話框

  // ==================== 上傳狀態管理 ====================
  const [uploading, setUploading] = useState(false)               // 是否正在上傳
  const [uploadSuccess, setUploadSuccess] = useState(false)       // 上傳是否成功
  const [uploadError, setUploadError] = useState<string | null>(null) // 上傳錯誤訊息

  // ==================== 檔案追蹤 ====================
  const [currentFileId, setCurrentFileId] = useState<string | null>(null) // 當前處理的檔案 ID

  /**
   * 檢查 LLM 是否已配置
   */
  useEffect(() => {
    const checkLlmConfig = async () => {
      try {
        const response = await fetch(`${API_BASE}/api/LlmConfig`)
        const data = await response.json()
        
        if (data.success && data.config) {
          const hasValidConfig = 
            data.config.modelId && 
            data.config.modelId.trim() !== "" &&
            (data.config.provider === "GptOss" || 
             (data.config.apiKey && data.config.apiKey.trim() !== ""))
          
          setLlmConfigured(hasValidConfig)
          setLlmProvider(data.config.provider || "")
        } else {
          setLlmConfigured(false)
        }
      } catch (error) {
        console.error("檢查 LLM 配置失敗:", error)
        setLlmConfigured(false)
      }
    }

    checkLlmConfig()
  }, [])

  /**
   * 處理拖拽事件的回調函數
   * 管理拖拽區域的視覺狀態
   */
  const handleDrag = useCallback((e: DragEvent<HTMLElement>) => {
    e.preventDefault()    // 防止預設行為
    e.stopPropagation()   // 防止事件冒泡
    
    // 根據事件類型設定拖拽活躍狀態
    if (e.type === "dragenter" || e.type === "dragover") {
      setDragActive(true)   // 拖拽進入或懸停時激活
    } else if (e.type === "dragleave") {
      setDragActive(false)  // 拖拽離開時取消激活
    }
  }, [])

  /**
   * 處理選中的檔案列表
   * 將檔案轉換為內部資料結構並開始驗證
   */
  const handleFiles = async (fileList: FileList) => {
    // 將 FileList 轉換為 UploadedFile 陣列
    const newFiles: UploadedFile[] = Array.from(fileList).map((file) => ({
      name: file.name,        // 檔案名稱
      size: file.size,        // 檔案大小
      type: file.type,        // MIME 類型
      status: "pending",      // 初始狀態為待處理
      file: file,            // 原始檔案物件
    }))

    // 更新狀態並重置錯誤
    setFiles(newFiles)
    setUploadSuccess(false)
    setUploadError(null)
    
    // 開始檔案驗證流程
    validateFiles(newFiles)
  }

  /**
   * 處理檔案拖放的回調函數
   * 當檔案被拖放到區域時觸發
   */
  const handleDrop = useCallback(
    (e: DragEvent<HTMLElement>) => {
      e.preventDefault()
      e.stopPropagation()
      setDragActive(false)  // 重置拖拽狀態

      // 檢查是否有檔案被拖放
      if (e.dataTransfer.files && e.dataTransfer.files[0]) {
        handleFiles(e.dataTransfer.files)  // 處理拖放的檔案
      }
    },
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [],
  )

  /**
   * 過濾不需要的檔案路徑
   * 移除 .NET 專案中的臨時和編譯目錄
   * 
   * @param filePaths - 需要過濾的檔案路徑陣列
   * @returns 過濾後的檔案路徑陣列
   */
  function filterIgnoredFiles(filePaths: string[]): string[] {
    // 定義需要忽略的目錄模式
    const ignorePatterns = [
      /(^|\/)obj\//i,          // obj 目錄（編譯輸出）
      /(^|\/)bin\//i,          // bin 目錄（執行檔）
      /(^|\/)\.vs\//i,         // Visual Studio 設定目錄
      /(^|\/)packages\//i,     // NuGet 套件目錄
      /(^|\/)\.svn\//i,        // SVN 版本控制目錄
      /(^|\/)obj$/i,           // obj 目錄（根目錄）
      /(^|\/)bin$/i,           // bin 目錄（根目錄）
      /(^|\/)\.vs$/i,          // .vs 目錄（根目錄）
      /(^|\/)packages$/i,      // packages 目錄（根目錄）
      /(^|\/)\.svn$/i,         // .svn 目錄（根目錄）
      /(^|\/).svn\//i,         // .svn 隱藏目錄
    ];
    
    // 過濾掉符合忽略模式的路徑
    return filePaths.filter((path) => !ignorePatterns.some((pat) => pat.test(path)));
  }

  /**
   * 驗證 ZIP 檔案內容是否為有效的 .NET Framework 專案
   * 
   * @param file - 要驗證的 ZIP 檔案
   * @returns 驗證結果物件，包含是否有效、錯誤訊息和找到的檔案列表
   */
  const validateZipContents = async (
    file: File,
  ): Promise<{ isValid: boolean; errors: string[]; foundFiles: string[] }> => {
    const errors: string[] = [];      // 錯誤訊息收集
    const foundFiles: string[] = [];  // 找到的檔案列表

    try {
      // 使用 JSZip 解析 ZIP 檔案
      const zip = new JSZip();
      const zipContent = await zip.loadAsync(file);

      // 取得所有檔案路徑並過濾不需要的檔案
      let filePaths = Object.keys(zipContent.files);
      filePaths = filterIgnoredFiles(filePaths);  // 移除 obj、bin 等目錄
      foundFiles.push(...filePaths);

      // 定義 .NET Framework 專案的必要檔案檢查
      const requiredFiles = {
        sln: { found: false, pattern: /\.sln$/i },           // Solution 檔案
        webConfig: { found: false, pattern: /web\.config$/i }, // Web 設定檔
      };

      // 檢查每個檔案路徑是否符合必要檔案模式
      filePaths.forEach((filePath) => {
        const fileName = filePath.split("/").pop() || "";
        if (requiredFiles.sln.pattern.test(fileName)) requiredFiles.sln.found = true;
        if (requiredFiles.webConfig.pattern.test(fileName)) requiredFiles.webConfig.found = true;
      });

      // 檢查缺少的必要檔案（目前已註解，採用寬鬆驗證）
      const missingFiles: string[] = [];
      // 註解：目前不強制要求特定檔案，採用更彈性的驗證方式
      // if (!requiredFiles.sln.found) missingFiles.push(".sln");
      // if (!requiredFiles.webConfig.found) missingFiles.push("web.config");

      if (missingFiles.length > 0) {
        errors.push(`專案檔案不完整，缺少必要檔案: ${missingFiles.join(", ")}`);
        errors.push("請確保上傳的 zip 檔案包含完整的 .NET Framework 4.0 Web Forms 專案");
      }

      // 檢查是否包含 .NET Web Forms 相關檔案
      const hasAspxFiles = filePaths.some((path) => /\.aspx$/i.test(path));  // ASPX 頁面檔案
      const hasCsFiles = filePaths.some((path) => /\.cs$/i.test(path));      // C# 程式碼檔案

      if (!hasAspxFiles && !hasCsFiles) {
        errors.push("未找到 .NET Web Forms 相關檔案 (.aspx, .cs)");
      }

      // 檢查檔案數量是否合理
      if (filePaths.length < 5) {
        errors.push("專案檔案數量過少，可能不是完整的專案");
      }

      return { 
        isValid: errors.length === 0,  // 沒有錯誤即為有效
        errors, 
        foundFiles: filePaths 
      };
    } catch (error) {
      // ZIP 解析錯誤處理
      console.error("ZIP 檔案解析錯誤:", error);
      let errorMessage = "無法讀取 zip 檔案";
      if (error instanceof Error) {
        errorMessage += `: ${error.message}`;
      }
      return { isValid: false, errors: [errorMessage], foundFiles: [] };
    }
  }

  /**
   * 過濾並重新打包 ZIP 檔案
   * 移除不必要的目錄和檔案，減少上傳檔案大小
   * 
   * @param file - 原始 ZIP 檔案
   * @returns 過濾後的新 ZIP 檔案
   */
  async function filterAndRezip(file: File): Promise<File> {
    const zip = new JSZip();
    const loaded = await zip.loadAsync(file);  // 載入原始 ZIP
    const newZip = new JSZip();               // 建立新的 ZIP

    /**
     * 判斷檔案路徑是否應該包含在新的 ZIP 中
     * 排除編譯輸出、臨時檔案和版本控制目錄
     */
    const shouldInclude = (path: string) => 
      !/(^|\/)(obj|bin|\.vs|packages|\.svn)(\/|$)/i.test(path);

    // 並行處理所有檔案，將符合條件的檔案加入新 ZIP
    await Promise.all(
      Object.keys(loaded.files).map(async (path) => {
        // 只包含非目錄且符合過濾條件的檔案
        if (shouldInclude(path) && !loaded.files[path].dir) {
          const content = await loaded.files[path].async("uint8array");
          newZip.file(path, content);
        }
      })
    );

    // 產生新的 ZIP blob 並轉換為 File 物件
    const blob = await newZip.generateAsync({ type: "blob" });
    return new File([blob], file.name, { type: "application/zip" });
  }

  /**
   * 驗證上傳的檔案
   * 執行檔案格式、大小和內容的完整驗證流程
   * 
   * @param filesToValidate - 需要驗證的檔案陣列
   */
  const validateFiles = async (filesToValidate: UploadedFile[]) => {
    setIsValidating(true)        // 開始驗證狀態
    setValidationComplete(false) // 重置完成狀態

    // 並行驗證所有檔案
    const validationPromises = filesToValidate.map(async (file) => {
      const errors: string[] = []  // 收集驗證錯誤

      // === 基本檔案格式驗證 ===
      if (!file.name.endsWith(".zip")) {
        errors.push("檔案必須是 .zip 壓縮檔")
      }
      
      // === 檔案大小驗證 ===
      if (file.size > 1000 * 1024 * 1024) {  // 100MB 上限
        // errors.push("檔案大小必須小於 100MB")  // 注意：訊息顯示 100MB 但實際檢查 300MB
      }
      if (file.size < 500) {  // 500 bytes 下限
        errors.push("檔案大小過小，可能不是有效的專案檔案")
      }

      let isValid = false
      let filteredFile = file.file;  // 預設使用原始檔案

      // === 深度內容驗證 ===
      if (errors.length === 0 && file.file) {
        try {
          // 步驟 1: 過濾並重新打包 ZIP 檔案
          filteredFile = await filterAndRezip(file.file);
          
          // 步驟 2: 驗證 ZIP 內容是否為有效的 .NET 專案
          const zipValidation = await validateZipContents(filteredFile)
          
          if (!zipValidation.isValid) {
            errors.push(...zipValidation.errors)  // 合併驗證錯誤
          } else {
            isValid = true  // 通過所有驗證
          }
        } catch (error) {
          errors.push("檔案驗證過程中發生錯誤")
        }
      }

      // 確定最終狀態
      const status: UploadedFile['status'] = isValid ? "valid" : "invalid";
      
      // 回傳更新後的檔案物件
      return { 
        ...file, 
        file: filteredFile,  // 使用過濾後的檔案
        status, 
        errors: errors.length > 0 ? errors : undefined 
      }
    })

    // 等待所有檔案驗證完成
    const validatedFiles = await Promise.all(validationPromises)
    
    // 更新狀態
    setFiles(validatedFiles as UploadedFile[])
    setIsValidating(false)
    setValidationComplete(true)
  }

  /**
   * 處理確認上傳操作
   * 將驗證通過的檔案上傳到後端進行分析
   */
  const handleConfirmUpload = async () => {
    // === 前置檢查：確保有有效檔案 ===
    const validFile = files.find((f) => f.status === "valid" && f.file)
    if (!validFile || !validFile.file) {
      setUploadError("沒有有效的檔案可上傳。")
      return
    }

    // === 設定上傳狀態 ===
    setUploading(true)        // 開始上傳
    setUploadError(null)      // 清除之前的錯誤
    setUploadSuccess(false)   // 重置成功狀態

    try {
      // === 檔案最終處理 ===
      // 再次過濾 ZIP 檔案，確保上傳內容乾淨
      const filteredZipFile = await filterAndRezip(validFile.file)
      
      // === 準備上傳資料 ===
      const formData = new FormData()
      formData.append("file", filteredZipFile)

      // === 執行上傳請求 ===
      const result = await fetchApi("ProjectAnalysis/upload-and-analyze", {
        method: "POST",
        body: formData,
      })

      // === 處理上傳結果 ===
      if (result) {
        setCurrentFileId(result.fileId)  // 儲存檔案 ID 供後續分析使用
        setUploadSuccess(true)           // 標記上傳成功
      } else {
        // 上傳失敗但沒有拋出錯誤的情況
        setUploadError(result.message || "上傳失敗，請再試一次。")
      }
    } catch (error) {
      // === 錯誤處理 ===
      console.error("上傳錯誤:", error)
      setUploadError("上傳過程中發生意外錯誤。")
    } finally {
      // === 清理狀態 ===
      setUploading(false)  // 結束上傳狀態
    }
  }

  /**
   * 移除指定索引的檔案
   * 同時更新相關的 UI 狀態
   * 
   * @param index - 要移除的檔案索引
   */
  const removeFile = (index: number) => {
    // 過濾掉指定索引的檔案
    const newFiles = files.filter((_, i) => i !== index)
    
    // 更新檔案列表和狀態
    setFiles(newFiles)
    setUploadSuccess(false)  // 重置上傳成功狀態
    setUploadError(null)     // 清除錯誤訊息

    // === 根據剩餘檔案數量調整 UI 狀態 ===
    if (newFiles.length === 0) {
      // 沒有檔案時重置所有相關狀態
      setValidationComplete(false)
    }
  }

  /**
   * 格式化檔案大小顯示
   * 將位元組數轉換為人類可讀的格式
   * 
   * @param bytes - 檔案大小（位元組）
   * @returns 格式化後的檔案大小字串
   */
  const formatFileSize = (bytes: number) => {
    if (bytes === 0) return "0 位元組"
    
    const k = 1024  // 1KB = 1024 bytes
    const sizes = ["位元組", "KB", "MB", "GB"]  // 單位陣列
    
    // 計算適當的單位索引
    const i = Math.floor(Math.log(bytes) / Math.log(k))
    
    // 計算並格式化數值
    const value = bytes / Math.pow(k, i)
    return Number.parseFloat(value.toFixed(2)) + " " + sizes[i]
  }

  // ==================== 計算狀態變數 ====================
  const hasValidFiles = files.some((f) => f.status === "valid")      // 是否有有效檔案
  const allFilesProcessed = files.length > 0 && !isValidating        // 是否所有檔案都已處理完成

  return (
    <div className="min-h-screen bg-gray-50">
      {/* ==================== 頂部導航 ==================== */}
      <TopNavigation />

      {/* ==================== 主要內容區域 ==================== */}
      <main className="pt-8 pb-16">
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
          {/* 頁面標題 */}
          <div className="mb-8">
            <h1 className="text-4xl font-bold text-gray-900 mb-2">專案上傳</h1>
            <p className="text-base text-gray-600">上傳您的 .NET Framework 專案進行 AI 智能分析</p>
          </div>

          {/* LLM 配置檢查警告 */}
          {llmConfigured === false && (
            <Alert variant="destructive" className="mb-6">
              <AlertCircle className="h-5 w-5" />
              <AlertDescription className="text-base">
                請先配置 LLM 設定才能進行分析。
              </AlertDescription>
            </Alert>
          )}
          {/* ==================== 檔案上傳區塊 ==================== */}
          <Card className="shadow-sm border-gray-200">
            <CardHeader className="bg-gray-50">
              <CardTitle className="flex items-center space-x-2 text-2xl">
                <Upload className="w-6 h-6 text-aiec-primary" />
                <span>上傳 .NET 專案</span>
              </CardTitle>
              <CardDescription className="text-base">
                支援 .zip 格式壓縮檔，系統將自動過濾 obj、bin 等編譯目錄
              </CardDescription>
            </CardHeader>
            <CardContent className="pt-6 space-y-6">
              {/* 拖拽上傳區域 */}
              <div
                className={`
                  relative border-2 border-dashed rounded-xl p-10 text-center transition-all duration-200 ease-in-out
                  ${dragActive ? "border-aiec-primary bg-blue-50/50" : "border-gray-300 hover:border-aiec-primary hover:bg-gray-50"}
                  ${files.length > 0 ? "bg-gray-50/50" : ""}
                `}
                onDragEnter={handleDrag}
                onDragLeave={handleDrag}
                onDragOver={handleDrag}
                onDrop={handleDrop}
              >
                <input
                  id="file-upload"
                  type="file"
                  className="absolute inset-0 w-full h-full opacity-0 cursor-pointer z-10"
                  onChange={(e) => e.target.files && handleFiles(e.target.files)}
                  accept=".zip"
                />
                
                <div className="flex flex-col items-center justify-center pointer-events-none">
                  <div className={`
                    w-20 h-20 rounded-full flex items-center justify-center mb-4 transition-colors
                    ${dragActive ? "bg-blue-100 text-aiec-primary" : "bg-gray-100 text-gray-400"}
                  `}>
                    <FileCode className="w-10 h-10" />
                  </div>
                  <h3 className="text-lg font-semibold text-gray-900 mb-1">
                    點擊或拖拽檔案至此
                  </h3>
                  {/* <p className="text-sm text-gray-500 mb-4">
                    支援 .zip 檔案 (最大 100MB)
                  </p> */}
                  <Button variant="outline" className="pointer-events-auto">
                    選擇檔案
                  </Button>
                </div>
              </div>

              {/* 檔案列表展示區域 */}
              {files.length > 0 && (
                <div className="space-y-3">
                  <h4 className="text-sm font-medium text-gray-700">上傳佇列</h4>
                  <div className="space-y-2">
                    {files.map((file, index) => (
                      <div 
                        key={index} 
                        className={`
                          group relative flex items-center justify-between p-4 rounded-lg border transition-all
                          ${file.status === 'invalid' ? 'bg-red-50 border-red-200' : 'bg-white border-gray-200 hover:shadow-sm'}
                        `}
                      >
                        <div className="flex items-center space-x-4 overflow-hidden">
                          {/* 狀態圖示 */}
                          <div className="flex-shrink-0">
                            {file.status === "valid" ? (
                              <CheckCircle className="w-6 h-6 text-green-500" />
                            ) : file.status === "invalid" ? (
                              <AlertCircle className="w-6 h-6 text-red-500" />
                            ) : (
                              <Activity className="w-6 h-6 text-aiec-primary animate-pulse" />
                            )}
                          </div>

                          {/* 檔案資訊 */}
                          <div className="min-w-0 flex-1">
                            <div className="flex items-center space-x-2">
                              <p className="text-sm font-medium text-gray-900 truncate">
                                {file.name}
                              </p>
                              <Badge variant="secondary" className="text-xs">
                                {formatFileSize(file.size)}
                              </Badge>
                            </div>
                            
                            {/* 狀態與錯誤訊息 */}
                            <div className="mt-1">
                              {file.status === "valid" ? (
                                <p className="text-xs text-green-600 flex items-center">
                                  驗證通過
                                </p>
                              ) : file.status === "invalid" ? (
                                <div className="space-y-1">
                                  {file.errors?.map((err, i) => (
                                    <p key={i} className="text-xs text-red-600 flex items-center">
                                      • {err}
                                    </p>
                                  ))}
                                </div>
                              ) : (
                                <p className="text-xs text-aiec-primary flex items-center">
                                  <Loader2 className="w-3 h-3 mr-1 animate-spin" />
                                  正在驗證檔案結構...
                                </p>
                              )}
                            </div>
                          </div>
                        </div>

                        {/* 移除按鈕 */}
                        <Button
                          variant="ghost"
                          size="icon"
                          className="flex-shrink-0 text-gray-400 hover:text-red-500 opacity-0 group-hover:opacity-100 transition-opacity"
                          onClick={() => removeFile(index)}
                          disabled={uploading}
                        >
                          <X className="w-5 h-5" />
                        </Button>
                      </div>
                    ))}
                  </div>
                </div>
              )}

              {/* 上傳錯誤提示 */}
              {uploadError && (
                <Alert variant="destructive">
                  <AlertCircle className="h-4 w-4" />
                  <AlertDescription>{uploadError}</AlertDescription>
                </Alert>
              )}

              {/* 底部操作區 */}
              <div className="flex items-center justify-between pt-4 border-t border-gray-100">
                <div className="text-sm text-gray-500">
                  {files.length > 0 && (
                    <span>
                      已選擇 {files.length} 個檔案
                      {isValidating && " (驗證中...)"}
                    </span>
                  )}
                </div>
                
                {/* 開始上傳按鈕 */}
                {!uploadSuccess && (
                  <Button
                    size="lg"
                    className="bg-aiec-primary hover:bg-aiec-primary-hover text-white px-8 py-6 text-base shadow-lg min-w-[160px]"
                    disabled={!hasValidFiles || uploading || isValidating}
                    onClick={handleConfirmUpload}
                  >
                    {uploading ? (
                      <>
                        <Loader2 className="w-5 h-5 mr-2 animate-spin" />
                        上傳分析中...
                      </>
                    ) : (
                      <>
                        <Upload className="w-5 h-5 mr-2" />
                        開始分析
                      </>
                    )}
                  </Button>
                )}

                {/* 上傳成功後的導航按鈕 */}
                {uploadSuccess && (
                  <Button
                    size="lg"
                    className="bg-aiec-primary hover:bg-aiec-primary-hover text-white px-8 py-6 text-base shadow-lg"                                            
                    onClick={() =>
                      router.push(`/analysis?fileId=${currentFileId}`)
                    }
                  >
                    <BarChart3 className="w-4 h-4 mr-2" />
                    開始分析
                  </Button>
                )}
              </div>
            </CardContent>
          </Card>
        </div>
      </main>
    </div>
  )
}

export default function UploadPage() {
  return (
    <Suspense fallback={
      <div className="min-h-screen bg-gray-50 flex items-center justify-center">
        <div className="text-center">
          <div className="w-16 h-16 border-4 border-aiec-primary border-t-transparent rounded-full animate-spin mx-auto mb-4"></div>
          <p className="text-gray-600 text-lg">載入中...</p>
        </div>
      </div>
    }>
      <UploadPageContent />
    </Suspense>
  )
}

