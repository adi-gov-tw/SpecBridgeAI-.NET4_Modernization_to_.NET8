/**
 * 功能清單審查頁面 - 使用者確認和編輯 TaskPlan
 * 
 * 功能概述：
 * - 顯示從中介 JSON 提取的功能模組清單
 * - 允許使用者編輯模組名稱、描述
 * - 顯示和編輯輸入/輸出欄位定義
 * - 新增/刪除功能模組
 * - 確認後儲存到 sessionStorage 並導航到轉碼頁面
 * 
 * 技術特色：
 * - 可編輯表格介面
 * - 欄位定義詳細檢視
 * - 資料驗證和錯誤提示
 * - 與後端 TaskPlan 結構完全一致
 */
"use client"

// 強制動態渲染,避免在建置時預渲染
export const dynamic = 'force-dynamic'

import { useState, useEffect, Suspense } from "react"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Alert, AlertDescription } from "@/components/ui/alert"
import { 
  Table, 
  TableBody, 
  TableCell, 
  TableHead, 
  TableHeader, 
  TableRow 
} from "@/components/ui/table"
import { 
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog"
import { Input } from "@/components/ui/input"
import { Textarea } from "@/components/ui/textarea"
import { Label } from "@/components/ui/label"
import { Badge } from "@/components/ui/badge"
import { 
  ArrowLeft, 
  Edit, 
  Trash2, 
  Plus, 
  Check,
  AlertCircle,
  FileCode,
  List,
  ChevronRight
} from "lucide-react"
import Link from "next/link"
import { useRouter, useSearchParams } from "next/navigation"
import { TopNavigation } from "@/components/top-navigation"

/**
 * 欄位定義資料結構 (與後端 FieldDefinition 一致)
 */
interface FieldDefinition {
  name: string              // 英文屬性名稱
  displayName: string       // 中文顯示名稱
  dataType: string          // 資料類型
  required: boolean         // 是否必填
  description?: string      // 欄位說明
}

/**
 * 功能模組資料結構 (與後端 TaskPlanModule 一致)
 */
interface TaskPlanModule {
  moduleId: string
  name: string
  description: string
  category: string
  priority: number
  complexity: string
  inputFields: FieldDefinition[]
  outputFields: FieldDefinition[]
  businessRules: string[]      // 業務規則
  uiHints: string[]            // UI提示訊息
  dependencies: string[]
  targetFiles: string[]
}

/**
 * TaskPlan 完整資料結構 (與後端 TaskPlan 一致)
 */
interface TaskPlan {
  projectName: string
  defaultNamespace: string
  totalModules: number
  modules: TaskPlanModule[]
  tasks: any[]
}

// ==================== 內部組件：實際的頁面內容 ====================
function TaskPlanReviewContent() {
  const router = useRouter()
  const searchParams = useSearchParams()
  const fileId = searchParams.get("fileId")

  // ==================== 狀態管理 ====================
  const [taskPlan, setTaskPlan] = useState<TaskPlan | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [editingModule, setEditingModule] = useState<TaskPlanModule | null>(null)
  const [isDialogOpen, setIsDialogOpen] = useState(false)

  // ==================== 初始化：從後端取得 TaskPlan ====================
  useEffect(() => {
    const loadTaskPlan = async () => {
      if (!fileId) {
        setError("缺少 fileId 參數，請重新從文件產生頁面進入")
        setLoading(false)
        return
      }

      try {
        setLoading(true)
        const response = await fetch(`${process.env.NEXT_PUBLIC_API_URL}/api/task-plan/${fileId}`)
        
        if (!response.ok) {
          throw new Error(`載入功能清單失敗: ${response.statusText}`)
        }

        const data = await response.json()
        setTaskPlan(data)
        
        // 同時存入 sessionStorage 以備後用
        sessionStorage.setItem('taskPlanData', JSON.stringify(data))
        
      } catch (err) {
        console.error("載入 TaskPlan 失敗:", err)
        setError(err instanceof Error ? err.message : "載入失敗")
      } finally {
        setLoading(false)
      }
    }

    loadTaskPlan()
  }, [fileId])

  // ==================== 編輯模組 ====================
  const handleEditModule = (module: TaskPlanModule) => {
    setEditingModule({ ...module })
    setIsDialogOpen(true)
  }

  // ==================== 儲存編輯 ====================
  const handleSaveEdit = () => {
    if (!editingModule || !taskPlan) return

    const updatedModules = taskPlan.modules.map(m => 
      m.moduleId === editingModule.moduleId ? editingModule : m
    )

    const updatedTaskPlan = {
      ...taskPlan,
      modules: updatedModules
    }

    setTaskPlan(updatedTaskPlan)
    sessionStorage.setItem('taskPlanData', JSON.stringify(updatedTaskPlan))
    setIsDialogOpen(false)
    setEditingModule(null)
  }

  // ==================== 刪除模組 ====================
  const handleDeleteModule = (moduleId: string) => {
    if (!taskPlan) return
    if (!confirm("確定要刪除此功能模組嗎？")) return

    const updatedModules = taskPlan.modules.filter(m => m.moduleId !== moduleId)
    const updatedTaskPlan = {
      ...taskPlan,
      totalModules: updatedModules.length,
      modules: updatedModules
    }

    setTaskPlan(updatedTaskPlan)
    sessionStorage.setItem('taskPlanData', JSON.stringify(updatedTaskPlan))
  }

  // ==================== 新增模組 ====================
  const handleAddModule = () => {
    const newModule: TaskPlanModule = {
      moduleId: `MODULE_${Date.now()}`,
      name: "新功能模組",
      description: "請填寫功能描述",
      category: "Custom",
      priority: 3,
      complexity: "Medium",
      inputFields: [],
      outputFields: [],
      businessRules: [],
      uiHints: [],
      dependencies: [],
      targetFiles: []
    }

    setEditingModule(newModule)
    setIsDialogOpen(true)
  }

  // ==================== 確認並開始轉碼 ====================
  const handleConfirmAndConvert = () => {
    if (!taskPlan) return

    // 儲存到 sessionStorage
    sessionStorage.setItem('taskPlanData', JSON.stringify(taskPlan))
    
    // 導航到轉碼頁面
    router.push(`/code-conversion?fileId=${fileId}`)
  }

  // ==================== 渲染：載入中 ====================
  if (loading) {
    return (
      <div className="min-h-screen bg-gray-50">
        <TopNavigation />
        <main className="flex-1 pt-16">
          <div className="flex items-center justify-center min-h-[calc(100vh-4rem)]">
            <div className="text-center">
              <div className="w-16 h-16 border-4 border-aiec-primary border-t-transparent rounded-full animate-spin mx-auto mb-4"></div>
              <p className="text-gray-600 text-lg">載入功能清單中...</p>
            </div>
          </div>
        </main>
      </div>
    )
  }

  // ==================== 渲染：錯誤 ====================
  if (error) {
    return (
      <div className="min-h-screen bg-gray-50">
        <TopNavigation />
        <main className="flex-1 pt-16">
          <div className="flex items-center justify-center min-h-[calc(100vh-4rem)]">
            <Card className="max-w-md shadow-lg">
              <CardHeader>
                <CardTitle className="flex items-center gap-2 text-red-600">
                  <AlertCircle className="h-5 w-5" />
                  載入失敗
                </CardTitle>
              </CardHeader>
              <CardContent>
                <Alert variant="destructive">
                  <AlertDescription>{error}</AlertDescription>
                </Alert>
                <div className="mt-4 flex gap-2">
                  <Link href="/documentation">
                    <Button variant="outline">
                      <ArrowLeft className="h-4 w-4 mr-2" />
                      返回文件產生
                    </Button>
                  </Link>
                </div>
              </CardContent>
            </Card>
          </div>
        </main>
      </div>
    )
  }

  // ==================== 渲染：主介面 ====================
  return (
    <div className="min-h-screen bg-gray-50">
      {/* 頂部導航 */}
      <TopNavigation />

      {/* 主內容區 */}
      <main className="flex-1 pt-16">
        <div className="max-w-7xl mx-auto px-8 py-10">
          {/* 頁面標題與操作按鈕 */}
          <div className="mb-8 flex items-center justify-between">
            <div className="flex items-center gap-4">
              <Link href={`/documentation?fileId=${fileId}`}>
                <Button variant="ghost" size="sm">
                  <ArrowLeft className="h-4 w-4 mr-2" />
                  返回
                </Button>
              </Link>
              <div>
                <h1 className="text-4xl font-bold text-gray-900 mb-2 flex items-center gap-2">
                  <List className="h-8 w-8 text-aiec-primary" />
                  功能清單確認
                </h1>
                <p className="text-base text-gray-600">
                  請檢查並確認從系統分析中提取的功能模組清單
                </p>
              </div>
            </div>
            
            <div className="flex items-center gap-3">
              <Badge variant="outline" className="text-base">
                {taskPlan?.totalModules || 0} 個模組
              </Badge>
              <Button onClick={handleAddModule} variant="outline" className="hover:border-aiec-primary hover:text-aiec-primary">
                <Plus className="h-4 w-4 mr-2" />
                新增功能
              </Button>
              <Button onClick={handleConfirmAndConvert} className="bg-aiec-primary hover:bg-aiec-primary-hover text-white">
                <Check className="h-4 w-4 mr-2" />
                確認並開始轉碼
              </Button>
            </div>
          </div>

          {/* 內容區 */}
          <Card>
            <CardHeader>
              <CardTitle>功能模組清單</CardTitle>
              <CardDescription>
                系統已從分析結果中自動提取功能模組和欄位定義，您可以在此修改或新增功能
              </CardDescription>
            </CardHeader>
            <CardContent>
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead className="w-[200px]">模組名稱</TableHead>
                    <TableHead>功能描述</TableHead>
                    <TableHead className="w-[120px]">輸入欄位</TableHead>
                    <TableHead className="w-[120px]">輸出欄位</TableHead>
                    <TableHead className="w-[100px]">複雜度</TableHead>
                    <TableHead className="w-[120px]">操作</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {taskPlan?.modules.map((module) => (
                    <TableRow key={module.moduleId}>
                      <TableCell className="font-medium">{module.name}</TableCell>
                      <TableCell className="max-w-md truncate" title={module.description}>
                        {module.description}
                      </TableCell>
                      <TableCell>
                        <Badge variant="secondary">
                          {module.inputFields.length} 個
                        </Badge>
                      </TableCell>
                      <TableCell>
                        <Badge variant="secondary">
                          {module.outputFields.length} 個
                        </Badge>
                      </TableCell>
                      <TableCell>
                        <Badge 
                          variant={
                            module.complexity === "High" ? "destructive" :
                            module.complexity === "Medium" ? "default" :
                            "secondary"
                          }
                        >
                          {module.complexity}
                        </Badge>
                      </TableCell>
                      <TableCell>
                        <div className="flex gap-2">
                          <Button 
                            variant="ghost" 
                            size="sm"
                            onClick={() => handleEditModule(module)}
                          >
                            <Edit className="h-4 w-4" />
                          </Button>
                          <Button 
                            variant="ghost" 
                            size="sm"
                            onClick={() => handleDeleteModule(module.moduleId)}
                          >
                            <Trash2 className="h-4 w-4 text-red-600" />
                          </Button>
                        </div>
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>

              {(!taskPlan?.modules || taskPlan.modules.length === 0) && (
                <div className="text-center py-12 text-gray-500">
                  <FileCode className="h-12 w-12 mx-auto mb-4 opacity-50" />
                  <p>尚無功能模組，請點擊「新增功能」建立第一個模組</p>
                </div>
              )}
            </CardContent>
          </Card>
        </div>
      </main>

      {/* 編輯對話框 */}
      <Dialog open={isDialogOpen} onOpenChange={setIsDialogOpen}>
        <DialogContent className="max-w-3xl max-h-[80vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>
              {editingModule?.moduleId.startsWith('MODULE_') ? '新增功能模組' : '編輯功能模組'}
            </DialogTitle>
            <DialogDescription>
              修改功能模組的基本資訊和欄位定義
            </DialogDescription>
          </DialogHeader>

          {editingModule && (
            <div className="space-y-4 py-4">
              {/* 基本資訊 */}
              <div className="grid grid-cols-2 gap-4">
                <div className="space-y-2">
                  <Label htmlFor="moduleName">模組名稱</Label>
                  <Input
                    id="moduleName"
                    value={editingModule.name}
                    onChange={(e) => setEditingModule({
                      ...editingModule,
                      name: e.target.value
                    })}
                  />
                </div>

                <div className="space-y-2">
                  <Label htmlFor="complexity">複雜度</Label>
                  <select
                    id="complexity"
                    className="w-full px-3 py-2 border rounded-md"
                    value={editingModule.complexity}
                    onChange={(e) => setEditingModule({
                      ...editingModule,
                      complexity: e.target.value
                    })}
                  >
                    <option value="Low">Low</option>
                    <option value="Medium">Medium</option>
                    <option value="High">High</option>
                  </select>
                </div>
              </div>

              <div className="space-y-2">
                <Label htmlFor="description">功能描述</Label>
                <Textarea
                  id="description"
                  rows={3}
                  value={editingModule.description}
                  onChange={(e) => setEditingModule({
                    ...editingModule,
                    description: e.target.value
                  })}
                />
              </div>

              {/* 輸入欄位 */}
              <div className="space-y-2">
                <Label>輸入欄位 ({editingModule.inputFields.length})</Label>
                <div className="border rounded-md p-3 bg-gray-50 max-h-40 overflow-y-auto">
                  {editingModule.inputFields.length > 0 ? (
                    <ul className="space-y-1 text-sm">
                      {editingModule.inputFields.map((field, index) => (
                        <li key={index} className="flex justify-between items-center">
                          <span>
                            <strong>{field.displayName}</strong> ({field.name}: {field.dataType})
                            {field.required && <Badge variant="secondary" className="ml-2 text-xs">必填</Badge>}
                          </span>
                        </li>
                      ))}
                    </ul>
                  ) : (
                    <p className="text-gray-500 text-sm">無輸入欄位</p>
                  )}
                </div>
              </div>

              {/* 輸出欄位 */}
              <div className="space-y-2">
                <Label>輸出欄位 ({editingModule.outputFields.length})</Label>
                <div className="border rounded-md p-3 bg-gray-50 max-h-40 overflow-y-auto">
                  {editingModule.outputFields.length > 0 ? (
                    <ul className="space-y-1 text-sm">
                      {editingModule.outputFields.map((field, index) => (
                        <li key={index}>
                          <strong>{field.displayName}</strong> ({field.name}: {field.dataType})
                        </li>
                      ))}
                    </ul>
                  ) : (
                    <p className="text-gray-500 text-sm">無輸出欄位</p>
                  )}
                </div>
              </div>

              {/* 業務規則 */}
              {editingModule.businessRules && editingModule.businessRules.length > 0 && (
                <div className="space-y-2">
                  <Label>業務規則 ({editingModule.businessRules.length})</Label>
                  <div className="border rounded-md p-3 bg-amber-50 max-h-40 overflow-y-auto">
                    <ul className="space-y-2 text-sm">
                      {editingModule.businessRules.map((rule, index) => (
                        <li key={index} className="flex items-start gap-2">
                          <span className="text-amber-600 mt-0.5">📋</span>
                          <span className="flex-1">{rule}</span>
                        </li>
                      ))}
                    </ul>
                  </div>
                </div>
              )}

              {/* UI提示 */}
              {editingModule.uiHints && editingModule.uiHints.length > 0 && (
                <div className="space-y-2">
                  <Label>UI提示訊息 ({editingModule.uiHints.length})</Label>
                  <div className="border rounded-md p-3 bg-blue-50 max-h-40 overflow-y-auto">
                    <ul className="space-y-2 text-sm">
                      {editingModule.uiHints.map((hint, index) => (
                        <li key={index} className="flex items-start gap-2">
                          <span className="text-blue-600 mt-0.5">💡</span>
                          <span className="flex-1">{hint}</span>
                        </li>
                      ))}
                    </ul>
                  </div>
                </div>
              )}
            </div>
          )}

          <DialogFooter>
            <Button variant="outline" onClick={() => setIsDialogOpen(false)}>
              取消
            </Button>
            <Button onClick={handleSaveEdit}>
              儲存變更
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  )
}

// ==================== 主導出組件：包裹 Suspense ====================
export default function TaskPlanReviewPage() {
  return (
    <Suspense fallback={
      <div className="min-h-screen bg-gray-50">
        <TopNavigation />
        <main className="flex-1 pt-16">
          <div className="flex items-center justify-center min-h-[calc(100vh-4rem)]">
            <div className="text-center">
              <div className="w-16 h-16 border-4 border-aiec-primary border-t-transparent rounded-full animate-spin mx-auto mb-4"></div>
              <p className="text-gray-600 text-lg">載入頁面中...</p>
            </div>
          </div>
        </main>
      </div>
    }>
      <TaskPlanReviewContent />
    </Suspense>
  )
}
