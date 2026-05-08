/**
 * 功能清單編輯頁面組件 - 系統功能清單檢視與編輯
 * 
 * 功能概述：
 * - 系統管理界面風格的功能清單編輯頁面
 * - 左側導航欄 + 主要內容區域布局
 * - 顯示從專案分析結果提取的系統功能清單
 * - 支援新增、編輯、刪除功能項目
 * - 支援新增和管理錯誤代碼 (Error Code)
 * - 儲存編輯後的功能清單回 analysis_results.json
 * 
 * 技術特色：
 * - 與首頁一致的系統管理界面風格
 * - 使用 React Hooks 進行狀態管理
 * - 整合 Shadcn UI Table 元件
 * - 即時編輯功能
 */
'use client'

// 強制動態渲染,避免在建置時預渲染
export const dynamic = 'force-dynamic'

import React, { useState, useEffect, Suspense } from 'react'
import { useSearchParams, useRouter } from 'next/navigation'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Textarea } from '@/components/ui/textarea'
import { Badge } from '@/components/ui/badge'
import { Alert, AlertDescription } from '@/components/ui/alert'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'
import {
  Menu,
  X,
  Plus,
  Save,
  AlertCircle,
  CheckCircle,
  Trash2,
  ArrowLeft,
  ArrowRight,
  List
} from 'lucide-react'
import Link from 'next/link'
import { fetchApi } from '@/lib/api'
import { TopNavigation } from '@/components/top-navigation'

/**
 * 系統功能的資料結構
 */
interface SystemFunction {
  functionId: string
  functionName: string
  category: string                 // 模組名稱（資料夾名稱）
  description: string
  businessValue: string
  userRoles?: string[]
  relatedPages?: string[]
  priority?: string
  complexityLevel?: string
  input?: string                   // 📥 輸入（使用者提供什麼資料）
  output?: string                  // 📤 輸出（系統回傳什麼結果）
  uiDescription?: string           // 🆕 前端UI元件描述 (從 PageFunctions.UIElements 整合)
  frontendUI?: string              // 🆕 前端UI元件描述 (後端返回的欄位名稱，camelCase)
  isManuallyAdded?: boolean        // 🆕 標記是否為使用者手動新增（非程式碼分析得出）
}

/**
 * FeatureListPageContent - 功能清單編輯頁面主要內容組件
 * 
 * 這是功能清單頁面的核心組件，負責：
 * 1. 顯示從專案分析中提取的系統功能列表
 * 2. 提供新增、編輯、刪除功能項目的介面
 * 3. 管理錯誤代碼 (Error Codes) 的收集
 * 4. 將確認後的功能清單儲存回後端
 * 
 * 這個頁面是產生最終文檔前的關鍵步驟，確保 AI 分析的結果
 * 符合使用者的實際需求。
 */
function FeatureListPageContent() {
  // ==================== URL 參數和路由管理 ====================
  const searchParams = useSearchParams()
  const router = useRouter()
  const fileId = searchParams.get('fileId') // 專案檔案 ID


  // ==================== 功能清單狀態管理 ====================
  const [functions, setFunctions] = useState<SystemFunction[]>([])    // 系統功能列表
  const [errorCodes, setErrorCodes] = useState<string[]>([])          // 錯誤代碼列表
  const [isLoading, setIsLoading] = useState(true)                    // 載入中狀態
  const [isSaving, setIsSaving] = useState(false)                     // 儲存中狀態
  const [saveSuccess, setSaveSuccess] = useState(false)               // 儲存成功提示
  const [saveError, setSaveError] = useState<string | null>(null)     // 儲存錯誤訊息

  // ==================== 對話框狀態 ====================
  const [isAddFunctionDialogOpen, setIsAddFunctionDialogOpen] = useState(false)   // 新增功能對話框開關
  const [isAddErrorCodeDialogOpen, setIsAddErrorCodeDialogOpen] = useState(false) // 新增錯誤代碼對話框開關
  const [newErrorCode, setNewErrorCode] = useState('')                            // 新增錯誤代碼輸入內容

  // ==================== 新增功能表單狀態 ====================
  // 用於暫存新增功能對話框中的輸入資料
  const [newFunction, setNewFunction] = useState<SystemFunction>({
    functionId: '',
    functionName: '',
    category: '',
    description: '',
    businessValue: '',
    input: '',
    output: '',
    uiDescription: ''  // 🆕 前端UI元件描述
  })

  /**
   * 載入功能清單和錯誤代碼
   * 在組件掛載或 fileId 變更時執行
   */
  useEffect(() => {
    // 確保只在客戶端執行且有 fileId
    if (typeof window !== 'undefined') {
      if (fileId) {
        loadData()
      } else {
        // 沒有 fileId，停止載入但不顯示錯誤
        setIsLoading(false)
      }
    }
  }, [fileId])

  /**
   * 非同步載入資料函數
   * 從後端 API 獲取 system-functions 和 error-codes
   */
  const loadData = async () => {
    if (!fileId || typeof window === 'undefined') return

    setIsLoading(true)
    setSaveError(null)  // 清除之前的錯誤
    
    try {
      console.log('開始載入功能清單，fileId:', fileId)
      
      // 載入系統功能清單
      const functionsData = await fetchApi(`Document/system-functions/${fileId}`)
      console.log('功能清單載入成功:', functionsData)
      setFunctions(functionsData || [])

      // 載入錯誤代碼
      const errorCodesData = await fetchApi(`Document/error-codes/${fileId}`)
      console.log('錯誤代碼載入成功:', errorCodesData)
      setErrorCodes(errorCodesData || [])
    } catch (error) {
      console.error('載入資料失敗:', error)
      setSaveError(`載入資料失敗：${error instanceof Error ? error.message : '請確認後端服務是否正常運行'}`)
    } finally {
      setIsLoading(false)
    }
  }

  /**
   * 儲存功能清單和錯誤代碼到後端
   * 同時更新 system-functions 和 error-codes
   */
  const handleSave = async () => {
    if (!fileId) return

    setIsSaving(true)
    setSaveSuccess(false)
    setSaveError(null)

    try {
      // 步驟 1: 儲存功能清單
      await fetchApi(`Document/system-functions/${fileId}`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
        },
        body: JSON.stringify(functions),
      })

      // 步驟 2: 儲存錯誤代碼
      await fetchApi(`Document/error-codes/${fileId}`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
        },
        body: JSON.stringify(errorCodes),
      })

      // 顯示成功訊息 3 秒
      setSaveSuccess(true)
      setTimeout(() => setSaveSuccess(false), 3000)
    } catch (error) {
      console.error('儲存失敗:', error)
      setSaveError('儲存失敗，請稍後再試')
    } finally {
      setIsSaving(false)
    }
  }

  /**
   * 處理新增功能
   * 將新功能加入列表並重置表單
   * 自動生成唯一的 functionId，並標記為手動新增
   */
  const handleAddFunction = () => {
    if (!newFunction.category || !newFunction.functionName) {
      return // 必填欄位檢查：來源模組和項目名稱
    }

    // 自動生成唯一的 functionId（使用時間戳）
    const generatedId = `FUNC_${Date.now()}`
    
    // 🆕 標記為手動新增，讓 LLM 可以基於文字描述生成全新程式碼
    setFunctions([...functions, { ...newFunction, functionId: generatedId, isManuallyAdded: true }])
    // 重置表單
    setNewFunction({
      functionId: '',
      functionName: '',
      category: '',
      description: '',
      businessValue: '',
      input: '',
      output: '',
      uiDescription: ''  // 🆕 前端UI元件描述
    })
    setIsAddFunctionDialogOpen(false)
  }

  /**
   * 處理刪除功能
   * @param functionId - 要刪除的功能 ID
   */
  const handleDeleteFunction = (functionId: string) => {
    setFunctions(functions.filter(f => f.functionId !== functionId))
  }

  /**
   * 處理更新功能欄位
   * 實現表格內的即時編輯功能
   */
  const handleUpdateFunction = (functionId: string, field: keyof SystemFunction, value: string) => {
    setFunctions(functions.map(f =>
      f.functionId === functionId ? { ...f, [field]: value } : f
    ))
  }

  /**
   * 處理新增錯誤代碼
   * 將新的錯誤訊息加入列表
   */
  const handleAddErrorCode = () => {
    if (newErrorCode.trim()) {
      setErrorCodes([...errorCodes, newErrorCode.trim()])
      setNewErrorCode('')
      setIsAddErrorCodeDialogOpen(false)
    }
  }

  /**
   * 處理刪除錯誤代碼
   * 從錯誤代碼列表中移除指定索引的項目
   * 
   * @param index - 要刪除的錯誤代碼索引
   */
  const handleDeleteErrorCode = (index: number) => {
    setErrorCodes(errorCodes.filter((_, i) => i !== index))
  }

  // ==================== 組件 UI 渲染 ====================
  // 
  // 🔧 JSX 結構層次說明（修復後的正確結構）：
  // 
  // <div className="min-h-screen">           ← Level 1: 最外層容器（261行開，617行閉）
  //   <TopNavigation />                      ← Level 2: 頂部導航欄
  //   <main>                                 ← Level 2: 主內容區（263行開，483行閉）
  //     <div className="max-w-7xl">          ← Level 3: 寬度限制容器（264行開，482行閉）
  //       <div className="mb-8">             ← Level 4: 標題區塊（266-271行）
  //       </div>                             
  //       <div className="p-8">              ← Level 4: 內容容器（274行開，481行閉）
  //         <div className="max-w-7xl">      ← Level 5: 內層容器（275行開，480行閉）
  //           ...功能清單表格、錯誤代碼等
  //         </div>
  //       </div>
  //     </div>
  //   </main>
  //   <Dialog>...</Dialog>                   ← Level 2: 各種對話框
  // </div>
  //
  // ⚠️ 之前的錯誤：第274行的 <div className="p-8"> 缺少縮排，導致編譯器誤判結構
  //
  return (
    <div className="min-h-screen bg-gray-50">
      <TopNavigation />
      <main className="pt-8 pb-16">
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
          {/* ==================== 主要內容容器 ==================== */}
          <div className="p-8">
          <div className="max-w-7xl mx-auto space-y-8">
            {/* 載入狀態 - 現代化設計 */}
            {isLoading && (
              <div className="flex justify-center items-center min-h-[500px]">
                <div className="text-center">
                  {/* 清爽的白色卡片 */}
                  <div className="bg-white rounded-2xl shadow-lg p-12 border border-gray-100">
                    {/* 動態載入圖標組 - 使用品牌色 */}
                    <div className="relative w-24 h-24 mx-auto mb-6">
                      {/* 外圈 - 慢速旋轉 */}
                      <div className="absolute inset-0 border-4 border-blue-100 rounded-full animate-spin" style={{ animationDuration: '3s' }}></div>
                      {/* 中圈 - 中速旋轉 */}
                      <div className="absolute inset-2 border-4 border-blue-300 border-t-transparent rounded-full animate-spin" style={{ animationDuration: '1.5s' }}></div>
                      {/* 內圈 - 快速旋轉 */}
                      <div className="absolute inset-4 border-4 border-blue-500 border-t-transparent border-r-transparent rounded-full animate-spin"></div>
                      {/* 中心圖標 */}
                      <div className="absolute inset-0 flex items-center justify-center">
                        <div className="w-8 h-8 bg-gradient-to-br from-blue-500 to-blue-600 rounded-lg animate-pulse shadow-md"></div>
                      </div>
                    </div>
                    
                    {/* 載入文字 */}
                    <h3 className="text-xl font-bold text-gray-900 mb-2">載入功能清單中</h3>
                    <p className="text-sm text-gray-600 mb-4">正在從伺服器獲取資料...</p>
                    
                    {/* 動態進度點 - 統一藍色系 */}
                    <div className="flex items-center justify-center space-x-2">
                      <div className="w-2.5 h-2.5 bg-blue-400 rounded-full animate-bounce" style={{ animationDelay: '0ms' }}></div>
                      <div className="w-2.5 h-2.5 bg-blue-500 rounded-full animate-bounce" style={{ animationDelay: '150ms' }}></div>
                      <div className="w-2.5 h-2.5 bg-blue-600 rounded-full animate-bounce" style={{ animationDelay: '300ms' }}></div>
                    </div>
                  </div>
                </div>
              </div>
            )}

            {/* 成功訊息 */}
            {saveSuccess && (
              <Alert className="bg-green-50 border-green-200 shadow-sm">
                <CheckCircle className="h-5 w-5 text-green-600" />
                <AlertDescription className="text-green-800 text-base ml-2">
                  功能清單已成功儲存！
                </AlertDescription>
              </Alert>
            )}

            {/* 真實錯誤訊息（僅在載入失敗時顯示）*/}
            {saveError && (
              <Alert variant="destructive" className="shadow-sm">
                <AlertCircle className="h-5 w-5" />
                <AlertDescription className="text-base ml-2">{saveError}</AlertDescription>
              </Alert>
            )}

            {/* 無 fileId 的友好提示 */}
            {!isLoading && !fileId && (
              <div className="flex flex-col items-center justify-center min-h-[400px] text-center">
                <div className="w-20 h-20 bg-blue-100 rounded-full flex items-center justify-center mb-6">
                  <List className="w-10 h-10 text-blue-600" />
                </div>
                <h3 className="text-2xl font-bold text-gray-900 mb-3">請先完成專案分析</h3>
                <p className="text-gray-600 mb-6 max-w-md">
                  您需要先上傳並完成專案分析，才能查看功能清單。
                </p>
                <Link href="/upload">
                  <Button size="lg" className="bg-aiec-primary hover:bg-aiec-primary-hover">
                    <ArrowLeft className="w-4 h-4 mr-2" />
                    返回上傳頁面
                  </Button>
                </Link>
              </div>
            )}

            {/* 功能清單表格 - 以模組分組顯示 */}
            {!isLoading && fileId && (
              <Card className="border-0 bg-white shadow-xl rounded-2xl overflow-hidden">
                <CardHeader className="bg-gradient-to-r from-blue-50 via-indigo-50 to-purple-50 p-8 border-b">
                  <div className="flex items-center justify-between flex-wrap gap-4">
                    <div>
                      <CardTitle className="text-2xl text-gray-900 mb-2">系統功能清單</CardTitle>
                      <CardDescription className="text-base text-gray-600">
                        共 <span className="font-semibold text-purple-600">{Object.keys(functions.reduce((acc, func) => ({ ...acc, [func.category || '未分類']: true }), {})).length}</span> 個模組，
                        <span className="font-semibold text-blue-600">{functions.length}</span> 個功能項目
                      </CardDescription>
                    </div>
                    <div className="flex gap-3">
                      <Button
                        onClick={() => setIsAddFunctionDialogOpen(true)}
                        variant="outline"
                        className="border-green-500 text-green-700 hover:bg-green-50"
                        size="sm"
                      >
                        <Plus className="w-4 h-4 mr-2" />
                        增加功能
                      </Button>
                      <Button
                        onClick={() => setIsAddErrorCodeDialogOpen(true)}
                        variant="outline"
                        className="border-red-500 text-red-700 hover:bg-red-50"
                        size="sm"
                      >
                        <Plus className="w-4 h-4 mr-2" />
                        新增錯誤碼
                      </Button>
                    </div>
                  </div>
                </CardHeader>
                <CardContent className="p-8">
                {/* 統一的功能清單表格 - 所有模組放在同一個表格中 */}
                {functions.length > 0 && (
                  <div className="overflow-x-auto rounded-lg border border-gray-200">
                    <Table>
                      <TableHeader>
                        <TableRow className="bg-gray-50">
                          <TableHead className="w-[60px] text-center font-semibold">#</TableHead>
                          <TableHead className="min-w-[200px] font-semibold">項目</TableHead>
                          <TableHead className="min-w-[300px] font-semibold">描述</TableHead>
                          <TableHead className="min-w-[200px] font-semibold">輸入</TableHead>
                          <TableHead className="min-w-[200px] font-semibold">輸出</TableHead>
                          <TableHead className="min-w-[350px] font-semibold">前端UI元件</TableHead>
                          <TableHead className="w-[100px] text-center font-semibold">操作</TableHead>
                        </TableRow>
                      </TableHeader>
                      <TableBody>
                        {functions.map((func, index) => (
                          <TableRow key={func.functionId} className="hover:bg-blue-50/30 transition-colors">
                            <TableCell className="font-semibold text-gray-600 text-center">
                              {index + 1}
                            </TableCell>
                            <TableCell className="py-4">
                                <Input
                                  value={func.functionName}
                                  onChange={(e) => handleUpdateFunction(func.functionId, 'functionName', e.target.value)}
                                  className="border-gray-300 focus:border-blue-500 focus:ring-2 focus:ring-blue-200 font-medium"
                                />
                              </TableCell>
                              <TableCell className="py-4">
                                <Textarea
                                  value={func.description}
                                  onChange={(e) => handleUpdateFunction(func.functionId, 'description', e.target.value)}
                                  className="border-gray-300 focus:border-blue-500 focus:ring-2 focus:ring-blue-200"
                                  rows={3}
                                />
                              </TableCell>
                              <TableCell className="py-4">
                                <Textarea
                                  value={func.input || ''}
                                  onChange={(e) => handleUpdateFunction(func.functionId, 'input', e.target.value)}
                                  className="border-gray-300 focus:border-blue-500 focus:ring-2 focus:ring-blue-200 text-sm"
                                  placeholder="使用者輸入的資料..."
                                  rows={3}
                                />
                              </TableCell>
                              <TableCell className="py-4">
                                <Textarea
                                  value={func.output || ''}
                                  onChange={(e) => handleUpdateFunction(func.functionId, 'output', e.target.value)}
                                  className="border-gray-300 focus:border-blue-500 focus:ring-2 focus:ring-blue-200 text-sm"
                                  placeholder="系統回傳的結果..."
                                  rows={3}
                                />
                              </TableCell>
                              <TableCell className="py-4">
                                <Textarea
                                  value={func.uiDescription || func.frontendUI || ''}
                                  onChange={(e) => handleUpdateFunction(func.functionId, 'uiDescription', e.target.value)}
                                  className="border-gray-300 focus:border-blue-500 focus:ring-2 focus:ring-blue-200 text-sm"
                                  placeholder="描述頁面上的UI元件，例如：下拉選單、輸入框、按鈕等..."
                                  rows={4}
                                />
                              </TableCell>
                              <TableCell className="text-center py-4">
                                <Button
                                  variant="ghost"
                                  size="sm"
                                  onClick={() => handleDeleteFunction(func.functionId)}
                                  className="text-red-600 hover:text-red-700 hover:bg-red-100 transition-colors"
                                >
                                  <Trash2 className="w-5 h-5" />
                                </Button>
                              </TableCell>
                            </TableRow>
                        ))}
                      </TableBody>
                    </Table>
                  </div>
                )}
                
                {/* 無功能項目提示 */}
                {functions.length === 0 && (
                  <div className="text-center py-16 text-gray-400 border border-dashed border-gray-300 rounded-lg">
                    <p className="text-lg mb-2">尚無功能項目</p>
                    <p className="text-sm">請點擊上方「增加功能」按鈕新增</p>
                  </div>
                )}

                {/* 錯誤代碼區域 */}
                {errorCodes.length > 0 && (
                  <div className="mt-10 pt-8 border-t border-gray-300">
                    <h3 className="text-xl font-bold text-gray-900 mb-6 flex items-center gap-2">
                      <span className="w-1 h-6 bg-red-500 rounded"></span>
                      錯誤代碼 (Error Codes)
                    </h3>
                    <div className="space-y-3">
                      {errorCodes.map((code, index) => (
                        <div key={index} className="flex items-start gap-4 p-4 bg-red-50 border border-red-200 rounded-xl hover:shadow-md transition-shadow">
                          <div className="flex-1 text-sm text-red-900 font-mono leading-relaxed whitespace-pre-wrap">{code}</div>
                          <Button
                            variant="ghost"
                            size="sm"
                            onClick={() => handleDeleteErrorCode(index)}
                            className="text-red-600 hover:text-red-700 hover:bg-red-200 transition-colors flex-shrink-0"
                          >
                            <X className="w-5 h-5" />
                          </Button>
                        </div>
                      ))}
                    </div>
                  </div>
                )}
              </CardContent>
            </Card>
            )}

            {/* ==================== 底部導航區域 ==================== */}
            <div className="sticky bottom-0 bg-gradient-to-r from-white via-gray-50 to-white border-t-2 border-gray-200 rounded-2xl shadow-2xl p-6 mt-8">
              <div className="flex justify-between items-center flex-wrap gap-4">
                <div className="flex items-center space-x-4">
                  <Link href={`/documentation?fileId=${fileId}`}>
                    <Button variant="outline" size="lg" className="px-8 py-6 text-base shadow-md hover:shadow-lg transition-all">
                      <ArrowLeft className="w-5 h-5 mr-2" />
                      返回文件產生
                    </Button>
                  </Link>
                </div>
                
                <div className="flex items-center space-x-4">
                  <Button
                    onClick={handleSave}
                    disabled={isSaving || isLoading}
                    size="lg"
                    className="bg-green-600 hover:bg-green-700 text-white px-8 py-6 text-base shadow-lg"
                  >
                    {isSaving ? (
                      <>
                        <div className="w-5 h-5 border-2 border-white border-t-transparent rounded-full animate-spin mr-2" />
                        儲存中...
                      </>
                    ) : (
                      <>
                        <Save className="w-5 h-5 mr-2" />
                        儲存變更
                      </>
                    )}
                  </Button>
                  <Link href={`/code-conversion?fileId=${fileId}`}>
                    <Button size="lg" className="bg-aiec-primary hover:bg-aiec-primary-hover text-white px-8 py-6 text-base shadow-xl hover:shadow-2xl transition-all">
                      下一步：程式碼轉換
                      <ArrowRight className="w-5 h-5 ml-2" />
                    </Button>
                  </Link>
                </div>
              </div>
            </div>
          </div>
        </div>
        </div>
      </main>

      {/* ==================== 新增功能對話框 ==================== */}
      <Dialog open={isAddFunctionDialogOpen} onOpenChange={setIsAddFunctionDialogOpen}>
        <DialogContent className="sm:max-w-[700px] max-h-[90vh] overflow-y-auto">
          <DialogHeader className="pb-4 border-b">
            <DialogTitle className="text-2xl font-bold text-gray-900">新增功能項目</DialogTitle>
            <DialogDescription className="text-base text-gray-600 mt-2">
              請填寫新功能的基本資訊，標記 * 為必填欄位
            </DialogDescription>
          </DialogHeader>
          <div className="grid gap-6 py-6">
            <div className="grid gap-3">
              <Label htmlFor="category" className="text-base font-semibold text-gray-700">
                📁 模組名稱 <span className="text-red-500">*</span>
              </Label>
              <Input
                id="category"
                value={newFunction.category}
                onChange={(e) => setNewFunction({ ...newFunction, category: e.target.value })}
                placeholder="例如：電子簽到、假單查詢、薪資查詢"
                className="text-base py-3 border-gray-300 focus:border-blue-500 focus:ring-2 focus:ring-blue-200"
              />
            </div>
            <div className="grid gap-3">
              <Label htmlFor="functionName" className="text-base font-semibold text-gray-700">
                📋 項目 <span className="text-red-500">*</span>
              </Label>
              <Input
                id="functionName"
                value={newFunction.functionName}
                onChange={(e) => setNewFunction({ ...newFunction, functionName: e.target.value })}
                placeholder="例如：顯示簽到頁面、提交簽到資料"
                className="text-base py-3 border-gray-300 focus:border-blue-500 focus:ring-2 focus:ring-blue-200"
              />
            </div>
            <div className="grid gap-3">
              <Label htmlFor="description" className="text-base font-semibold text-gray-700">📝 描述</Label>
              <Textarea
                id="description"
                value={newFunction.description}
                onChange={(e) => setNewFunction({ ...newFunction, description: e.target.value })}
                placeholder="詳細描述此功能的用途和特點..."
                rows={4}
                className="text-base border-gray-300 focus:border-blue-500 focus:ring-2 focus:ring-blue-200"
              />
            </div>
            <div className="grid grid-cols-2 gap-4">
              <div className="grid gap-3">
                <Label htmlFor="input" className="text-base font-semibold text-gray-700">📥 輸入</Label>
                <Textarea
                  id="input"
                  value={newFunction.input}
                  onChange={(e) => setNewFunction({ ...newFunction, input: e.target.value })}
                  placeholder="使用者需要提供的資料，例如：員工編號、日期、查詢條件等..."
                  rows={3}
                  className="text-base border-gray-300 focus:border-blue-500 focus:ring-2 focus:ring-blue-200"
                />
              </div>
              <div className="grid gap-3">
                <Label htmlFor="output" className="text-base font-semibold text-gray-700">📤 輸出</Label>
                <Textarea
                  id="output"
                  value={newFunction.output}
                  onChange={(e) => setNewFunction({ ...newFunction, output: e.target.value })}
                  placeholder="系統回傳的結果，例如：簽到成功訊息、查詢結果清單等..."
                  rows={3}
                  className="text-base border-gray-300 focus:border-blue-500 focus:ring-2 focus:ring-blue-200"
                />
              </div>
            </div>
            <div className="grid gap-3">
              <Label htmlFor="uiDescription" className="text-base font-semibold text-gray-700">🎨 前端UI元件</Label>
              <Textarea
                id="uiDescription"
                value={newFunction.uiDescription}
                onChange={(e) => setNewFunction({ ...newFunction, uiDescription: e.target.value })}
                placeholder="前端頁面需要的UI元件描述（例如：日期選擇器、員工編號輸入框、簽到按鈕、狀態顯示標籤、查詢結果表格）"
                rows={4}
                className="text-base border-gray-300 focus:border-blue-500 focus:ring-2 focus:ring-blue-200"
              />
              <p className="text-xs text-gray-500">
                💡 提示：詳細描述 UI 元件可幫助系統自動推導輸入/輸出欄位，例如「日期選擇器」→ 輸入日期欄位，「結果表格」→ 輸出清單欄位
              </p>
            </div>
          </div>
          <DialogFooter className="pt-4 border-t gap-3">
            <Button 
              variant="outline" 
              onClick={() => setIsAddFunctionDialogOpen(false)}
              className="px-6 py-3 text-base"
            >
              取消
            </Button>
            <Button 
              onClick={handleAddFunction}
              className="bg-aiec-primary hover:bg-aiec-primary-hover text-white px-6 py-3 text-base shadow-md"
            >
              <Plus className="w-4 h-4 mr-2" />
              新增
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* ==================== 新增錯誤代碼對話框 ==================== */}
      <Dialog open={isAddErrorCodeDialogOpen} onOpenChange={setIsAddErrorCodeDialogOpen}>
        <DialogContent className="sm:max-w-[700px]">
          <DialogHeader className="pb-4 border-b">
            <DialogTitle className="text-2xl font-bold text-gray-900">新增錯誤代碼</DialogTitle>
            <DialogDescription className="text-base text-gray-600 mt-2">
              貼上轉換過程中遇到的錯誤訊息，方便追蹤和除錯
            </DialogDescription>
          </DialogHeader>
          <div className="grid gap-6 py-6">
            <div className="grid gap-3">
              <Label htmlFor="errorCode" className="text-base font-semibold text-gray-700">錯誤代碼</Label>
              <Textarea
                id="errorCode"
                value={newErrorCode}
                onChange={(e) => setNewErrorCode(e.target.value)}
                placeholder="貼上完整的錯誤訊息或堆疊追蹤..."
                rows={8}
                className="text-sm font-mono border-gray-300 focus:border-red-500 focus:ring-2 focus:ring-red-200 bg-gray-50"
              />
            </div>
          </div>
          <DialogFooter className="pt-4 border-t gap-3">
            <Button 
              variant="outline" 
              onClick={() => setIsAddErrorCodeDialogOpen(false)}
              className="px-6 py-3 text-base"
            >
              取消
            </Button>
            <Button 
              onClick={handleAddErrorCode}
              className="bg-gradient-to-r from-red-600 to-pink-600 hover:from-red-700 hover:to-pink-700 px-6 py-3 text-base shadow-md"
            >
              <Plus className="w-4 h-4 mr-2" />
              新增
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  )
}

/**
 * FeatureListPage - 功能清單頁面導出組件
 * 
 * 這是頁面的進入點，負責：
 * 1. 設置 Suspense 邊界以處理異步數據載入
 * 2. 提供載入中的 Fallback UI
 * 
 * 為什麼需要 Suspense？
 * 因為 FeatureListPageContent 使用了 useSearchParams，在 Next.js 中
 * 這需要被包裹在 Suspense 邊界內，否則在建構時會導致錯誤或
 * 在客戶端渲染時出現 hydration 不匹配。
 */
export default function FeatureListPage() {
  return (
    <Suspense fallback={
      // 全頁面載入指示器
      <div className="min-h-screen bg-gray-100 flex items-center justify-center">
        <div className="text-center">
          <div className="w-16 h-16 border-4 border-blue-600 border-t-transparent rounded-full animate-spin mx-auto mb-4"></div>
          <p className="text-gray-600">載入中...</p>
        </div>
      </div>
    }>
      <FeatureListPageContent />
    </Suspense>
  )
}

