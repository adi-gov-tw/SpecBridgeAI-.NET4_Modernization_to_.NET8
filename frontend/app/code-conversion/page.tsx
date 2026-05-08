/**
 * 程式碼轉換頁面 - 增強版
 * 
 * 功能概述：
 * - 基於 fileId 自動啟動程式碼轉換
 * - 即時顯示轉換進度
 * - 完成後顯示資安掃描和功能驗證報告
 * - 提供迭代修正按鈕
 * - 手動下載功能
 * 
 * 技術特色：
 * - SignalR 即時進度更新
 * - 自動啟動轉換流程
 * - 整合報告顯示
 * - 迭代修正功能
 */
"use client"

// 強制動態渲染,避免在建置時預渲染
export const dynamic = 'force-dynamic'

import { useState, useEffect, Suspense } from "react"
import { useSearchParams, useRouter } from "next/navigation"
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card"
import { Progress } from "@/components/ui/progress"
import { Alert, AlertDescription } from "@/components/ui/alert"
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs"
import {
  CheckCircle, AlertCircle, Loader2, ArrowLeft, Home, Code, Download,
  Shield, FileCheck, RefreshCw, AlertTriangle, XCircle
} from "lucide-react"
import Link from "next/link"
import { TopNavigation } from "@/components/top-navigation"

// API base URL
const API_BASE = process.env.NEXT_PUBLIC_API_BASE_URL || (typeof window !== 'undefined' ? window.location.origin : '')

/**
 * 轉換任務的狀態
 */
interface ConversionJob {
  status: "idle" | "starting" | "converting" | "completed" | "failed"
  progress: number
  currentStep: string
  errorMessage?: string
}

/**
 * 資安弱點
 */
interface SecurityVulnerability {
  id: string
  type: string
  severity: string
  name: string
  description: string
  filePath: string
  lineNumber: number
  isFixed: boolean
  recommendation?: string
}

/**
 * 資安掃描結果
 */
interface SecurityScanResult {
  totalFilesScanned: number
  totalVulnerabilitiesFound: number
  vulnerabilitiesFixed: number
  vulnerabilitiesRemaining: number
  vulnerabilities: SecurityVulnerability[]
  summary: string
}

/**
 * UI 元素驗證項目
 */
interface UIElementValidation {
  name: string
  elementType: string
  isImplemented: boolean
  foundInFile?: string
  notes?: string
}

/**
 * 🆕 將技術性元素名稱轉換為白話文描述
 */
function convertToFriendlyName(technicalName: string): string {
  // 常見按鈕對照
  const buttonMappings: Record<string, string> = {
    'btnQuery': '查詢按鈕',
    'btnSearch': '搜尋按鈕',
    'btnClear': '清除按鈕',
    'btnExport': '匯出按鈕',
    'btnDownload': '下載按鈕',
    'btnSubmit': '送出按鈕',
    'btnSave': '儲存按鈕',
    'btnCancel': '取消按鈕',
    'btnDelete': '刪除按鈕',
    'btnAdd': '新增按鈕',
    'btnEdit': '編輯按鈕',
    'btnElectronicSignFormSubmit': '電子簽到送出按鈕',
    'DownloadButton': '下載按鈕',
  }
  
  if (buttonMappings[technicalName]) return buttonMappings[technicalName]

  // 常見欄位對照
  const fieldMappings: Record<string, string> = {
    'BeginDate': '開始日期',
    'EndDate': '結束日期',
    'StartDate': '開始日期',
    'EmpID': '員工編號',
    'EmpName': '員工姓名',
    'DeptName': '部門名稱',
    'SignDeptName': '簽到部門',
    'ClockInWayType': '簽到方式',
    'ClockInReasonType': '補卡原因',
    'ShowClock': '時間顯示',
    'searchkey': '搜尋關鍵字',
    'PasswordHint': '密碼提示',
    'ExportFormNo': '匯出單號',
    'ExportsalaryYMData': '匯出薪資年月',
    '資料表格': '資料表格',
  }
  
  if (fieldMappings[technicalName]) return fieldMappings[technicalName]

  // 表格欄位簡化
  if (technicalName.endsWith('Column')) {
    return technicalName.replace('Column', '') + ' 欄位'
  }
  if (technicalName.endsWith('Table')) {
    return '資料表格'
  }

  // PascalCase 拆解
  if (/^[A-Za-z]/.test(technicalName)) {
    return technicalName.replace(/([A-Z])/g, ' $1').trim()
  }

  return technicalName
}

/**
 * 功能驗證項目
 */
interface FeatureValidationItem {
  moduleName: string
  description: string
  status: "NotImplemented" | "PartiallyImplemented" | "Implemented"
  missingFeaturePoints: string[]
  controllers: string[]
  services: string[]
  views: string[]
  notes?: string  // 驗證備註
  // 🆕 UI 元素驗證
  expectedUIElements?: UIElementValidation[]
  implementedUIElementCount?: number
  totalUIElementCount?: number
  uiElementImplementationRate?: number
  // 🆕 手動新增標記
  isManuallyAdded?: boolean  // 是否為使用者手動新增的功能
}

/**
 * 功能驗證結果
 */
interface FeatureValidationResult {
  totalFeatures: number
  implementedFeatures: number
  partiallyImplementedFeatures: number
  missingFeatures: number
  implementationRate: number
  features: FeatureValidationItem[]
  summary: string
}

/**
 * 迭代報告
 */
interface IterationReport {
  conversionId: string
  iterationNumber?: number  // 🆕 當前迭代次數
  securityScanResult?: SecurityScanResult
  filteredVulnerabilities?: SecurityVulnerability[]  // 🆕 過濾後的弱點
  excludedVulnerabilitiesCount?: number  // 🆕 被排除的弱點數量
  exclusionReason?: string  // 🆕 排除原因
  featureValidationResult?: FeatureValidationResult
  buildErrors: Array<{
    errorCode: string
    message: string
    filePath: string
    lineNumber: number
  }>
  overallSummary: string
  requiresIteration: boolean
  priority: string
}

/**
 * 程式碼轉換頁面內容組件
 */
function CodeConversionPageContent() {
  const searchParams = useSearchParams()
  const router = useRouter()
  const fileId = searchParams.get('fileId')

  // 轉換任務狀態
  const [conversionJob, setConversionJob] = useState<ConversionJob>({
    status: 'idle',
    progress: 0,
    currentStep: '準備開始轉換...'
  })

  // 轉換 ID（用於下載）
  const [conversionId, setConversionId] = useState<string | null>(null)

  // 迭代報告
  const [iterationReport, setIterationReport] = useState<IterationReport | null>(null)

  // 迭代中狀態
  const [isIterating, setIsIterating] = useState(false)

  // 🆕 迭代次數追蹤（1-based）
  const [iterationCount, setIterationCount] = useState(1)

  // SignalR 連接
  const [signalRConnection, setSignalRConnection] = useState<any>(null)

  /**
   * 下載轉換結果
   */
  const downloadConvertedFiles = async (id: string) => {
    try {
      console.log('開始下載轉換結果:', id)
      const response = await fetch(`${API_BASE}/api/code-conversion/download/${id}`)
      
      if (!response.ok) {
        throw new Error(`下載失敗: ${response.status} ${response.statusText}`)
      }
      
      const blob = await response.blob()
      const url = window.URL.createObjectURL(blob)
      const a = document.createElement('a')
      a.href = url
      a.download = `converted_dotnet8_${new Date().toISOString().split('T')[0]}.zip`
      document.body.appendChild(a)
      a.click()
      window.URL.revokeObjectURL(url)
      document.body.removeChild(a)
      
      console.log('✅ 下載成功')
    } catch (error: any) {
      console.error('下載錯誤:', error)
      alert(`下載失敗: ${error.message}`)
    }
  }

  /**
   * 執行迭代修正
   */
  const runIteration = async () => {
    console.log('🔍 runIteration 被呼叫, conversionId:', conversionId, ', iterationReport:', iterationReport, ', 迭代次數:', iterationCount)
    
    if (!conversionId || !iterationReport) {
      console.warn('⚠️ 缺少必要資料 - conversionId:', conversionId, ', iterationReport:', iterationReport)
      return
    }

    try {
      setIsIterating(true)
      console.log('🔄 開始第', iterationCount, '次迭代修正:', conversionId)
      console.log('📋 迭代報告內容:', JSON.stringify(iterationReport, null, 2))

      const response = await fetch(`${API_BASE}/api/code-conversion/run-iteration`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json'
        },
        credentials: 'include',
        body: JSON.stringify({
          conversionId: conversionId,
          report: iterationReport,
          userMessage: '請根據報告內容進行修正',
          iterationNumber: iterationCount  // 🆕 發送迭代次數
        })
      })

      if (!response.ok) {
        throw new Error(`迭代啟動失敗: ${response.status}`)
      }

      const result = await response.json()
      console.log('✅ 迭代已啟動:', result)

      // 🆕 增加迭代次數
      setIterationCount(prev => prev + 1)

      // 更新 conversionId 為新的迭代 ID
      if (result.iterationId) {
        setConversionId(result.iterationId)
        
        // 加入新的群組以接收進度更新
        if (signalRConnection && signalRConnection.state === 'Connected') {
          await signalRConnection.invoke('JoinGroup', result.iterationId)
        }
      }

      // 重置狀態
      setConversionJob({
        status: 'converting',
        progress: 5,
        currentStep: `正在執行第 ${iterationCount} 次迭代修正...`
      })
      setIterationReport(null)

    } catch (error: any) {
      console.error('迭代啟動錯誤:', error)
      alert(`迭代啟動失敗: ${error.message}`)
    } finally {
      setIsIterating(false)
    }
  }

  /**
   * 初始化 SignalR 連接
   */
  useEffect(() => {
    const connection = new HubConnectionBuilder()
      .withUrl(`${API_BASE}/reportHub`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Information)
      .build()

    // 監聽進度更新事件
    connection.on('ConversionProgress', (data: any) => {
      console.log('📊 收到進度更新:', data)
      
      const isCompleted = data.progress >= 100 || 
                          data.status === 'Completed' || 
                          (data.message && data.message.includes('complete'))
      
      if (isCompleted) {
        console.log('🎉 進度顯示已完成，更新狀態為 completed')
        setConversionJob(prev => ({
          ...prev,
          status: 'completed',
          progress: 100,
          currentStep: data.message || '轉換完成！'
        }))
      } else {
        setConversionJob(prev => ({
          ...prev,
          progress: data.progress || prev.progress,
          currentStep: data.message || data.currentStep || prev.currentStep,
          status: data.status === 'Failed' ? 'failed' : 'converting'
        }))
      }
    })

    // 監聽完成事件
    connection.on('ConversionCompleted', (data: any) => {
      console.log('🎉 收到 ConversionCompleted 事件:', data)
      console.log('🔍 data.IterationReport:', data.IterationReport)
      console.log('🔍 data.iterationReport:', data.iterationReport)
      const completedConversionId = data.ConversionId || data.conversionId
      
      setConversionId(completedConversionId)
      setConversionJob(prev => ({
        ...prev,
        status: 'completed',
        progress: 100,
        currentStep: '轉換完成！'
      }))

      // 提取迭代報告（如果有）- 支援 PascalCase 和 camelCase
      const report = data.IterationReport || data.iterationReport
      console.log('📋 提取到的報告:', report)
      if (report) {
        setIterationReport(report)
      }
    })

    // 監聽錯誤事件
    connection.on('ConversionFailed', (data: any) => {
      console.error('轉換失敗:', data)
      setConversionJob({
        status: 'failed',
        progress: 0,
        currentStep: '轉換失敗',
        errorMessage: data.error || '發生未知錯誤'
      })
    })

    setSignalRConnection(connection)

    return () => {
      if (connection.state === 'Connected') {
        connection.stop()
      }
    }
  }, [])

  /**
   * 啟動轉換
   */
  const startConversion = async (fileId: string) => {
    try {
      setConversionJob({
        status: 'starting',
        progress: 0,
        currentStep: '正在啟動轉換程序...'
      })

      // 啟動 SignalR 連接
      if (signalRConnection && signalRConnection.state !== 'Connected') {
        try {
          await signalRConnection.start()
          console.log('SignalR 連接已建立')
        } catch (signalRError: any) {
          // 檢查是否是因為連接到錯誤的伺服器（返回 HTML 而非 SignalR 回應）
          const errorMessage = signalRError?.message || ''
          if (errorMessage.includes('<!DOCTYPE') || errorMessage.includes('404') || errorMessage.includes('HTML')) {
            throw new Error(
              `SignalR 連線失敗：無法連接到後端伺服器。\n\n` +
              `當前 API 位址: ${API_BASE}\n\n` +
              `可能原因：\n` +
              `1. 後端服務未啟動\n` +
              `2. 環境變數 NEXT_PUBLIC_API_BASE_URL 未正確設定\n` +
              `3. 前端與後端位址不匹配\n\n` +
              `請確認後端服務已啟動，並設定正確的 NEXT_PUBLIC_API_BASE_URL 環境變數指向後端 API 位址。`
            )
          }
          throw signalRError
        }
        
        await signalRConnection.invoke('JoinGroup', fileId)
      }

      // 調用後端 API 啟動轉換
      const response = await fetch(`${API_BASE}/api/ProjectAnalysis/start-multi-stage-conversion/${fileId}`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json'
        }
      })

      if (!response.ok) {
        const errorText = await response.text()
        throw new Error(`轉換啟動失敗: ${response.status} - ${errorText}`)
      }

      const result = await response.json()
      console.log('轉換已啟動:', result)
      
      if (result.ConversionId || result.conversionId) {
        const id = result.ConversionId || result.conversionId
        console.log('Conversion ID:', id)
        setConversionId(id)
      }

      setConversionJob({
        status: 'converting',
        progress: 5,
        currentStep: '正在分析功能清單...'
      })

    } catch (error: any) {
      console.error('啟動轉換時發生錯誤:', error)
      setConversionJob({
        status: 'failed',
        progress: 0,
        currentStep: '啟動失敗',
        errorMessage: error.message || '無法啟動轉換程序'
      })
    }
  }

  /**
   * 自動啟動轉換
   */
  useEffect(() => {
    if (fileId && signalRConnection && conversionJob.status === 'idle') {
      startConversion(fileId)
    }
  }, [fileId, signalRConnection])

  // 檢查是否有 fileId
  if (!fileId) {
    return (
      <div className="min-h-screen bg-gray-50">
        <TopNavigation />
        <main className="pt-8 pb-16">
          <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
            <div className="mb-8">
              <h1 className="text-4xl font-bold text-gray-900 mb-2">程式碼轉換</h1>
              <p className="text-base text-gray-600">AI 智能轉換為 .NET 8</p>
            </div>
            
            <Alert className="border-red-200 bg-red-50">
              <AlertCircle className="w-4 h-4 text-red-600" />
              <AlertDescription className="text-red-800">
                <div className="flex items-center justify-between">
                  <span>缺少專案 ID，請先完成前置步驟。</span>
                  <Link href="/feature-list">
                    <Button variant="outline" size="sm" className="ml-4">
                      返回功能清單
                    </Button>
                  </Link>
                </div>
              </AlertDescription>
            </Alert>
          </div>
        </main>
      </div>
    )
  }

  /**
   * 渲染資安報告
   */
  const renderSecurityReport = () => {
    const result = iterationReport?.securityScanResult
    if (!result) return null

    // 🆕 優先使用過濾後的弱點列表
    const displayVulnerabilities = iterationReport?.filteredVulnerabilities ?? 
      result.vulnerabilities.filter(v => !v.isFixed)
    const excludedCount = iterationReport?.excludedVulnerabilitiesCount ?? 0
    const exclusionReason = iterationReport?.exclusionReason

    return (
      <div className="space-y-4">
        <div className="grid grid-cols-4 gap-4">
          <div className="bg-blue-50 p-4 rounded-lg text-center">
            <div className="text-2xl font-bold text-blue-600">{result.totalFilesScanned}</div>
            <div className="text-sm text-gray-600">掃描檔案數</div>
          </div>
          <div className="bg-red-50 p-4 rounded-lg text-center">
            <div className="text-2xl font-bold text-red-600">{result.totalVulnerabilitiesFound}</div>
            <div className="text-sm text-gray-600">發現弱點</div>
          </div>
          <div className="bg-green-50 p-4 rounded-lg text-center">
            <div className="text-2xl font-bold text-green-600">{result.vulnerabilitiesFixed}</div>
            <div className="text-sm text-gray-600">已自動修正</div>
          </div>
          <div className="bg-orange-50 p-4 rounded-lg text-center">
            <div className="text-2xl font-bold text-orange-600">{displayVulnerabilities.length}</div>
            <div className="text-sm text-gray-600">待修正</div>
          </div>
        </div>

        {/* 排除資訊不再顯示於前端 */}

        {displayVulnerabilities.length > 0 && (
          <div className="space-y-2">
            <h4 className="font-semibold text-gray-700">待修正弱點列表</h4>
            {displayVulnerabilities.map((vuln, index) => (
              <div key={index} className="border rounded-lg p-3 bg-white">
                <div className="flex items-center gap-2 mb-2">
                  <span className={`px-2 py-1 rounded text-xs font-medium ${
                    vuln.severity === 'Critical' ? 'bg-red-100 text-red-800' :
                    vuln.severity === 'High' ? 'bg-orange-100 text-orange-800' :
                    vuln.severity === 'Medium' ? 'bg-yellow-100 text-yellow-800' :
                    'bg-gray-100 text-gray-800'
                  }`}>
                    {vuln.severity}
                  </span>
                  <span className="font-medium">{vuln.name}</span>
                </div>
                <p className="text-sm text-gray-600 mb-1">{vuln.description}</p>
                <p className="text-xs text-gray-500">{vuln.filePath}:{vuln.lineNumber}</p>
                {vuln.recommendation && (
                  <p className="text-xs text-blue-600 mt-1">建議: {vuln.recommendation}</p>
                )}
              </div>
            ))}
          </div>
        )}
      </div>
    )
  }

  /**
   * 渲染功能驗證報告
   */
  const renderFeatureReport = () => {
    const result = iterationReport?.featureValidationResult
    if (!result) return null

    return (
      <div className="space-y-4">
        <div className="grid grid-cols-4 gap-4">
          <div className="bg-blue-50 p-4 rounded-lg text-center">
            <div className="text-2xl font-bold text-blue-600">{result.totalFeatures}</div>
            <div className="text-sm text-gray-600">總功能數</div>
          </div>
          <div className="bg-green-50 p-4 rounded-lg text-center">
            <div className="text-2xl font-bold text-green-600">{result.implementedFeatures}</div>
            <div className="text-sm text-gray-600">已實作</div>
          </div>
          <div className="bg-yellow-50 p-4 rounded-lg text-center">
            <div className="text-2xl font-bold text-yellow-600">{result.partiallyImplementedFeatures}</div>
            <div className="text-sm text-gray-600">部分實作</div>
          </div>
          <div className="bg-red-50 p-4 rounded-lg text-center">
            <div className="text-2xl font-bold text-red-600">{result.missingFeatures}</div>
            <div className="text-sm text-gray-600">未實作</div>
          </div>
        </div>

        {/* 顯示所有功能狀態 */}
        {result.features && result.features.length > 0 && (
          <div className="space-y-2">
            <h4 className="font-semibold text-gray-700">功能驗證詳情</h4>
            {result.features.map((feature, index) => (
              <div key={index} className={`border rounded-lg p-3 ${feature.status === 'Implemented' ? 'bg-green-50' : 'bg-white'}`}>
                <div className="flex items-center gap-2 mb-2">
                  {feature.status === 'NotImplemented' ? (
                    <XCircle className="w-4 h-4 text-red-500" />
                  ) : feature.status === 'Implemented' ? (
                    <CheckCircle className="w-4 h-4 text-green-500" />
                  ) : (
                    <AlertTriangle className="w-4 h-4 text-yellow-500" />
                  )}
                  <span className="font-medium">{feature.moduleName}</span>
                  <span className={`px-2 py-1 rounded text-xs ${
                    feature.status === 'NotImplemented' ? 'bg-red-100 text-red-800' : 
                    feature.status === 'Implemented' ? 'bg-green-100 text-green-800' :
                    'bg-yellow-100 text-yellow-800'
                  }`}>
                    {feature.status === 'NotImplemented' ? '未實作' : 
                     feature.status === 'Implemented' ? '已實作' : '部分實作'}
                  </span>
                  {/* 🆕 顯示 UI 元素實作率 */}
                  {feature.totalUIElementCount && feature.totalUIElementCount > 0 && (
                    <span className="px-2 py-1 rounded text-xs bg-blue-100 text-blue-800">
                      UI: {feature.implementedUIElementCount || 0}/{feature.totalUIElementCount}
                    </span>
                  )}
                </div>
                
                {/* 對於已實作的功能，顯示簡化資訊 */}
                {feature.status === 'Implemented' ? (
                  <p className="text-sm text-green-700">
                    ✅ {feature.notes || '功能已完整實作'}
                  </p>
                ) : (
                  <>
                    <p className="text-sm text-gray-600 mb-2">{feature.description}</p>
                
                {/* 🆕 顯示 UI 元素驗證詳情 - 使用白話文 */}
                {feature.expectedUIElements && feature.expectedUIElements.length > 0 && (
                  <div className="mt-2 p-2 bg-blue-50 rounded text-sm">
                    <div className="font-medium text-gray-700 mb-2">📋 UI 元素驗證：</div>
                    <div className="grid grid-cols-2 gap-1">
                      {feature.expectedUIElements.map((elem, elemIdx) => (
                        <div key={elemIdx} className={`text-xs flex items-center gap-1 ${
                          elem.isImplemented ? 'text-green-600' : 'text-red-600'
                        }`}>
                          {elem.isImplemented ? '✅' : '❌'}
                          {/* 🆕 使用白話文顯示元素名稱 */}
                          <span className="font-medium">{convertToFriendlyName(elem.name)}</span>
                          <span className="text-gray-400">({elem.elementType})</span>
                        </div>
                      ))}
                    </div>
                    {/* 🆕 顯示缺失功能的白話文摘要 */}
                    {(() => {
                      const missingElements = feature.expectedUIElements?.filter(e => !e.isImplemented) || []
                      if (missingElements.length > 0) {
                        const missingFriendlyNames = missingElements
                          .slice(0, 5)
                          .map(e => convertToFriendlyName(e.name))
                        return (
                          <div className="mt-2 pt-2 border-t border-blue-200 text-xs text-orange-600">
                            ⚠️ UI 元素實作率 {Math.round((feature.implementedUIElementCount || 0) / (feature.totalUIElementCount || 1) * 100)}%，
                            缺失: {missingFriendlyNames.join('、')}
                            {missingElements.length > 5 && ` 等 ${missingElements.length} 項`}
                          </div>
                        )
                      }
                      return (
                        <div className="mt-2 pt-2 border-t border-blue-200 text-xs text-gray-600">
                          已轉出 {feature.implementedUIElementCount || 0} 個功能，
                          有 {(feature.totalUIElementCount || 0) - (feature.implementedUIElementCount || 0)} 個功能未轉出
                        </div>
                      )
                    })()}
                  </div>
                )}
                
                {/* 原有的驗證結果 - 當沒有 UI 元素時顯示（改成與 UI 元素版相同格式）*/}
                {(!feature.expectedUIElements || feature.expectedUIElements.length === 0) && (
                  <div className="mt-2 p-2 bg-blue-50 rounded text-sm">
                    <div className="font-medium text-gray-700 mb-2">📋 UI 元素驗證：</div>
                    <div className="grid grid-cols-2 gap-1">
                      {/* 顯示 View 檔案狀態 */}
                      {feature.views?.length > 0 ? (
                        <div className="text-xs flex items-center gap-1 text-green-600">
                          ✅ <span className="font-medium">前端頁面</span>
                          <span className="text-gray-400">(View: {feature.views.length})</span>
                        </div>
                      ) : feature.isManuallyAdded ? (
                        <div className="text-xs flex items-center gap-1 text-blue-600">
                          📝 <span className="font-medium">手動新增功能</span>
                          <span className="text-gray-400">(待生成)</span>
                        </div>
                      ) : (
                        <div className="text-xs flex items-center gap-1 text-red-600">
                          ❌ <span className="font-medium">前端頁面</span>
                          <span className="text-gray-400">(未找到 View)</span>
                        </div>
                      )}
                      
                      {/* 將缺失功能點以網格形式顯示 */}
                      {feature.missingFeaturePoints?.map((point, idx) => (
                        <div key={idx} className="text-xs flex items-center gap-1 text-red-600">
                          ❌ <span className="font-medium">{convertToFriendlyName(point)}</span>
                          <span className="text-gray-400">(功能項目)</span>
                        </div>
                      ))}
                    </div>
                    
                    {/* 顯示缺失摘要 */}
                    {feature.missingFeaturePoints?.length > 0 && (
                      <div className="mt-2 pt-2 border-t border-blue-200 text-xs text-orange-600">
                        ⚠️ 缺失功能點: {feature.missingFeaturePoints.slice(0, 5).map(p => convertToFriendlyName(p)).join('、')}
                        {feature.missingFeaturePoints.length > 5 && ` 等 ${feature.missingFeaturePoints.length} 項`}
                      </div>
                    )}
                  </div>
                )}
                
                {/* 顯示備註 */}
                {feature.notes && (
                  <div className="text-gray-500 text-xs mt-1 italic p-2 bg-gray-50 rounded">
                    💡 {feature.notes}
                  </div>
                )}
                  </>
                )}
              </div>
            ))}
          </div>
        )}
      </div>
    )
  }

  /**
   * 渲染建置錯誤
   */
  const renderBuildErrors = () => {
    const errors = iterationReport?.buildErrors
    if (!errors || errors.length === 0) return null

    return (
      <div className="space-y-2">
        {errors.map((error, index) => (
          <div key={index} className="border-l-4 border-red-500 pl-3 py-2 bg-red-50 rounded-r">
            <div className="font-mono text-sm text-red-800">
              <span className="font-bold">{error.errorCode}:</span> {error.message}
            </div>
            <div className="text-xs text-gray-500">
              {error.filePath}:{error.lineNumber}
            </div>
          </div>
        ))}
      </div>
    )
  }

  return (
    <div className="min-h-screen bg-gray-50">
      <TopNavigation />

      <main className="pt-8 pb-16">
        <div className="max-w-6xl mx-auto px-4 sm:px-6 lg:px-8">
          {/* 頁面標題 */}
          <div className="mb-8">
            <h1 className="text-4xl font-bold text-gray-900 mb-2">程式碼轉換</h1>
            <p className="text-base text-gray-600">AI 智能轉換為 .NET 8</p>
          </div>

          {/* 轉換進度卡片 */}
          <Card className="border-0 shadow-xl rounded-2xl mb-8">
            <CardHeader className="bg-gradient-to-r from-blue-50 via-indigo-50 to-purple-50 p-8">
              <CardTitle className="text-2xl text-gray-900 flex items-center gap-3">
                {conversionJob.status === 'completed' ? (
                  <>
                    <CheckCircle className="w-8 h-8 text-green-600" />
                    轉換完成
                  </>
                ) : conversionJob.status === 'failed' ? (
                  <>
                    <AlertCircle className="w-8 h-8 text-red-600" />
                    轉換失敗
                  </>
                ) : (
                  <>
                    <Loader2 className="w-8 h-8 text-blue-600 animate-spin" />
                    轉換進行中
                  </>
                )}
              </CardTitle>
            </CardHeader>
            
            <CardContent className="p-8">
              <div className="space-y-6">
                <div>
                  <div className="flex items-center justify-between mb-3">
                    <span className="text-lg font-semibold text-gray-900">
                      {conversionJob.currentStep}
                    </span>
                    <span className="text-2xl font-bold text-blue-600">
                      {Math.round(conversionJob.progress)}%
                    </span>
                  </div>
                  <Progress value={conversionJob.progress} className="h-6" />
                </div>

                {conversionJob.status === 'completed' && (
                  <Alert className="border-green-200 bg-green-50">
                    <CheckCircle className="w-4 h-4 text-green-600" />
                    <AlertDescription className="text-green-800">
                      <div className="flex items-center justify-between">
                        <div>
                          <p className="font-semibold">程式碼轉換已成功完成！</p>
                          <p className="text-sm mt-1">請檢視下方驗證報告，如需修正可點擊「迭代修正」按鈕。</p>
                        </div>
                        {conversionId && (
                          <Button
                            onClick={() => downloadConvertedFiles(conversionId)}
                            className="bg-green-600 hover:bg-green-700 text-white ml-4"
                          >
                            <Download className="w-4 h-4 mr-2" />
                            下載轉換結果
                          </Button>
                        )}
                      </div>
                    </AlertDescription>
                  </Alert>
                )}

                {conversionJob.status === 'failed' && (
                  <Alert className="border-red-200 bg-red-50">
                    <AlertCircle className="w-4 h-4 text-red-600" />
                    <AlertDescription className="text-red-800">
                      <div>
                        <p className="font-semibold mb-2">轉換過程發生錯誤</p>
                        <p>{conversionJob.errorMessage || '請稍後重試或聯絡技術支援。'}</p>
                      </div>
                    </AlertDescription>
                  </Alert>
                )}

                {(conversionJob.status === 'starting' || conversionJob.status === 'converting') && (
                  <Alert className="border-blue-200 bg-blue-50">
                    <Code className="w-4 h-4 text-blue-600" />
                    <AlertDescription className="text-blue-800">
                      <p>正在進行 AI 智能轉換，這可能需要幾分鐘時間...</p>
                      <p className="text-sm mt-1">請勿關閉此頁面</p>
                    </AlertDescription>
                  </Alert>
                )}
              </div>
            </CardContent>
          </Card>

          {/* 驗證報告區域 */}
          {conversionJob.status === 'completed' && iterationReport && (
            <Card className="border-0 shadow-xl rounded-2xl mb-8">
              <CardHeader className="bg-gradient-to-r from-purple-50 via-pink-50 to-red-50 p-6">
                <CardTitle className="text-xl text-gray-900 flex items-center gap-3">
                  <FileCheck className="w-6 h-6 text-purple-600" />
                  驗證報告
                  {iterationReport.requiresIteration && (
                    <span className="px-3 py-1 bg-orange-100 text-orange-800 text-sm rounded-full">
                      需要修正
                    </span>
                  )}
                </CardTitle>
                <p className="text-sm text-gray-600 mt-2">{iterationReport.overallSummary}</p>
              </CardHeader>
              
              <CardContent className="p-6">
                <Tabs defaultValue="security" className="w-full">
                  <TabsList className="grid w-full grid-cols-3">
                    <TabsTrigger value="security" className="flex items-center gap-2">
                      <Shield className="w-4 h-4" />
                      資安掃描
                      {(() => {
                        const count = iterationReport.filteredVulnerabilities?.length ?? 
                          iterationReport.securityScanResult?.vulnerabilitiesRemaining ?? 0
                        return count > 0 ? (
                          <span className="bg-red-500 text-white text-xs px-2 py-0.5 rounded-full">
                            {count}
                          </span>
                        ) : null
                      })()}
                    </TabsTrigger>
                    <TabsTrigger value="features" className="flex items-center gap-2">
                      <FileCheck className="w-4 h-4" />
                      功能驗證
                      {iterationReport.featureValidationResult?.missingFeatures ? (
                        <span className="bg-orange-500 text-white text-xs px-2 py-0.5 rounded-full">
                          {iterationReport.featureValidationResult.missingFeatures}
                        </span>
                      ) : null}
                    </TabsTrigger>
                    <TabsTrigger value="build" className="flex items-center gap-2">
                      <Code className="w-4 h-4" />
                      建置錯誤
                      {iterationReport.buildErrors?.length ? (
                        <span className="bg-red-500 text-white text-xs px-2 py-0.5 rounded-full">
                          {iterationReport.buildErrors.length}
                        </span>
                      ) : null}
                    </TabsTrigger>
                  </TabsList>
                  
                  <TabsContent value="security" className="mt-4">
                    {renderSecurityReport()}
                  </TabsContent>
                  
                  <TabsContent value="features" className="mt-4">
                    {renderFeatureReport()}
                  </TabsContent>
                  
                  <TabsContent value="build" className="mt-4">
                    {iterationReport.buildErrors?.length > 0 ? renderBuildErrors() : (
                      <div className="text-center py-8 text-gray-500">
                        <CheckCircle className="w-12 h-12 mx-auto mb-4 text-green-500" />
                        <p>沒有建置錯誤，專案可以成功編譯！</p>
                      </div>
                    )}
                  </TabsContent>
                </Tabs>

                {/* 迭代按鈕 */}
                {iterationReport.requiresIteration && (
                  <div className="mt-6 pt-6 border-t">
                    <div className="flex items-center justify-between">
                      <div>
                        <h4 className="font-semibold text-gray-900">需要迭代修正</h4>
                        <p className="text-sm text-gray-600">
                          基於上述問題清單，AI 將自動嘗試修正程式碼
                        </p>
                      </div>
                      <Button
                        onClick={runIteration}
                        disabled={isIterating}
                        className="bg-purple-600 hover:bg-purple-700 text-white px-6"
                      >
                        {isIterating ? (
                          <Loader2 className="w-4 h-4 mr-2 animate-spin" />
                        ) : (
                          <RefreshCw className="w-4 h-4 mr-2" />
                        )}
                        {isIterating ? '修正中...' : '執行迭代修正'}
                      </Button>
                    </div>
                  </div>
                )}
              </CardContent>
            </Card>
          )}

          {/* 底部導航區域 */}
          <div className="bg-gradient-to-r from-white via-gray-50 to-white border-t-2 border-gray-200 rounded-2xl shadow-xl p-6">
            <div className="flex justify-between items-center flex-wrap gap-4">
              <div className="flex items-center space-x-4">
                <Link href={`/feature-list?fileId=${fileId}`}>
                  <Button 
                    variant="outline" 
                    size="lg" 
                    className="px-8 py-6 text-base shadow-md hover:shadow-lg transition-all"
                  >
                    <ArrowLeft className="w-5 h-5 mr-2" />
                    返回功能清單
                  </Button>
                </Link>
              </div>
              
              <div className="flex items-center space-x-4">
                {conversionJob.status === 'completed' && (
                  <Link href="/">
                    <Button 
                      size="lg" 
                      className="bg-green-600 hover:bg-green-700 text-white px-8 py-6 text-base shadow-lg hover:shadow-xl transition-all"
                    >
                      <Home className="w-5 h-5 mr-2" />
                      前往首頁
                    </Button>
                  </Link>
                )}
              </div>
            </div>
          </div>
        </div>
      </main>
    </div>
  )
}

/**
 * 程式碼轉換頁面主組件
 */
export default function CodeConversionPage() {
  return (
    <Suspense fallback={
      <div className="flex items-center justify-center min-h-screen">
        <div className="text-center">
          <div className="animate-spin rounded-full h-12 w-12 border-b-2 border-primary mx-auto mb-4"></div>
          <p className="text-muted-foreground">載入中...</p>
        </div>
      </div>
    }>
      <CodeConversionPageContent />
    </Suspense>
  )
}
