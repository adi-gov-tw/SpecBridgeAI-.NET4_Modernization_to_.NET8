/**
 * 頂部導航欄組件 - AIEC 風格
 * 
 * 功能：
 * - 白色背景，AIEC 藍色主題
 * - 水平導航選單
 * - 響應式設計（桌面/行動版）
 * - 整合 LLM 設定
 */
'use client'

import { Suspense, useState } from 'react'
import Link from 'next/link'
import { usePathname } from 'next/navigation'
import { 
  Home,
  Upload, 
  BarChart3,
  List,
  FileText,
  Code,
  Menu,
  X,
  Settings
} from 'lucide-react'
import { Button } from '@/components/ui/button'
import { useNavigationParams } from '@/hooks/use-navigation-params'
import { LlmConfigDialog } from './llm-config-dialog'

interface TopNavigationProps {
  className?: string
}

export function TopNavigation(props: TopNavigationProps) {
  return (
    <Suspense fallback={<NavFallback />}>
      <TopNavigationContent {...props} />
    </Suspense>
  )
}

function TopNavigationContent({ className = '' }: TopNavigationProps) {
  const pathname = usePathname()
  const { getNavigationPath } = useNavigationParams()
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false)

  const navigationItems = [
    {
      icon: Home,
      title: '首頁',
      link: '/',
      path: '/'
    },
    {
      icon: Upload,
      title: '專案上傳',
      link: '/upload',
      path: '/upload'
    },
    {
      icon: BarChart3,
      title: '專案分析',
      link: '/analysis',
      path: '/analysis'
    },
    {
      icon: FileText,
      title: '文件產生',
      link: '/documentation',
      path: '/documentation'
    },
    {
      icon: List,
      title: '功能清單',
      link: '/feature-list',
      path: '/feature-list'
    },
    {
      icon: Code,
      title: '程式碼轉換',
      link: '/code-conversion',
      path: '/code-conversion'
    }
  ]

  return (
    <>
      <nav className={`sticky top-0 z-50 bg-white border-b border-gray-200 shadow-sm ${className}`}>
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
          <div className="flex justify-between items-center h-16">
            {/* Logo 區域 */}
            <Link href="/" className="flex items-center space-x-3 flex-shrink-0">
              <div className="w-10 h-10 bg-aiec-primary rounded-lg flex items-center justify-center">
                <Code className="w-6 h-6 text-white" />
              </div>
              <div className="hidden sm:block">
                <h1 className="text-xl font-bold text-aiec-primary">AI 智慧轉碼</h1>
                <p className="text-xs text-gray-500">Code Migration System</p>
              </div>
            </Link>

            {/* 桌面版導航選單 */}
            <div className="hidden md:flex items-center space-x-1">
              {navigationItems.map((item) => {
                const isActive = pathname === item.path
                const navigationPath = getNavigationPath(item.link)
                
                return (
                  <Link
                    key={item.title}
                    href={navigationPath}
                    className={`
                      px-4 py-2 rounded-lg text-base font-medium transition-all duration-200
                      flex items-center space-x-2
                      ${isActive 
                        ? 'bg-aiec-primary text-white shadow-md' 
                        : 'text-gray-700 hover:bg-aiec-primary-light hover:text-aiec-primary'}
                    `}
                  >
                    <item.icon className="w-4 h-4" />
                    <span>{item.title}</span>
                  </Link>
                )
              })}
            </div>

            {/* 右側工具區 */}
            <div className="flex items-center space-x-3">
              {/* LLM 設定 */}
              <LlmConfigDialog 
                trigger={
                  <Button 
                    variant="outline" 
                    size="sm"
                    className="hidden sm:flex items-center space-x-2 border-aiec-primary text-aiec-primary hover:bg-aiec-primary-light"
                  >
                    <Settings className="w-4 h-4" />
                    <span className="hidden lg:inline">LLM 設定</span>
                  </Button>
                }
              />

              {/* 行動版選單按鈕 */}
              <Button
                variant="ghost"
                size="sm"
                className="md:hidden"
                onClick={() => setMobileMenuOpen(true)}
              >
                <Menu className="w-6 h-6" />
              </Button>
            </div>
          </div>
        </div>
      </nav>

      {/* 行動版側邊選單 */}
      {mobileMenuOpen && (
        <>
          {/* 遮罩 */}
          <div 
            className="fixed inset-0 bg-black bg-opacity-50 z-40 md:hidden"
            onClick={() => setMobileMenuOpen(false)}
          />
          
          {/* 選單 */}
          <div className="fixed top-0 right-0 bottom-0 w-80 bg-white shadow-2xl z-50 md:hidden overflow-y-auto">
            <div className="p-6">
              {/* 關閉按鈕 */}
              <div className="flex justify-between items-center mb-8">
                <h2 className="text-xl font-bold text-aiec-primary">選單</h2>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={() => setMobileMenuOpen(false)}
                >
                  <X className="w-6 h-6" />
                </Button>
              </div>

              {/* 選單項目 */}
              <nav className="space-y-2">
                {navigationItems.map((item) => {
                  const isActive = pathname === item.path
                  const navigationPath = getNavigationPath(item.link)
                  
                  return (
                    <Link
                      key={item.title}
                      href={navigationPath}
                      onClick={() => setMobileMenuOpen(false)}
                      className={`
                        flex items-center space-x-3 px-4 py-3 rounded-lg text-base font-medium transition-all
                        ${isActive 
                          ? 'bg-aiec-primary text-white shadow-md' 
                          : 'text-gray-700 hover:bg-aiec-primary-light hover:text-aiec-primary'}
                      `}
                    >
                      <item.icon className="w-5 h-5" />
                      <span>{item.title}</span>
                    </Link>
                  )
                })}
              </nav>

              {/* LLM 設定 (行動版) */}
              <div className="mt-8 pt-8 border-t border-gray-200">
                <LlmConfigDialog 
                  trigger={
                    <button className="w-full flex items-center space-x-3 px-4 py-3 rounded-lg text-base font-medium text-gray-700 hover:bg-aiec-primary-light hover:text-aiec-primary transition-all">
                      <Settings className="w-5 h-5" />
                      <span>LLM 設定</span>
                    </button>
                  }
                />
              </div>
            </div>
          </div>
        </>
      )}
    </>
  )
}

function NavFallback() {
  return (
    <nav className="sticky top-0 z-50 bg-white border-b border-gray-200 shadow-sm">
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
        <div className="flex justify-between items-center h-16">
          <div className="flex items-center space-x-3">
            <div className="w-10 h-10 bg-gray-300 rounded-lg animate-pulse"></div>
            <div className="hidden sm:block">
              <div className="h-5 w-32 bg-gray-300 rounded animate-pulse"></div>
            </div>
          </div>
        </div>
      </div>
    </nav>
  )
}

