"use client"

// 強制動態渲染,避免在建置時預渲染
export const dynamic = 'force-dynamic'

import { useState, Suspense } from "react"
import { useSearchParams } from "next/navigation"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Progress } from "@/components/ui/progress"
import { Badge } from "@/components/ui/badge"
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs"
import { Alert, AlertDescription } from "@/components/ui/alert"
import {
  ArrowLeft,
  ArrowRight,
  Download,
  CheckCircle,
  AlertTriangle,
  Clock,
  Users,
  Target,
  Zap,
  Shield,
} from "lucide-react"
import Link from "next/link"
import { useRouter } from "next/navigation"

interface MigrationPhase {
  id: string
  name: string
  priority: "high" | "medium" | "low"
  effort: string
  duration: string
  dependencies: string[]
  components: string[]
  risks: string[]
}

interface TechMapping {
  category: string
  webForms: string
  razorPages: string
  complexity: "low" | "medium" | "high"
  notes: string
}

function StrategyPageContent() {
  const [selectedPhase, setSelectedPhase] = useState<string | null>(null)
  const router = useRouter()
  const searchParams = useSearchParams()
  const fileId = searchParams.get("fileId")
  const migrationPhases: MigrationPhase[] = [
    {
      id: "phase1",
      name: "基礎架構與身份驗證",
      priority: "high",
      effort: "3-4 週",
      duration: "1 個月",
      dependencies: [],
      components: ["使用者身份驗證", "工作階段管理", "基礎版面配置", "導覽"],
      risks: ["使用者工作階段相容性", "身份驗證提供者整合"],
    },
    {
      id: "phase2",
      name: "核心業務邏輯",
      priority: "high",
      effort: "6-8 週",
      duration: "2 個月",
      dependencies: ["phase1"],
      components: ["產品管理", "訂單處理", "客戶管理", "庫存"],
      risks: ["複雜業務規則", "資料驗證邏輯", "第三方整合"],
    },
    {
      id: "phase3",
      name: "報表與分析",
      priority: "medium",
      effort: "4-5 週",
      duration: "1.5 個月",
      dependencies: ["phase2"],
      components: ["銷售報表", "分析儀表板", "匯出功能", "資料視覺化"],
      risks: ["報表產生效能", "大型資料集處理"],
    },
    {
      id: "phase4",
      name: "管理與組態",
      priority: "low",
      effort: "2-3 週",
      duration: "3 週",
      dependencies: ["phase1"],
      components: ["管理面板", "系統組態", "使用者管理", "稽核記錄"],
      risks: ["管理權限管理", "組態設定遷移"],
    },
  ]

  const techMappings: TechMapping[] = [
    {
      category: "頁面結構",
      webForms: "Page_Load, PostBack 事件",
      razorPages: "OnGet, OnPost 處理方法",
      complexity: "medium",
      notes: "從事件驅動轉換為 HTTP 動詞方法",
    },
    {
      category: "資料繫結",
      webForms: "GridView, Repeater, DataList",
      razorPages: "Razor 語法與 foreach 迴圈",
      complexity: "low",
      notes: "更靈活且效能更佳",
    },
    {
      category: "狀態管理",
      webForms: "ViewState, Session, Application",
      razorPages: "TempData, Session, 相依性注入",
      complexity: "high",
      notes: "需要架構變更",
    },
    {
      category: "驗證",
      webForms: "驗證控制項",
      razorPages: "資料註解, 模型驗證",
      complexity: "low",
      notes: "更強健的驗證系統",
    },
    {
      category: "路由",
      webForms: "URL 路由 (選用)",
      razorPages: "慣例式路由",
      complexity: "low",
      notes: "內建 SEO 友善 URL",
    },
  ]

  const getPriorityColor = (priority: string) => {
    switch (priority) {
      case "high":
        return "bg-red-100 text-red-800"
      case "medium":
        return "bg-yellow-100 text-yellow-800"
      case "low":
        return "bg-green-100 text-green-800"
      default:
        return "bg-gray-100 text-gray-800"
    }
  }

  const getPriorityText = (priority: string) => {
    switch (priority) {
      case "high":
        return "高"
      case "medium":
        return "中"
      case "low":
        return "低"
      default:
        return "未知"
    }
  }

  const getComplexityColor = (complexity: string) => {
    switch (complexity) {
      case "low":
        return "bg-green-100 text-green-800"
      case "medium":
        return "bg-yellow-100 text-yellow-800"
      case "high":
        return "bg-red-100 text-red-800"
      default:
        return "bg-gray-100 text-gray-800"
    }
  }

  const getComplexityText = (complexity: string) => {
    switch (complexity) {
      case "low":
        return "低"
      case "medium":
        return "中"
      case "high":
        return "高"
      default:
        return "未知"
    }
  }

  return (
    <div className="min-h-screen bg-gradient-to-br from-slate-50 to-blue-50">
      {/* 標題列 */}
      <header className="border-b bg-white/80 backdrop-blur-sm">
        <div className="container mx-auto px-4 py-4">
          <div className="flex items-center justify-between">
            <div className="flex items-center space-x-4">
              <Link href="/analysis">
                <Button variant="ghost" size="sm">
                  <ArrowLeft className="w-4 h-4 mr-2" />
                  返回
                </Button>
              </Link>
              <div>
                <h1 className="text-xl font-bold text-gray-900">遷移策略</h1>
                <p className="text-sm text-gray-600">您的個人化遷移路線圖</p>
              </div>
            </div>
          </div>
        </div>
      </header>

      <div className="container mx-auto px-4 py-8">
        <div className="max-w-6xl mx-auto">
          {/* 進度指示器 */}
          <div className="mb-8">
            <div className="flex items-center justify-between mb-2">
              <span className="text-sm font-medium text-gray-700">遷移進度</span>
              <span className="text-sm text-gray-500">75% 完成</span>
            </div>
            <Progress value={75} className="h-2" />
          </div>

          {/* 策略概覽 */}
          <Card className="mb-8">
            <CardHeader>
              <CardTitle className="flex items-center space-x-2">
                <Target className="w-5 h-5" />
                <span>遷移策略概覽</span>
              </CardTitle>
              <CardDescription>根據您的專案分析，我們創建了分階段遷移方法，以降低風險並確保順利轉換。</CardDescription>
            </CardHeader>
            <CardContent>
              <div className="grid grid-cols-1 md:grid-cols-4 gap-6">
                <div className="text-center">
                  <div className="w-12 h-12 bg-blue-100 rounded-full flex items-center justify-center mx-auto mb-3">
                    <Clock className="w-6 h-6 text-blue-600" />
                  </div>
                  <h3 className="font-semibold text-gray-900">總時程</h3>
                  <p className="text-2xl font-bold text-blue-600">4-5 個月</p>
                </div>
                <div className="text-center">
                  <div className="w-12 h-12 bg-green-100 rounded-full flex items-center justify-center mx-auto mb-3">
                    <Users className="w-6 h-6 text-green-600" />
                  </div>
                  <h3 className="font-semibold text-gray-900">團隊規模</h3>
                  <p className="text-2xl font-bold text-green-600">3-4 人</p>
                </div>
                <div className="text-center">
                  <div className="w-12 h-12 bg-purple-100 rounded-full flex items-center justify-center mx-auto mb-3">
                    <Zap className="w-6 h-6 text-purple-600" />
                  </div>
                  <h3 className="font-semibold text-gray-900">階段數</h3>
                  <p className="text-2xl font-bold text-purple-600">4 階段</p>
                </div>
                <div className="text-center">
                  <div className="w-12 h-12 bg-orange-100 rounded-full flex items-center justify-center mx-auto mb-3">
                    <Shield className="w-6 h-6 text-orange-600" />
                  </div>
                  <h3 className="font-semibold text-gray-900">風險等級</h3>
                  <p className="text-2xl font-bold text-orange-600">中等</p>
                </div>
              </div>
            </CardContent>
          </Card>

          <Tabs defaultValue="phases" className="w-full">
            <TabsList className="grid w-full grid-cols-2">
              <TabsTrigger value="phases">遷移階段</TabsTrigger>
              <TabsTrigger value="mapping">技術對應</TabsTrigger>
            </TabsList>

            <TabsContent value="phases" className="space-y-6">
              {/* 遷移階段 */}
              <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
                {migrationPhases.map((phase, index) => (
                  <Card
                    key={phase.id}
                    className={`cursor-pointer transition-all duration-200 ${
                      selectedPhase === phase.id ? "ring-2 ring-blue-500 shadow-lg" : "hover:shadow-md"
                    }`}
                    onClick={() => setSelectedPhase(selectedPhase === phase.id ? null : phase.id)}
                  >
                    <CardHeader>
                      <div className="flex items-center justify-between">
                        <CardTitle className="flex items-center space-x-3">
                          <div className="w-8 h-8 bg-blue-100 rounded-full flex items-center justify-center text-blue-600 font-bold">
                            {index + 1}
                          </div>
                          <span>{phase.name}</span>
                        </CardTitle>
                        <Badge variant="outline" className={getPriorityColor(phase.priority)}>
                          {getPriorityText(phase.priority)}優先級
                        </Badge>
                      </div>
                    </CardHeader>
                    <CardContent>
                      <div className="space-y-4">
                        <div className="grid grid-cols-2 gap-4 text-sm">
                          <div>
                            <span className="font-medium text-gray-700">工作量:</span>
                            <p className="text-gray-900">{phase.effort}</p>
                          </div>
                          <div>
                            <span className="font-medium text-gray-700">時程:</span>
                            <p className="text-gray-900">{phase.duration}</p>
                          </div>
                        </div>

                        <div>
                          <span className="font-medium text-gray-700 text-sm">元件:</span>
                          <div className="flex flex-wrap gap-1 mt-1">
                            {phase.components.map((component, idx) => (
                              <Badge key={idx} variant="secondary" className="text-xs">
                                {component}
                              </Badge>
                            ))}
                          </div>
                        </div>

                        {selectedPhase === phase.id && (
                          <div className="space-y-3 pt-4 border-t">
                            {phase.dependencies.length > 0 && (
                              <div>
                                <span className="font-medium text-gray-700 text-sm">相依性:</span>
                                <div className="flex flex-wrap gap-1 mt-1">
                                  {phase.dependencies.map((dep, idx) => (
                                    <Badge key={idx} variant="outline" className="text-xs">
                                      {migrationPhases.find((p) => p.id === dep)?.name}
                                    </Badge>
                                  ))}
                                </div>
                              </div>
                            )}

                            <div>
                              <span className="font-medium text-gray-700 text-sm">主要風險:</span>
                              <ul className="mt-1 space-y-1">
                                {phase.risks.map((risk, idx) => (
                                  <li key={idx} className="flex items-start space-x-2 text-sm">
                                    <AlertTriangle className="w-3 h-3 text-yellow-600 mt-0.5 flex-shrink-0" />
                                    <span className="text-gray-600">{risk}</span>
                                  </li>
                                ))}
                              </ul>
                            </div>
                          </div>
                        )}
                      </div>
                    </CardContent>
                  </Card>
                ))}
              </div>

              <Alert>
                <CheckCircle className="h-4 w-4" />
                <AlertDescription>
                  <strong>建議方法:</strong> 從階段
                  1（基礎架構與身份驗證）開始，因為它提供了所有其他階段所需的基礎架構。 階段 1 完成後，階段 2 和 3
                  可以並行進行。
                </AlertDescription>
              </Alert>
            </TabsContent>

            <TabsContent value="mapping" className="space-y-6">
              <Card>
                <CardHeader>
                  <CardTitle>技術對應指南</CardTitle>
                  <CardDescription>了解 Web Forms 概念如何轉換為 Razor Pages</CardDescription>
                </CardHeader>
                <CardContent>
                  <div className="space-y-4">
                    {techMappings.map((mapping, index) => (
                      <div key={index} className="p-4 border rounded-lg">
                        <div className="flex items-center justify-between mb-3">
                          <h4 className="font-semibold text-gray-900">{mapping.category}</h4>
                          <Badge variant="outline" className={getComplexityColor(mapping.complexity)}>
                            {getComplexityText(mapping.complexity)}複雜度
                          </Badge>
                        </div>

                        <div className="grid grid-cols-1 md:grid-cols-2 gap-4 mb-3">
                          <div>
                            <span className="text-sm font-medium text-red-700">Web Forms:</span>
                            <p className="text-sm text-gray-900 font-mono bg-red-50 p-2 rounded mt-1">
                              {mapping.webForms}
                            </p>
                          </div>
                          <div>
                            <span className="text-sm font-medium text-green-700">Razor Pages:</span>
                            <p className="text-sm text-gray-900 font-mono bg-green-50 p-2 rounded mt-1">
                              {mapping.razorPages}
                            </p>
                          </div>
                        </div>

                        <div className="text-sm text-gray-600">
                          <strong>遷移說明:</strong> {mapping.notes}
                        </div>
                      </div>
                    ))}
                  </div>
                </CardContent>
              </Card>
            </TabsContent>
          </Tabs>

          {/* 操作按鈕 */}
          <div className="flex justify-between mt-8">
            <Link href="/analysis">
              <Button variant="outline">
                <ArrowLeft className="w-4 h-4 mr-2" />
                返回分析
              </Button>
            </Link>

            <div className="flex space-x-3">
              <Button variant="outline">
                <Download className="w-4 h-4 mr-2" />
                匯出策略
              </Button>
              <Button
                onClick={() => router.push(`/documentation?fileId=${fileId}`)}
                className="bg-gradient-to-r from-blue-600 to-purple-600 hover:from-blue-700 hover:to-purple-700"
              >
                產生文件
                <ArrowRight className="w-4 h-4 ml-2" />
              </Button>
            </div>
          </div>
        </div>
      </div>
    </div>
  )
}

export default function StrategyPage() {
  return (
    <Suspense fallback={
      <div className="flex items-center justify-center min-h-screen">
        <div className="text-center">
          <div className="animate-spin rounded-full h-12 w-12 border-b-2 border-primary mx-auto mb-4"></div>
          <p className="text-muted-foreground">載入中...</p>
        </div>
      </div>
    }>
      <StrategyPageContent />
    </Suspense>
  )
}
