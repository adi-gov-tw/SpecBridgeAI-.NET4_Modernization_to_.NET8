/**
 * 首頁組件 - AI 智慧轉碼系統主控台
 * 
 * 功能概述：
 * - AIEC 風格的主控台
 * - 頂部導航欄布局
 * - 專案管理和分析功能入口
 * - 清爽簡潔的介面設計
 * 
 * 技術特色：
 * - 使用 Next.js App Router 架構
 * - 採用 AIEC 藍色主色調
 * - 16px 基礎字體大小
 * - 頂部導航欄設計
 */
"use client"

import { Suspense } from "react"
import { Button } from "@/components/ui/button"
import { Card } from "@/components/ui/card"
import { 
  Upload, 
  FileCode, 
  BarChart3,
  List,
  FileText,
  Code,
  ArrowRight
} from "lucide-react"
import Link from "next/link"
import { TopNavigation } from "@/components/top-navigation"

function HomePageContent() {
  const features = [
    {
      icon: Upload,
      title: "專案上傳",
      description: "上傳您的 .NET Framework 專案，系統會自動分析專案結構",
      link: "/upload",
      color: "text-blue-600"
    },
    {
      icon: BarChart3,
      title: "專案分析",
      description: "AI 深度分析程式碼，識別架構模式和潛在問題",
      link: "/analysis",
      color: "text-green-600"
    },    
    {
      icon: FileText,
      title: "文件產生",
      description: "自動產生系統規格文件和技術文件",
      link: "/documentation",
      color: "text-orange-600"
    },
    {
      icon: List,
      title: "功能清單",
      description: "檢視並編輯系統功能清單，確保轉換完整性",
      link: "/feature-list",
      color: "text-purple-600"
    },

    {
      icon: Code,
      title: "程式碼轉換",
      description: "AI 智能轉換為 .NET 8 Core，保持功能一致性",
      link: "/code-conversion",
      color: "text-indigo-600"
    }
  ]

  return (
    <div className="min-h-screen bg-gray-50">
      {/* 頂部導航 */}
      <TopNavigation />

      {/* 主要內容區域 */}
      <main className="pt-8 pb-16">
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
          {/* 轉換流程引導 - 精簡版 */}
          <div className="bg-gradient-to-r from-blue-50 via-indigo-50 to-purple-50 rounded-xl shadow-sm border border-blue-100 p-6 mb-8">
            <h2 className="text-lg font-bold text-gray-900 mb-4 flex items-center gap-2">
              <span className="w-7 h-7 bg-aiec-primary rounded-lg flex items-center justify-center">
                <ArrowRight className="w-4 h-4 text-white" />
              </span>
              轉換流程
            </h2>
            <div className="flex flex-col md:flex-row items-center justify-between space-y-4 md:space-y-0 md:space-x-4">
              {[
                { step: '上傳專案', icon: Upload, link: '/upload' },
                { step: 'AI 分析', icon: BarChart3, link: '/analysis' },
                { step: '產生文件', icon: FileText, link: '/documentation' },
                { step: '確認功能', icon: List, link: '/feature-list' },
                { step: '程式轉換', icon: Code, link: '/code-conversion' }
              ].map((item, index) => (
                <div key={item.step} className="flex items-center flex-1">
                  <Link href={item.link} className="flex flex-col items-center group cursor-pointer w-full">
                    <div className="relative mb-2">
                      <div className="w-12 h-12 rounded-full bg-aiec-primary text-white flex items-center justify-center font-bold text-base shadow-sm group-hover:shadow-md group-hover:scale-105 transition-all">
                        {index + 1}
                      </div>
                      <div className="absolute -bottom-0.5 -right-0.5 w-6 h-6 bg-white rounded-full flex items-center justify-center shadow-sm">
                        <item.icon className="w-3 h-3 text-aiec-primary" />
                      </div>
                    </div>
                    <span className="text-sm font-medium text-gray-800 text-center group-hover:text-aiec-primary transition-colors">{item.step}</span>
                  </Link>
                  {index < 4 && (
                    <div className="hidden md:flex items-center mx-2 flex-shrink-0">
                      {/* 漂亮的漸層動態箭頭 */}
                      <div className="flex items-center space-x-1">
                        <div className="w-8 h-0.5 bg-gradient-to-r from-blue-400 to-blue-500 rounded-full"></div>
                        <div className="relative">
                          <div className="w-0 h-0 border-t-[6px] border-t-transparent border-l-[10px] border-l-blue-500 border-b-[6px] border-b-transparent"></div>
                          <div className="absolute top-1/2 left-0 -translate-y-1/2 w-1 h-1 bg-blue-500 rounded-full animate-ping"></div>
                        </div>
                      </div>
                    </div>
                  )}
                </div>
              ))}
            </div>
          </div>

          {/* 功能卡片 */}
          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6">
            {features.map((feature) => (
              <Link key={feature.title} href={feature.link}>
                <Card className="p-6 hover:shadow-lg transition-shadow cursor-pointer h-full border-gray-200 hover:border-aiec-primary">
                  <div className={`w-12 h-12 rounded-lg bg-gray-50 flex items-center justify-center mb-4 ${feature.color}`}>
                    <feature.icon className="w-7 h-7" />
                  </div>
                  <h3 className="text-xl font-semibold text-gray-900 mb-2">{feature.title}</h3>
                  <p className="text-base text-gray-600 leading-relaxed">{feature.description}</p>
                </Card>
              </Link>
            ))}
          </div>
        </div>
      </main>
    </div>
  )
}

export default function HomePage() {
  return (
    <Suspense fallback={<PageFallback />}>
      <HomePageContent />
    </Suspense>
  )
}

function PageFallback() {
  return (
    <div className="flex items-center justify-center min-h-screen bg-gray-50">
      <div className="text-center">
        {/* 現代化載入動畫 */}
        <div className="relative w-20 h-20 mx-auto mb-6">
          <div className="absolute inset-0 border-4 border-blue-200 rounded-full animate-spin" style={{ animationDuration: '2s' }}></div>
          <div className="absolute inset-2 border-4 border-aiec-primary border-t-transparent rounded-full animate-spin"></div>
          <div className="absolute inset-0 flex items-center justify-center">
            <div className="w-6 h-6 bg-aiec-primary rounded-lg animate-pulse"></div>
          </div>
        </div>
        <p className="text-lg font-medium text-gray-700">載入中...</p>
        <div className="flex items-center justify-center space-x-1 mt-4">
          <div className="w-2 h-2 bg-aiec-primary rounded-full animate-bounce"></div>
          <div className="w-2 h-2 bg-aiec-primary rounded-full animate-bounce" style={{ animationDelay: '150ms' }}></div>
          <div className="w-2 h-2 bg-aiec-primary rounded-full animate-bounce" style={{ animationDelay: '300ms' }}></div>
        </div>
      </div>
    </div>
  )
}
