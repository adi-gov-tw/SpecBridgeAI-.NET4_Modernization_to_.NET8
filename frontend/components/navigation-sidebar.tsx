/**
 * 導航側邊欄組件 - 智能導航欄
 * 
 * @deprecated 此組件已棄用，請使用 TopNavigation 替代
 * 
 * 功能概述：
 * - 自動保持當前頁面的 fileId 和 model 參數
 * - 響應式設計，支援行動版收合
 * - 系統管理界面風格
 * - 🆕 LLM 設定按鈕
 */
"use client"

import { Suspense } from "react"
import { 
  Upload, 
  FileCode, 
  BarChart3,
  Code,
  FileText,
  Activity,
  Settings,
  List,
} from "lucide-react"
import Link from "next/link"
import { usePathname } from "next/navigation"
import { useNavigationParams } from "@/hooks/use-navigation-params"
import { LlmConfigDialog } from "./llm-config-dialog"

interface NavigationSidebarProps {
  isOpen?: boolean
  onClose?: () => void
  className?: string
}

export function NavigationSidebar(props: NavigationSidebarProps) {
  return (
    <Suspense fallback={<SidebarFallback isOpen={props.isOpen} />}>
      <NavigationSidebarContent {...props} />
    </Suspense>
  )
}

function NavigationSidebarContent({ isOpen = true, onClose, className = "" }: NavigationSidebarProps) {
  const pathname = usePathname()
  const { getNavigationPath } = useNavigationParams()

  /**
   * 側邊欄導航項目配置
   */
  const sidebarItems = [
    {
      icon: Activity,
      title: "首頁",
      description: "工具起始頁面",
      link: "/",
      path: "/"
    },
    {
      icon: Upload,
      title: "專案上傳",
      description: "上傳專案進行分析",
      link: "/upload",
      path: "/upload"
    },
    {
      icon: BarChart3,
      title: "專案分析",
      description: "查看分析結果",
      link: "/analysis",
      path: "/analysis"
    },
    {
      icon: List,
      title: "功能清單",
      description: "編輯功能清單",
      link: "/feature-list",
      path: "/feature-list"
    },
    {
      icon: FileText,
      title: "文件產生",
      description: "產生技術文件",
      link: "/documentation",
      path: "/documentation"
    },
    {
      icon: Code,
      title: "程式碼轉換",
      description: "AI 智能轉換",
      link: "/code-conversion",
      path: "/code-conversion"
    }
  ]

  return (
    <>
      {/* 側邊欄主體 */}
      <aside className={`
        w-64 min-h-screen bg-gradient-to-b from-slate-900 via-slate-800 to-slate-900 border-r border-slate-700
        fixed inset-y-0 left-0 transform transition-transform duration-300 ease-in-out z-30 shadow-2xl
        lg:static lg:transform-none
        ${isOpen ? 'translate-x-0' : '-translate-x-full lg:translate-x-0'}
        flex flex-col
        ${className}
      `}>
        {/* 系統標題區域 */}
        <div className="p-6 border-b border-slate-700 flex-shrink-0">
          <div className="flex items-center space-x-3">
            <div className="relative">
              <div className="w-10 h-10 bg-gradient-to-r from-blue-500 to-indigo-600 rounded-xl flex items-center justify-center shadow-lg">
                <FileCode className="w-6 h-6 text-white" />
              </div>
              <div className="absolute -top-1 -right-1 w-4 h-4 bg-green-500 rounded-full border-2 border-slate-800"></div>
            </div>
            <div>
              <h1 className="text-xl font-bold bg-gradient-to-r from-white to-blue-200 bg-clip-text text-transparent">AI 智慧轉碼</h1>
            </div>
          </div>
        </div>

        {/* 導航選單區域 */}
        <nav className="p-4 space-y-3 flex-1 overflow-y-auto">
          {sidebarItems.map((item) => {
            const isActive = pathname === item.path
            const navigationPath = getNavigationPath(item.link)
            
            return (
              <Link
                key={item.title}
                href={navigationPath}
                className={`
                  group flex items-center space-x-3 p-4 rounded-xl transition-all duration-300 relative overflow-hidden
                  hover:bg-slate-800/50 cursor-pointer
                  ${isActive ? 'bg-gradient-to-r from-blue-600 to-indigo-600 text-white shadow-lg shadow-blue-500/25' : 'text-slate-300'}
                `}
                onClick={() => onClose && onClose()}
              >
                {isActive && (
                  <div className="absolute inset-0 bg-gradient-to-r from-blue-600/20 to-indigo-600/20 animate-pulse"></div>
                )}
                <div className={`
                  relative z-10 w-10 h-10 rounded-lg flex items-center justify-center transition-all duration-300
                  ${isActive ? 'bg-white/20 shadow-lg' : 'bg-slate-700/50 group-hover:bg-slate-700'}
                `}>
                  <item.icon className="w-5 h-5" />
                </div>
                <div className="flex-1 relative z-10">
                  <div className={`
                    text-sm font-semibold transition-colors
                    ${isActive ? 'text-white' : 'text-slate-300 group-hover:text-white'}
                  `}>
                    {item.title}
                  </div>
                  <div className={`
                    text-xs transition-colors
                    ${isActive ? 'text-blue-100' : 'text-slate-400 group-hover:text-slate-300'}
                  `}>
                    {item.description}
                  </div>
                </div>
                {isActive && (
                  <div className="w-2 h-2 bg-white rounded-full animate-pulse relative z-10"></div>
                )}
              </Link>
            )
          })}
        </nav>

        {/* 🆕 LLM 設定區域 */}
        <div className="p-4 border-t border-slate-700 bg-slate-900/50 flex-shrink-0">
          <LlmConfigDialog 
            trigger={
              <button className="w-full group flex items-center space-x-3 p-4 rounded-xl transition-all duration-300 relative overflow-hidden hover:bg-slate-800/50 cursor-pointer text-slate-300">
                <div className="relative z-10 w-10 h-10 rounded-lg flex items-center justify-center transition-all duration-300 bg-slate-700/50 group-hover:bg-slate-700">
                  <Settings className="w-5 h-5" />
                </div>
                <div className="flex-1 relative z-10 text-left">
                  <div className="text-sm font-semibold transition-colors text-slate-300 group-hover:text-white">
                    LLM 設定
                  </div>
                  <div className="text-xs transition-colors text-slate-400 group-hover:text-slate-300">
                    配置模型參數
                  </div>
                </div>
              </button>
            }
          />
        </div>
      </aside>

      {/* 行動版側邊欄遮罩 */}
      {isOpen && onClose && (
        <div 
          className="fixed inset-0 bg-black bg-opacity-50 z-20 lg:hidden"
          onClick={onClose}
        />
      )}
    </>
  )
}

function SidebarFallback({ isOpen = true }: Pick<NavigationSidebarProps, "isOpen">) {
  if (!isOpen) return null
  return (
    <aside className="w-64 min-h-screen bg-slate-900 border-r border-slate-800 animate-pulse" />
  )
}
