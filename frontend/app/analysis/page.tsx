/**
 * 專案分析頁面組件 - AI 驅動的 .NET Framework 專案分析
 * 
 * 功能概述：
 * - 系統管理界面風格的專案分析頁面
 * - 左側導航欄 + 主要內容區域布局
 * - 即時顯示 AI 分析進度和狀態
 * - 專案結構樹狀視覺化展示
 * - 檔案統計和複雜度評估
 * - 分析結果展示和導航
 * - 支援多種 AI 模型（GPT OSS、OpenAI、Gemini）
 * 
 * 技術特色：
 * - 與首頁一致的系統管理界面風格
 * - 使用 React Hooks 進行狀態管理
 * - 輪詢機制追蹤長時間運行的分析任務
 * - 遞迴演算法處理專案結構樹
 * - 即時進度更新和用戶反饋
 * - 錯誤處理和重試機制
 */
'use client'

// 強制動態渲染,避免在建置時預渲染
export const dynamic = 'force-dynamic'

import { useState, useEffect, useRef, Suspense } from 'react'
import { useSearchParams } from 'next/navigation'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Progress } from '@/components/ui/progress'
import { Badge } from '@/components/ui/badge'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Collapsible, CollapsibleContent, CollapsibleTrigger } from '@/components/ui/collapsible'
import {
  CheckCircle,
  ArrowLeft,
  ArrowRight,
  FileCode,
  Upload,
  BarChart3,
  Code,
  FileText,
  Activity,
  Menu,
  X,
  ChevronDown
} from 'lucide-react'
import Link from 'next/link'
import { useRouter } from 'next/navigation'
import { fetchApi } from '@/lib/api'
import { TopNavigation } from '@/components/top-navigation'

/**
 * 分析步驟的資料結構
 * 追蹤每個分析階段的狀態和進度
 */
interface AnalysisStep {
  id: string                                              // 步驟識別碼
  name: string                                            // 步驟顯示名稱
  status: 'pending' | 'running' | 'completed' | 'error'  // 執行狀態
  progress: number                                        // 進度百分比 (0-100)
  details?: string                                        // 詳細資訊或錯誤訊息
}

/**
 * 檔案節點的資料結構
 * 用於建構專案目錄樹狀結構
 */
interface FileNode {
  name: string                    // 檔案或目錄名稱
  type: 'file' | 'directory'     // 節點類型
  children?: FileNode[]           // 子節點（僅目錄有此屬性）
}

/**
 * 專案結構樹狀展示組件
 * 遞迴渲染檔案和目錄的層次結構
 * 
 * @param tree - 檔案節點陣列
 * @returns 樹狀結構的 JSX 元素
 */
const ProjectStructureTree: React.FC<{ tree: FileNode[] }> = ({ tree }) => {
  /**
   * 遞迴渲染樹狀結構
   * 
   * @param nodes - 當前層級的節點陣列
   * @param prefix - 當前層級的前綴字符（用於繪製樹狀線條）
   * @returns 渲染後的節點陣列
   */
  const renderTree = (nodes: FileNode[], prefix = "") => {
    return nodes.map((node, index) => {
      const isLast = index === nodes.length - 1;                    // 是否為最後一個節點
      const newPrefix = prefix + (isLast ? "    " : "│   ");        // 計算子節點的前綴
      const connector = isLast ? "└── " : "├── ";                   // 選擇連接符號

      return (
        <div key={node.name}>
          <div className="flex items-center">
            {/* 樹狀線條和連接符 */}
            <span className="mr-2">{prefix}{connector}</span>
            {/* 檔案/目錄圖標 */}
            <span className="mr-2">{node.type === 'directory' ? '📁' : '📄'}</span>
            {/* 檔案/目錄名稱 */}
            <span>{node.name}</span>
          </div>
          {/* 遞迴渲染子節點 */}
          {node.children && renderTree(node.children, newPrefix)}
        </div>
      );
    });
  };

  return <>{renderTree(tree)}</>;
};

interface AnalysisPageContentProps {
  fileId: string | null
  selectedModel: string
}

/**
 * AnalysisPageContent - 分析頁面主要內容組件
 * 
 * 這是專案分析頁面的核心組件，負責：
 * 1. 管理分析流程的狀態（進行中、完成、錯誤等）
 * 2. 顯示專案結構樹狀圖
 * 3. 追蹤 AI 分析進度（輪詢後端 API）
 * 4. 展示分析結果和統計資料
 * 
 * @param fileId - 上傳檔案的唯一識別碼，用於追蹤分析任務
 * @param selectedModel - 使用者選擇的 AI 模型（openai/gptoss/gemini）
 */
function AnalysisPageContent({ fileId, selectedModel }: AnalysisPageContentProps) {
  // ==================== 分析步驟狀態管理 ====================
  // 追蹤整個分析流程的各個步驟和狀態
  const [analysisSteps, setAnalysisSteps] = useState<AnalysisStep[]>([
    { id: 'structure', name: '分析專案結構', status: 'pending', progress: 0 },
  ])
  const [isComplete, setIsComplete] = useState(false)                          // 分析是否完成的標記
  
  // ==================== 專案結構相關狀態 ====================
  const [projectTree, setProjectTree] = useState<FileNode[]>([]);             // 專案目錄樹狀結構（用於視覺化展示）
  const [analysisResult, setAnalysisResult] = useState<string | null>(null);  // AI 分析結果（JSON 格式字串）
  
  // ==================== 檔案分析進度相關狀態 ====================
  const [totalFiles, setTotalFiles] = useState<number>(0);                    // 專案中的總檔案數量
  const [analyzedFiles, setAnalyzedFiles] = useState<number>(0);              // 已完成分析的檔案數量
  const [currentAnalyzingFile, setCurrentAnalyzingFile] = useState<string | null>(null); // 目前正在分析的檔案路徑
  
  // ==================== 路由和參數管理 ====================
  const router = useRouter()                                                  // Next.js 路由器實例
  const analysisStarted = useRef(false);                                      // 使用 ref 防止 useEffect 重複執行導致的重複分析
  
  // ==================== 錯誤處理狀態 ====================
  const [analysisError, setAnalysisError] = useState<string | null>(null)         // 分析錯誤訊息

  /**
   * 格式化檔案路徑，只顯示 extracted 之後的部分
   * @param filePath - 完整的檔案路徑
   * @returns 格式化後的路徑
   */
  const formatDisplayPath = (filePath: string): string => {
    if (!filePath) return '';
    
    // 尋找 "extracted" 關鍵字的位置
    const extractedIndex = filePath.indexOf('extracted');
    
    if (extractedIndex !== -1) {
      // 找到 extracted，取得其後的路徑（跳過 "extracted\" 或 "extracted/"）
      const afterExtracted = filePath.substring(extractedIndex + 'extracted'.length);
      // 移除開頭的斜線或反斜線
      return afterExtracted.replace(/^[\/\\]+/, '');
    }
    
    // 如果沒有找到 extracted，返回原始路徑
    return filePath;
  };

  /**
   * 主要的 useEffect Hook
   * 負責啟動和管理整個分析流程
   */
  useEffect(() => {
    // 防止重複啟動分析
    if (analysisStarted.current) return;
    analysisStarted.current = true;

    /**
     * fetchProjectStructure - 取得專案結構並啟動 AI 分析流程
     * 
     * 這個函數是整個分析流程的核心，負責：
     * 1. 從後端 API 取得專案的目錄樹狀結構
     * 2. 計算專案中的總檔案數量
     * 3. 觸發後端的 AI 分析任務
     * 4. 透過輪詢機制持續追蹤分析進度
     * 5. 取得最終的分析結果
     * 
     * 流程說明：
     * - 使用 AbortController 允許取消長時間執行的請求
     * - 採用輪詢（polling）方式每 3 秒查詢一次進度
     * - 支援分析失敗時的重試機制
     * - 分析完成後自動取得完整的 AI 分析結果
     */
    const fetchProjectStructure = async () => {
      // 安全檢查：沒有檔案 ID 就不執行任何操作
      if (!fileId) return;

      // 建立 AbortController 用於可能的請求取消操作
      const controller = new AbortController();
      // 註解：之前有 30 分鐘的超時限制，但已移除讓分析可以持續進行
      // const timeoutId = setTimeout(() => controller.abort(), 1800000);
      
      try {
        // === 步驟 0: 檢查專案是否已完成分析 ===
        // 先嘗試獲取分析進度，判斷是否已經完成
        try {
          const progressData = await fetchApi(`ProjectAnalysis/analysis-progress/${fileId}`);
          console.log('檢查專案狀態:', progressData);
          
          if (progressData.status === 'Completed') {
            console.log('專案已完成分析，直接載入結果');
            
            // 載入專案結構
            const fileTreeData = await fetchApi(`ProjectAnalysis/file-tree/${fileId}`, { signal: controller.signal });
            setProjectTree(fileTreeData.children);
            
            const allFiles = collectAllFiles(fileTreeData.children);
            setTotalFiles(allFiles.length);
            setAnalyzedFiles(allFiles.length);
            
            // 載入分析結果
            try {
              const aiAnalysisData = await fetchApi(`ProjectAnalysis/analysis-results/${fileId}`);
              setAnalysisResult(JSON.stringify(aiAnalysisData, null, 2));
              setIsComplete(true);
              console.log('已完成分析的專案載入成功');
              return; // 直接返回，不執行後續的分析流程
            } catch (resultError) {
              console.error('載入分析結果失敗:', resultError);
              // 如果載入結果失敗，繼續執行正常的分析流程
            }
          }
        } catch (progressError) {
          console.log('無法取得進度資訊，可能是新專案:', progressError);
          // 如果無法取得進度（可能是新專案），繼續執行正常的分析流程
        }
        
        // === 步驟 1: 從後端取得專案的檔案樹狀結構 ===
        // API 回傳格式: { name: string, type: 'file'|'directory', children?: FileNode[] }
        const fileTreeData = await fetchApi(`ProjectAnalysis/file-tree/${fileId}`, { signal: controller.signal });
        setProjectTree(fileTreeData.children);  // 儲存樹狀結構到 state 供 UI 渲染使用

        // === 步驟 2: 遞迴計算專案中的所有檔案數量 ===
        const allFiles = collectAllFiles(fileTreeData.children);
        const totalFileCount = allFiles.length;
        setTotalFiles(totalFileCount);

        console.log(`專案包含 ${totalFileCount} 個檔案，開始觸發 AI 分析...`);

        // === 步驟 3: 準備 AI 模型資訊 ===
        const modelDisplayNames: { [key: string]: string } = {
          'openai': 'OpenAI GPT',
          'gptoss': 'GPT OSS', 
          'huggingface': 'Huggingface',
          'gemini': 'Gemini'
        };

        const displayName = modelDisplayNames[selectedModel] || selectedModel;
        console.log(`選擇的模型: ${displayName}`);

        // === 步驟 4: 啟動 AI 分析流程 ===
        setCurrentAnalyzingFile(`正在啟動 AI 分析... (${displayName})`);
        
        try {
          // 優先使用新的 start-analysis API
          await fetchApi(`ProjectAnalysis/start-analysis/${fileId}`, { method: 'POST' });
          console.log("分析已成功啟動");
        } catch (error) {
          console.error("啟動分析失敗:", error);
          // 如果新的 API 失敗，嘗試舊的方式作為備用
          try {
            fetchApi(`ProjectAnalysis/analysis/${fileId}`).catch(() => {});
          } catch (fallbackError) {
            console.log("分析啟動請求已發送（fallback）");
          }
        }

        // === 步驟 5: 等待後端開始處理 ===
        await new Promise(resolve => setTimeout(resolve, 2000));

        // === 步驟 6: 開始輪詢分析進度 ===
        // 採用輪詢（polling）機制：每 3 秒向後端查詢一次進度，直到分析完成
        // 這是處理長時間運行任務的常見模式，因為 AI 分析可能需要數分鐘甚至更久
        let analysisCompleted = false;  // 分析完成標記
        let pollCount = 0;               // 輪詢計數器，用於追蹤查詢次數和實施重試邏輯
        // 註解：之前有最大輪詢次數限制，現已移除讓分析持續進行直到完成

        // 輪詢迴圈：持續查詢直到分析完成或失敗
        while (!analysisCompleted) {
          try {
            console.log(`輪詢第 ${pollCount + 1} 次，查詢進度 API...`);
            
            // 呼叫進度查詢 API
            // 後端回傳格式: { 
            //   status: 'NotStarted'|'InProgress'|'Completed'|'Failed',
            //   totalFiles: number,
            //   completedFiles: number,
            //   failedFiles: number,
            //   currentFile: string,
            //   progressPercentage: number,
            //   errorMessage?: string
            // }
            const progressData = await fetchApi(`ProjectAnalysis/analysis-progress/${fileId}`);
            console.log('進度資料:', progressData);
            
            // === 更新前端 UI 的進度狀態 ===
            // 更新總檔案數（後端可能重新計算過，所以使用後端的數字）
            setTotalFiles(progressData.totalFiles || totalFileCount);
            // 已分析檔案數 = 成功分析的 + 失敗的（兩者都算已處理）
            setAnalyzedFiles(progressData.completedFiles + progressData.failedFiles);
            // 顯示當前正在分析的檔案路徑
            setCurrentAnalyzingFile(progressData.currentFile || "正在分析...");
            
            // 計算並更新進度百分比（確保不超過 100%）
            const progress = Math.min(progressData.progressPercentage || 0, 100);
            setAnalysisSteps((prev) => 
              prev.map((step) => 
                // 只更新 'structure' 步驟的進度
                step.id === 'structure' ? { ...step, progress } : step
              )
            );

            console.log(`分析進度: ${progress.toFixed(1)}% (${progressData.completedFiles + progressData.failedFiles}/${progressData.totalFiles}) - ${progressData.currentFile}`);

            // === 根據分析狀態執行相應動作 ===
            if (progressData.status === 'Completed') {
              // 狀態：分析完成 - 取得最終的 AI 分析結果
              try {
                // 注意：使用 'analysis-results' 端點而不是 'analysis'
                // 因為 'analysis' 端點可能會重新觸發分析流程
                const aiAnalysisData = await fetchApi(`ProjectAnalysis/analysis-results/${fileId}`);
                // 將 JavaScript 物件轉換為格式化的 JSON 字串（縮排 2 空格）
                // 這樣在後續的顯示組件中可以直接使用
                setAnalysisResult(JSON.stringify(aiAnalysisData, null, 2));
              } catch (resultError) {
                console.error('取得最終分析結果時發生錯誤:', resultError);
              }
              
              analysisCompleted = true;  // 設定完成標記，跳出輪詢迴圈
              console.log('AI 分析完成！');
              break;  // 明確跳出迴圈
            } else if (progressData.status === 'Failed') {
              // 狀態：分析失敗 - 顯示錯誤訊息並停止輪詢
              console.error('分析失敗:', progressData.errorMessage);
              setCurrentAnalyzingFile(`分析失敗: ${progressData.errorMessage}`);
              break;  // 跳出迴圈，不再繼續輪詢
            } else if (progressData.status === 'NotStarted' && pollCount > 5) {
              // 狀態：未開始 - 如果輪詢多次後仍未開始，嘗試重新觸發
              // 這是一個容錯機制，處理後端可能沒有正確啟動分析的情況
              console.log("偵測到分析未開始，嘗試重新觸發...");
              try {
                await fetchApi(`ProjectAnalysis/start-analysis/${fileId}`, { method: 'POST' });
              } catch (error) {
                console.error('重新觸發分析時發生錯誤:', error);
              }
            }
            // 狀態：進行中（InProgress）- 繼續輪詢即可，不需特別處理
          } catch (error) {
            // 捕捉輪詢過程中的任何錯誤（網路問題、API 錯誤等）
            console.error('查詢進度時發生錯誤:', error);
            // 注意：這裡不會 break，會繼續輪詢，因為錯誤可能是暫時性的
          }
          
          pollCount++;  // 增加輪詢計數
          
          // 如果分析尚未完成，等待 3 秒後進行下一次輪詢
          // 使用 Promise + setTimeout 實現非阻塞的延遲
          if (!analysisCompleted) {
            await new Promise(resolve => setTimeout(resolve, 3000));
          }
        }

      } catch (error: any) {
        console.error('Failed to fetch project structure:', error);
        
        // 檢查是否為 404 錯誤（專案不存在）
        if (error?.status === 404 || error?.message?.includes('404')) {
          setAnalysisError('找不到專案資料，請確認 fileId 是否正確。專案可能已被刪除或從未存在。');
        } else {
          setAnalysisError('分析過程發生錯誤，請稍後重試或重新整理頁面。');
        }
        setCurrentAnalyzingFile('分析失敗');
      }
    };

    const runAnalysis = async () => {
      const steps: AnalysisStep[] = [
        { id: 'structure', name: '分析專案結構', status: 'pending', progress: 0 },
      ];
      setAnalysisSteps(steps);

      // 開始分析
      setAnalysisSteps((prev) => 
        prev.map((step) => 
          step.id === 'structure' ? { ...step, status: 'running' } : step
        )
      );

      // 執行專案結構分析（包含檔案逐一分析）
      if (steps[0].id === 'structure') {
        await fetchProjectStructure();
      }

      // 分析完成
      setCurrentAnalyzingFile(null);
      setAnalysisSteps((prev) =>
        prev.map((step) => 
          step.id === 'structure' ? { ...step, status: 'completed', progress: 100 } : step
        )
      );

      setIsComplete(true);
    };

    runAnalysis()
  }, [fileId])

  // ==================== 計算總體進度 ====================
  const overallProgress = analysisSteps.reduce((sum, step) => sum + step.progress, 0) / analysisSteps.length

  /**
   * 遞迴計算專案中所有資料夾的數量
   * 
   * @param nodes - 檔案節點陣列
   * @returns 資料夾總數
   */
  function countDirectories(nodes: FileNode[]): number {
    if (!Array.isArray(nodes)) return 0;  // 防護檢查
    
    let count = 0;
    for (const node of nodes) {
      if (node.type === 'directory') {
        count += 1;  // 計算當前資料夾
        // 遞迴計算子資料夾
        if (node.children && node.children.length > 0) {
          count += countDirectories(node.children);
        }
      }
    }
    return count;
  }

  /**
   * 遞迴計算專案中所有檔案的數量
   * 
   * @param nodes - 檔案節點陣列
   * @returns 檔案總數
   */
  function countFiles(nodes: FileNode[]): number {
    if (!Array.isArray(nodes)) return 0;  // 防護檢查
    
    let count = 0;
    for (const node of nodes) {
      if (node.type === 'file') {
        count += 1;  // 計算當前檔案
      } else if (node.type === 'directory' && node.children && node.children.length > 0) {
        // 遞迴計算子目錄中的檔案
        count += countFiles(node.children);
      }
    }
    return count;
  }

  /**
   * 收集專案中所有檔案的完整路徑
   * 用於計算總檔案數和分析進度追蹤
   * 
   * @param nodes - 檔案節點陣列
   * @param basePath - 基礎路徑（用於遞迴構建完整路徑）
   * @returns 所有檔案路徑的陣列
   */
  const collectAllFiles = (nodes: FileNode[], basePath = ''): string[] => {
    let files: string[] = [];
    
    for (const node of nodes) {
      // 構建完整路徑
      const fullPath = basePath ? `${basePath}/${node.name}` : node.name;
      
      if (node.type === 'file') {
        files.push(fullPath);  // 收集檔案路徑
      } else if (node.type === 'directory' && node.children) {
        // 遞迴收集子目錄中的檔案
        files = files.concat(collectAllFiles(node.children, fullPath));
      }
    }
    return files;
  };

  // ==================== 組件 JSX 渲染 ====================
  // 極簡設計：移除藍色區塊，百分比整合到內容區
  return (
    <div className="min-h-screen bg-gray-50">
      <TopNavigation />

      <main className="pt-12 pb-16">
        <div className="max-w-5xl mx-auto px-4 sm:px-6 lg:px-8">
          
          {/* 頁面標題 */}
          <div className="mb-6">
            <h1 className="text-3xl font-bold text-gray-900">專案分析</h1>
          </div>

          {/* ==================== 主卡片 ==================== */}
          <Card className="border-0 shadow-xl rounded-2xl">
            <CardContent className="p-8 space-y-6">
              
              {/* ==================== 錯誤提示 ==================== */}
              {analysisError && (
                <Alert className="border-red-200 bg-red-50">
                  <AlertDescription className="text-red-800">
                    <div className="flex items-start justify-between">
                      <div className="flex-1">
                        <p className="font-semibold mb-2">分析錯誤</p>
                        <p>{analysisError}</p>
                      </div>
                      <div className="flex space-x-2 ml-4">
                        <Link href="/">
                          <Button variant="outline" size="sm" className="border-red-300">
                            返回首頁
                          </Button>
                        </Link>
                        <Button 
                          variant="outline" 
                          size="sm"
                          onClick={() => {
                            setAnalysisError(null)
                            window.location.reload()
                          }}
                          className="border-red-300"
                        >
                          重試
                        </Button>
                      </div>
                    </div>
                  </AlertDescription>
                </Alert>
              )}
              
              {/* ==================== 分析進度區（進行中才顯示）==================== */}
              {!isComplete && !analysisError && (
                <div className="space-y-4">
                  <div className="flex items-center justify-between">
                    <div className="flex items-center space-x-4">
                      <h3 className="text-xl font-bold text-gray-900">分析進度</h3>
                      <Badge className="bg-blue-100 text-blue-700 px-3 py-1">
                        {analyzedFiles} / {totalFiles} 檔案
                      </Badge>
                    </div>
                    
                    {/* 圓形進度指示器 */}
                    <div className="relative w-16 h-16 flex-shrink-0">
                      <svg className="w-16 h-16 transform -rotate-90">
                        <circle
                          cx="32"
                          cy="32"
                          r="28"
                          stroke="#e5e7eb"
                          strokeWidth="5"
                          fill="none"
                        />
                        <circle
                          cx="32"
                          cy="32"
                          r="28"
                          stroke="#3b82f6"
                          strokeWidth="5"
                          fill="none"
                          strokeDasharray={`${2 * Math.PI * 28}`}
                          strokeDashoffset={`${2 * Math.PI * 28 * (1 - overallProgress / 100)}`}
                          strokeLinecap="round"
                          className="transition-all duration-500"
                        />
                      </svg>
                      <div className="absolute inset-0 flex items-center justify-center">
                        <span className="text-sm font-bold text-blue-600">{Math.round(overallProgress)}%</span>
                      </div>
                    </div>
                  </div>
                  
                  {/* 當前分析檔案 */}
                  {currentAnalyzingFile && (
                    <div className="bg-blue-50 border border-blue-200 rounded-xl p-4">
                      <div className="flex items-start space-x-3">
                        <div className="w-10 h-10 bg-blue-500 rounded-lg flex items-center justify-center flex-shrink-0 animate-pulse">
                          <BarChart3 className="w-5 h-5 text-white" />
                        </div>
                        <div className="flex-1 min-w-0">
                          <p className="text-sm font-medium text-blue-900 mb-1">正在分析</p>
                          <p className="text-xs text-blue-700 break-all font-mono">
                            {formatDisplayPath(currentAnalyzingFile)}
                          </p>
                        </div>
                      </div>
                      
                      {/* 進度條 */}
                      <div className="mt-4">
                        <Progress 
                          value={analysisSteps[0]?.progress || 0} 
                          className="h-2 bg-blue-100" 
                        />
                        <div className="flex justify-between items-center mt-2 text-xs text-blue-600">
                          <span>AI 深度分析中...</span>
                          <span className="font-semibold">{Math.round(analysisSteps[0]?.progress || 0)}%</span>
                        </div>
                      </div>
                    </div>
                  )}
                  
                  {/* 快速統計 - 統一灰藍色系 */}
                  <div className="grid grid-cols-3 gap-4 pt-2">
                    <div className="bg-white border-2 border-blue-200 rounded-xl p-4 text-center">
                      <div className="text-2xl font-bold text-blue-600">{Math.round(overallProgress)}%</div>
                      <div className="text-xs text-gray-600 mt-1">總進度</div>
                    </div>
                    <div className="bg-white border-2 border-gray-200 rounded-xl p-4 text-center">
                      <div className="text-2xl font-bold text-gray-900">{totalFiles}</div>
                      <div className="text-xs text-gray-600 mt-1">總檔案</div>
                    </div>
                    <div className="bg-white border-2 border-gray-200 rounded-xl p-4 text-center">
                      <div className="text-2xl font-bold text-gray-900">{analyzedFiles}</div>
                      <div className="text-xs text-gray-600 mt-1">已分析</div>
                    </div>
                  </div>
                </div>
              )}

              {/* ==================== 分析完成區 ==================== */}
              {isComplete && (
                <div className="space-y-6">
                  {/* 成功提示 - 百分比整合在內 */}
                  <div className="bg-green-50 border-2 border-green-300 rounded-xl p-6">
                    <div className="flex items-center justify-between">
                      <div className="flex items-center space-x-4">
                        <div className="w-12 h-12 bg-green-500 rounded-full flex items-center justify-center flex-shrink-0">
                          <CheckCircle className="w-6 h-6 text-white" />
                        </div>
                        <div className="flex-1">
                          <h3 className="text-lg font-bold text-gray-900">分析完成！</h3>
                          <p className="text-sm text-gray-700 mt-1">
                            專案結構已成功分析，共處理 <span className="font-semibold">{totalFiles}</span> 個檔案
                          </p>
                        </div>
                      </div>
                      
                      {/* 圓形進度指示器 - 顯示 100% */}
                      <div className="relative w-20 h-20 flex-shrink-0">
                        <svg className="w-20 h-20 transform -rotate-90">
                          <circle
                            cx="40"
                            cy="40"
                            r="34"
                            stroke="#e5e7eb"
                            strokeWidth="6"
                            fill="none"
                          />
                          <circle
                            cx="40"
                            cy="40"
                            r="34"
                            stroke="#22c55e"
                            strokeWidth="6"
                            fill="none"
                            strokeDasharray={`${2 * Math.PI * 34}`}
                            strokeDashoffset="0"
                            strokeLinecap="round"
                          />
                        </svg>
                        <div className="absolute inset-0 flex items-center justify-center">
                          <span className="text-xl font-bold text-green-600">100%</span>
                        </div>
                      </div>
                    </div>
                  </div>

                  {/* 專案結構統計 */}
                  <div>
                    <h3 className="text-lg font-bold text-gray-900 mb-4">專案結構</h3>
                    <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
                      
                      {/* 左側：統計資訊 - 統一灰色調 */}
                      <div className="space-y-3">
                        <div className="bg-white border-2 border-blue-200 rounded-xl p-5">
                          <div className="flex items-center justify-between">
                            <span className="text-sm font-medium text-gray-700">總資料夾數</span>
                            <span className="text-3xl font-bold text-blue-600">{countDirectories(projectTree)}</span>
                          </div>
                        </div>
                        
                        <div className="bg-white border-2 border-gray-300 rounded-xl p-5">
                          <div className="flex items-center justify-between">
                            <span className="text-sm font-medium text-gray-700">總檔案數</span>
                            <span className="text-3xl font-bold text-gray-900">{countFiles(projectTree)}</span>
                          </div>
                        </div>
                      </div>
                      
                      {/* 右側：目錄樹 */}
                      <div>
                        <div className="bg-gray-50 border border-gray-300 rounded-xl p-4 max-h-64 overflow-y-auto">
                          <div className="text-sm font-mono text-gray-700">
                            <ProjectStructureTree tree={projectTree} />
                          </div>
                        </div>
                      </div>
                    </div>
                  </div>

                  {/* 下一步按鈕 - 純綠色 */}
                  <div className="pt-6 border-t border-gray-200">
                    {fileId ? (
                      <Link href={`/documentation?fileId=${fileId}`}>
                        <Button 
                          size="lg" 
                          className="w-full bg-green-600 hover:bg-green-700 text-white py-6 text-lg shadow-lg hover:shadow-xl transition-all"
                        >
                          <FileText className="w-5 h-5 mr-2" />
                          下一步：產生文件
                          <ArrowRight className="w-5 h-5 ml-2" />
                        </Button>
                      </Link>
                    ) : (
                      <Button 
                        size="lg" 
                        disabled
                        className="w-full py-6 text-lg"
                      >
                        <FileText className="w-5 h-5 mr-2" />
                        請先選擇專案
                        <ArrowRight className="w-5 h-5 ml-2" />
                      </Button>
                    )}
                  </div>
                </div>
              )}
            </CardContent>
          </Card>
        </div>
      </main>
    </div>
  )
}

/**
 * AnalysisPageWrapper - 分析頁面包裝組件
 * 
 * 這個組件負責：
 * 1. 從 URL 查詢參數中提取 fileId 和 model
 * 2. 將參數傳遞給實際的內容組件
 * 
 * 使用包裝器模式的原因：
 * - Next.js 的 useSearchParams 必須在 Suspense 邊界內使用
 * - 將參數提取邏輯與主要內容邏輯分離，提升程式碼可維護性
 */
function AnalysisPageWrapper() {
  // 從 URL 查詢參數中提取必要資訊
  const searchParams = useSearchParams()
  const fileId = searchParams.get('fileId')           // 檔案識別碼
  const selectedModel = searchParams.get('model') || 'gptoss'  // AI 模型選擇，預設為 gptoss
  
  // 將參數傳遞給實際的內容組件
  return <AnalysisPageContent fileId={fileId} selectedModel={selectedModel} />
}

/**
 * AnalysisPage - 分析頁面主要導出組件
 * 
 * 這是頁面的預設導出組件，Next.js 會自動將其作為路由端點
 * 
 * 使用 Suspense 包裝的原因：
 * 1. useSearchParams 是一個可能導致組件懸掛（suspend）的 Hook
 * 2. Suspense 提供載入狀態的 fallback UI
 * 3. 提升使用者體驗，避免白屏或閃爍
 */
export default function AnalysisPage() {
  return (
    <Suspense 
      fallback={
        // 載入中的 UI - 顯示旋轉動畫和提示文字
        <div className="flex items-center justify-center min-h-screen">
          <div className="text-center">
            {/* 旋轉動畫：使用 Tailwind 的 animate-spin 類別 */}
            <div className="animate-spin rounded-full h-12 w-12 border-b-2 border-primary mx-auto mb-4"></div>
            <p className="text-muted-foreground">載入中...</p>
          </div>
        </div>
      }
    >
      <AnalysisPageWrapper />
    </Suspense>
  )
}
