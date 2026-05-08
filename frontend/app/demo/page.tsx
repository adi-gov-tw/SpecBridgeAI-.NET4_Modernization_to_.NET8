"use client"

import { useState } from "react"
import { Button } from "@/components/ui/button"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Badge } from "@/components/ui/badge"
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs"
import { Progress } from "@/components/ui/progress"
import {
  ArrowLeft,
  Play,
  Pause,
  RotateCcw,
  FileCode,
  Package,
  CheckCircle,
  AlertTriangle,
  Clock,
  Users,
  Target,
  Zap,
  Shield,
  Download,
  Eye,
  ArrowRight,
} from "lucide-react"
import Link from "next/link"

interface DemoStep {
  id: string
  title: string
  description: string
  duration: number
  status: "pending" | "running" | "completed"
  progress: number
}

export default function DemoPage() {
  const [isPlaying, setIsPlaying] = useState(false)
  const [currentStep, setCurrentStep] = useState(0)
  const [demoSteps, setDemoSteps] = useState<DemoStep[]>([
    {
      id: "upload",
      title: "專案上傳",
      description: "上傳示範 Web Forms 專案",
      duration: 3000,
      status: "pending",
      progress: 0,
    },
    {
      id: "validation",
      title: "檔案驗證",
      description: "驗證專案結構和必要檔案",
      duration: 2000,
      status: "pending",
      progress: 0,
    },
    {
      id: "analysis",
      title: "智能分析",
      description: "分析程式碼複雜度和相依性",
      duration: 4000,
      status: "pending",
      progress: 0,
    },
    {
      id: "strategy",
      title: "策略產生",
      description: "產生個人化遷移策略",
      duration: 3000,
      status: "pending",
      progress: 0,
    },
    {
      id: "documentation",
      title: "文件產生",
      description: "產生完整的遷移文件",
      duration: 2500,
      status: "pending",
      progress: 0,
    },
  ])

  const startDemo = async () => {
    setIsPlaying(true)
    setCurrentStep(0)

    // 重置所有步驟
    setDemoSteps((prev) =>
      prev.map((step) => ({
        ...step,
        status: "pending",
        progress: 0,
      })),
    )

    // 執行每個步驟
    for (let i = 0; i < demoSteps.length; i++) {
      setCurrentStep(i)
      setDemoSteps((prev) => prev.map((step, index) => (index === i ? { ...step, status: "running" } : step)))

      // 模擬進度
      const stepDuration = demoSteps[i].duration
      const progressInterval = stepDuration / 100

      for (let progress = 0; progress <= 100; progress += 2) {
        if (!isPlaying) break
        await new Promise((resolve) => setTimeout(resolve, progressInterval))
        setDemoSteps((prev) => prev.map((step, index) => (index === i ? { ...step, progress } : step)))
      }

      // 完成步驟
      setDemoSteps((prev) =>
        prev.map((step, index) => (index === i ? { ...step, status: "completed", progress: 100 } : step)),
      )

      await new Promise((resolve) => setTimeout(resolve, 500))
    }

    setIsPlaying(false)
  }

  const pauseDemo = () => {
    setIsPlaying(false)
  }

  const resetDemo = () => {
    setIsPlaying(false)
    setCurrentStep(0)
    setDemoSteps((prev) =>
      prev.map((step) => ({
        ...step,
        status: "pending",
        progress: 0,
      })),
    )
  }

  const getStepIcon = (status: string) => {
    switch (status) {
      case "running":
        return <div className="w-3 h-3 bg-blue-500 rounded-full animate-pulse" />
      case "completed":
        return <CheckCircle className="w-4 h-4 text-green-600" />
      default:
        return <div className="w-3 h-3 bg-gray-300 rounded-full" />
    }
  }

  // 示範資料
  const samplePackages = [
    { name: "EntityFramework", version: "6.4.4", status: "upgrade", color: "bg-blue-100 text-blue-800" },
    { name: "Newtonsoft.Json", version: "12.0.3", status: "compatible", color: "bg-green-100 text-green-800" },
    { name: "System.Web.Mvc", version: "5.2.7", status: "replace", color: "bg-orange-100 text-orange-800" },
    { name: "jQuery", version: "3.4.1", status: "upgrade", color: "bg-blue-100 text-blue-800" },
  ]

  const sampleFiles = [
    { type: ".aspx 頁面", count: 24, complexity: "medium", risk: "medium" },
    { type: ".ascx 控制項", count: 8, complexity: "low", risk: "low" },
    { type: ".master 主版頁面", count: 2, complexity: "high", risk: "high" },
    { type: "程式碼後置", count: 32, complexity: "high", risk: "high" },
  ]

  const samplePhases = [
    {
      name: "基礎架構與身份驗證",
      priority: "high",
      effort: "3-4 週",
      components: ["使用者身份驗證", "工作階段管理", "基礎版面配置"],
    },
    {
      name: "核心業務邏輯",
      priority: "high",
      effort: "6-8 週",
      components: ["產品管理", "訂單處理", "客戶管理"],
    },
    {
      name: "報表與分析",
      priority: "medium",
      effort: "4-5 週",
      components: ["銷售報表", "分析儀表板", "匯出功能"],
    },
  ]

  const overallProgress = demoSteps.reduce((sum, step) => sum + step.progress, 0) / demoSteps.length

  return (
    <div className="min-h-screen bg-gradient-to-br from-slate-50 to-blue-50">
      {/* 標題列 */}
      <header className="border-b bg-white/80 backdrop-blur-sm">
        <div className="container mx-auto px-4 py-4">
          <div className="flex items-center justify-between">
            <div className="flex items-center space-x-4">
              <Link href="/">
                <Button variant="ghost" size="sm">
                  <ArrowLeft className="w-4 h-4 mr-2" />
                  返回首頁
                </Button>
              </Link>
              <div>
                <h1 className="text-xl font-bold text-gray-900">互動式示範</h1>
                <p className="text-sm text-gray-600">體驗完整的 .NET 遷移流程</p>
              </div>
            </div>
            <Badge variant="secondary" className="bg-purple-100 text-purple-800">
              示範模式
            </Badge>
          </div>
        </div>
      </header>

      <div className="container mx-auto px-4 py-8">
        <div className="max-w-6xl mx-auto">
          {/* 示範控制 */}
          <Card className="mb-8">
            <CardHeader>
              <CardTitle className="flex items-center space-x-2">
                <Play className="w-5 h-5" />
                <span>示範控制台</span>
              </CardTitle>
              <CardDescription>
                觀看完整的 .NET Framework 到 .NET 8 遷移流程示範。這個示範展示了我們平台的所有主要功能。
              </CardDescription>
            </CardHeader>
            <CardContent>
              <div className="flex items-center justify-between mb-6">
                <div className="flex space-x-3">
                  <Button onClick={startDemo} disabled={isPlaying} className="bg-green-600 hover:bg-green-700">
                    <Play className="w-4 h-4 mr-2" />
                    開始示範
                  </Button>
                  <Button onClick={pauseDemo} disabled={!isPlaying} variant="outline">
                    <Pause className="w-4 h-4 mr-2" />
                    暫停
                  </Button>
                  <Button onClick={resetDemo} variant="outline">
                    <RotateCcw className="w-4 h-4 mr-2" />
                    重置
                  </Button>
                </div>
                <div className="text-sm text-gray-600">
                  總進度: {Math.round(overallProgress)}% | 步驟 {currentStep + 1} / {demoSteps.length}
                </div>
              </div>

              <Progress value={overallProgress} className="h-3 mb-4" />

              {/* 步驟列表 */}
              <div className="space-y-3">
                {demoSteps.map((step, index) => (
                  <div
                    key={step.id}
                    className={`flex items-center space-x-4 p-3 rounded-lg transition-colors ${
                      index === currentStep && isPlaying ? "bg-blue-50 border border-blue-200" : "bg-gray-50"
                    }`}
                  >
                    <div className="flex-shrink-0">{getStepIcon(step.status)}</div>
                    <div className="flex-1">
                      <div className="flex items-center justify-between mb-1">
                        <span className="font-medium text-gray-900">{step.title}</span>
                        <span className="text-xs text-gray-500">{step.progress}%</span>
                      </div>
                      <p className="text-sm text-gray-600">{step.description}</p>
                      {step.status === "running" && <Progress value={step.progress} className="h-1 mt-2" />}
                    </div>
                  </div>
                ))}
              </div>
            </CardContent>
          </Card>

          {/* 示範結果 */}
          <Tabs defaultValue="analysis" className="w-full">
            <TabsList className="grid w-full grid-cols-4">
              <TabsTrigger value="analysis">分析結果</TabsTrigger>
              <TabsTrigger value="strategy">遷移策略</TabsTrigger>
              <TabsTrigger value="documentation">文件預覽</TabsTrigger>
              <TabsTrigger value="benefits">效益分析</TabsTrigger>
            </TabsList>

            <TabsContent value="analysis" className="space-y-6">
              <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
                {/* NuGet 套件分析 */}
                <Card>
                  <CardHeader>
                    <CardTitle className="flex items-center space-x-2">
                      <Package className="w-5 h-5" />
                      <span>NuGet 套件分析</span>
                    </CardTitle>
                    <CardDescription>示範專案的套件相容性分析</CardDescription>
                  </CardHeader>
                  <CardContent>
                    <div className="space-y-3">
                      {samplePackages.map((pkg, index) => (
                        <div key={index} className="flex items-center justify-between p-3 border rounded-lg">
                          <div>
                            <h4 className="font-medium text-gray-900">{pkg.name}</h4>
                            <p className="text-sm text-gray-600">v{pkg.version}</p>
                          </div>
                          <Badge variant="outline" className={pkg.color}>
                            {pkg.status === "upgrade" ? "升級" : pkg.status === "compatible" ? "相容" : "替換"}
                          </Badge>
                        </div>
                      ))}
                    </div>
                  </CardContent>
                </Card>

                {/* 檔案複雜度分析 */}
                <Card>
                  <CardHeader>
                    <CardTitle className="flex items-center space-x-2">
                      <FileCode className="w-5 h-5" />
                      <span>檔案複雜度分析</span>
                    </CardTitle>
                    <CardDescription>各類型檔案的遷移複雜度評估</CardDescription>
                  </CardHeader>
                  <CardContent>
                    <div className="space-y-3">
                      {sampleFiles.map((file, index) => (
                        <div key={index} className="p-3 border rounded-lg">
                          <div className="flex items-center justify-between mb-2">
                            <h4 className="font-medium text-gray-900">{file.type}</h4>
                            <Badge variant="outline">{file.count} 個檔案</Badge>
                          </div>
                          <div className="flex items-center space-x-2">
                            <Badge
                              variant="outline"
                              className={
                                file.complexity === "low"
                                  ? "bg-green-100 text-green-800"
                                  : file.complexity === "medium"
                                    ? "bg-yellow-100 text-yellow-800"
                                    : "bg-red-100 text-red-800"
                              }
                            >
                              {file.complexity === "low" ? "低" : file.complexity === "medium" ? "中" : "高"}複雜度
                            </Badge>
                            <Badge
                              variant="outline"
                              className={
                                file.risk === "low"
                                  ? "bg-green-100 text-green-800"
                                  : file.risk === "medium"
                                    ? "bg-yellow-100 text-yellow-800"
                                    : "bg-red-100 text-red-800"
                              }
                            >
                              {file.risk === "low" ? "低" : file.risk === "medium" ? "中" : "高"}風險
                            </Badge>
                          </div>
                        </div>
                      ))}
                    </div>
                  </CardContent>
                </Card>
              </div>
            </TabsContent>

            <TabsContent value="strategy" className="space-y-6">
              {/* 策略概覽 */}
              <Card>
                <CardHeader>
                  <CardTitle className="flex items-center space-x-2">
                    <Target className="w-5 h-5" />
                    <span>遷移策略概覽</span>
                  </CardTitle>
                  <CardDescription>基於示範專案分析的個人化遷移策略</CardDescription>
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
                      <p className="text-2xl font-bold text-purple-600">3 階段</p>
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

              {/* 遷移階段 */}
              <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
                {samplePhases.map((phase, index) => (
                  <Card key={index}>
                    <CardHeader>
                      <div className="flex items-center justify-between">
                        <CardTitle className="flex items-center space-x-3">
                          <div className="w-8 h-8 bg-blue-100 rounded-full flex items-center justify-center text-blue-600 font-bold">
                            {index + 1}
                          </div>
                          <span className="text-base">{phase.name}</span>
                        </CardTitle>
                        <Badge
                          variant="outline"
                          className={
                            phase.priority === "high"
                              ? "bg-red-100 text-red-800"
                              : phase.priority === "medium"
                                ? "bg-yellow-100 text-yellow-800"
                                : "bg-green-100 text-green-800"
                          }
                        >
                          {phase.priority === "high" ? "高" : phase.priority === "medium" ? "中" : "低"}優先級
                        </Badge>
                      </div>
                    </CardHeader>
                    <CardContent>
                      <div className="space-y-3">
                        <div>
                          <span className="font-medium text-gray-700 text-sm">工作量:</span>
                          <p className="text-gray-900">{phase.effort}</p>
                        </div>
                        <div>
                          <span className="font-medium text-gray-700 text-sm">主要元件:</span>
                          <div className="flex flex-wrap gap-1 mt-1">
                            {phase.components.map((component, idx) => (
                              <Badge key={idx} variant="secondary" className="text-xs">
                                {component}
                              </Badge>
                            ))}
                          </div>
                        </div>
                      </div>
                    </CardContent>
                  </Card>
                ))}
              </div>
            </TabsContent>

            <TabsContent value="documentation" className="space-y-6">
              <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
                {/* 文件範本 */}
                <Card>
                  <CardHeader>
                    <CardTitle>可產生的文件</CardTitle>
                    <CardDescription>示範專案可產生的完整文件清單</CardDescription>
                  </CardHeader>
                  <CardContent>
                    <div className="space-y-4">
                      {[
                        {
                          name: "系統規格文件 (SA)",
                          type: "系統分析",
                          pages: 45,
                          color: "bg-blue-100 text-blue-800",
                        },
                        {
                          name: "系統功能清單",
                          type: "功能對應",
                          pages: 32,
                          color: "bg-green-100 text-green-800",
                        },
                        {
                          name: "單元測試文件",
                          type: "測試",
                          pages: 28,
                          color: "bg-purple-100 text-purple-800",
                        },
                        {
                          name: "逐步遷移指南",
                          type: "系統分析",
                          pages: 67,
                          color: "bg-blue-100 text-blue-800",
                        },
                      ].map((doc, index) => (
                        <div key={index} className="flex items-center justify-between p-3 border rounded-lg">
                          <div>
                            <h4 className="font-medium text-gray-900">{doc.name}</h4>
                            <div className="flex items-center space-x-2 mt-1">
                              <Badge variant="outline" className={doc.color}>
                                {doc.type}
                              </Badge>
                              <span className="text-sm text-gray-500">{doc.pages} 頁</span>
                            </div>
                          </div>
                          <div className="flex space-x-2">
                            <Button variant="outline" size="sm">
                              <Eye className="w-4 h-4 mr-1" />
                              預覽
                            </Button>
                            <Button size="sm">
                              <Download className="w-4 h-4 mr-1" />
                              下載
                            </Button>
                          </div>
                        </div>
                      ))}
                    </div>
                  </CardContent>
                </Card>

                {/* 文件內容預覽 */}
                <Card>
                  <CardHeader>
                    <CardTitle>文件內容預覽</CardTitle>
                    <CardDescription>系統規格文件的部分內容預覽</CardDescription>
                  </CardHeader>
                  <CardContent>
                    <div className="bg-gray-50 p-4 rounded-lg text-sm">
                      <h4 className="font-bold text-gray-900 mb-3">1. 專案概覽</h4>
                      <p className="text-gray-700 mb-4">
                        本專案為典型的 .NET Framework 4.0 Web Forms 應用程式，包含 24 個 .aspx
                        頁面、8個使用者控制項和完整的業務邏輯層。
                      </p>

                      <h4 className="font-bold text-gray-900 mb-3">2. 技術架構分析</h4>
                      <ul className="list-disc list-inside text-gray-700 space-y-1 mb-4">
                        <li>使用 Entity Framework 6.4.4 進行資料存取</li>
                        <li>採用三層式架構設計</li>
                        <li>包含自訂身份驗證機制</li>
                        <li>使用 jQuery 和 Bootstrap 4.6</li>
                      </ul>

                      <h4 className="font-bold text-gray-900 mb-3">3. 遷移建議</h4>
                      <p className="text-gray-700">
                        建議採用分階段遷移方式，優先處理身份驗證和核心業務邏輯，預估總工作量為 4-5 個月...
                      </p>
                    </div>
                  </CardContent>
                </Card>
              </div>
            </TabsContent>

            <TabsContent value="benefits" className="space-y-6">
              {/* 效益分析 */}
              <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-6">
                <Card>
                  <CardContent className="p-6 text-center">
                    <div className="w-12 h-12 bg-green-100 rounded-full flex items-center justify-center mx-auto mb-4">
                      <Clock className="w-6 h-6 text-green-600" />
                    </div>
                    <h3 className="font-semibold text-gray-900 mb-2">時間節省</h3>
                    <p className="text-3xl font-bold text-green-600 mb-1">60%</p>
                    <p className="text-sm text-gray-600">相比手動遷移</p>
                  </CardContent>
                </Card>

                <Card>
                  <CardContent className="p-6 text-center">
                    <div className="w-12 h-12 bg-blue-100 rounded-full flex items-center justify-center mx-auto mb-4">
                      <Shield className="w-6 h-6 text-blue-600" />
                    </div>
                    <h3 className="font-semibold text-gray-900 mb-2">風險降低</h3>
                    <p className="text-3xl font-bold text-blue-600 mb-1">75%</p>
                    <p className="text-sm text-gray-600">自動化檢查</p>
                  </CardContent>
                </Card>

                <Card>
                  <CardContent className="p-6 text-center">
                    <div className="w-12 h-12 bg-purple-100 rounded-full flex items-center justify-center mx-auto mb-4">
                      <FileCode className="w-6 h-6 text-purple-600" />
                    </div>
                    <h3 className="font-semibold text-gray-900 mb-2">程式碼品質</h3>
                    <p className="text-3xl font-bold text-purple-600 mb-1">8.5/10</p>
                    <p className="text-sm text-gray-600">品質評分</p>
                  </CardContent>
                </Card>

                <Card>
                  <CardContent className="p-6 text-center">
                    <div className="w-12 h-12 bg-orange-100 rounded-full flex items-center justify-center mx-auto mb-4">
                      <Target className="w-6 h-6 text-orange-600" />
                    </div>
                    <h3 className="font-semibold text-gray-900 mb-2">成功率</h3>
                    <p className="text-3xl font-bold text-orange-600 mb-1">95%</p>
                    <p className="text-sm text-gray-600">遷移成功率</p>
                  </CardContent>
                </Card>
              </div>

              {/* 對比分析 */}
              <Card>
                <CardHeader>
                  <CardTitle>遷移前後對比</CardTitle>
                  <CardDescription>使用我們的平台進行遷移的效益對比</CardDescription>
                </CardHeader>
                <CardContent>
                  <div className="grid grid-cols-1 lg:grid-cols-2 gap-8">
                    <div>
                      <h4 className="font-semibold text-red-700 mb-4">傳統手動遷移</h4>
                      <div className="space-y-3">
                        {[
                          "需要 8-12 個月完成",
                          "高風險，容易出錯",
                          "需要深度 .NET 專業知識",
                          "文件不完整",
                          "測試覆蓋率低",
                          "維護困難",
                        ].map((item, index) => (
                          <div key={index} className="flex items-center space-x-3">
                            <AlertTriangle className="w-4 h-4 text-red-500 flex-shrink-0" />
                            <span className="text-gray-700">{item}</span>
                          </div>
                        ))}
                      </div>
                    </div>

                    <div>
                      <h4 className="font-semibold text-green-700 mb-4">使用我們的平台</h4>
                      <div className="space-y-3">
                        {[
                          "4-5 個月快速完成",
                          "自動化檢查，降低風險",
                          "智能建議，無需專家",
                          "完整文件自動產生",
                          "全面測試策略",
                          "持續支援和更新",
                        ].map((item, index) => (
                          <div key={index} className="flex items-center space-x-3">
                            <CheckCircle className="w-4 h-4 text-green-500 flex-shrink-0" />
                            <span className="text-gray-700">{item}</span>
                          </div>
                        ))}
                      </div>
                    </div>
                  </div>
                </CardContent>
              </Card>
            </TabsContent>
          </Tabs>

          {/* 行動呼籲 */}
          <Card className="mt-8 bg-gradient-to-r from-blue-600 to-purple-600 text-white">
            <CardContent className="p-8 text-center">
              <h3 className="text-2xl font-bold mb-4">準備開始您的遷移之旅了嗎？</h3>
              <p className="text-blue-100 mb-6 max-w-2xl mx-auto">
                剛才的示範展示了我們平台的強大功能。現在就上傳您的專案，獲得個人化的遷移分析和建議！
              </p>
              <div className="flex flex-col sm:flex-row gap-4 justify-center">
                <Link href="/upload">
                  <Button size="lg" variant="secondary" className="bg-white text-blue-600 hover:bg-gray-100">
                    立即開始遷移
                    <ArrowRight className="ml-2 w-5 h-5" />
                  </Button>
                </Link>
                <Button
                  size="lg"
                  variant="outline"
                  className="border-white text-white hover:bg-white/10 bg-transparent"
                >
                  聯絡專家諮詢
                </Button>
              </div>
            </CardContent>
          </Card>
        </div>
      </div>
    </div>
  )
}
