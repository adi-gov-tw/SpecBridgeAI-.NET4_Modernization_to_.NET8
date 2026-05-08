/**
 * 導航參數管理 Hook
 * 用於在側邊欄導航時保持當前的 fileId 和 model 參數
 */
import { useSearchParams } from 'next/navigation'
import { useMemo } from 'react'

export function useNavigationParams() {
  const searchParams = useSearchParams()
  
  const navigationParams = useMemo(() => {
    const fileIdRaw = searchParams.get('fileId')
    const modelRaw = searchParams.get('model')
    
    // 過濾掉 null 和 "null" 字符串
    const fileId = fileIdRaw && fileIdRaw !== 'null' ? fileIdRaw : null
    const model = modelRaw && modelRaw !== 'null' ? modelRaw : null
    
    // 只要有 fileId 就算有參數（model 是可選的）
    const hasParams = Boolean(fileId)
    
    // 構建查詢字符串
    let queryString = ''
    if (fileId) {
      const params = new URLSearchParams()
      params.set('fileId', fileId)
      if (model) {
        params.set('model', model)
      }
      queryString = `?${params.toString()}`
    }
    
    return {
      fileId,
      model,
      hasParams,
      queryString
    }
  }, [searchParams])
  
  /**
   * 生成帶參數的導航路徑
   */
  const getNavigationPath = (basePath: string) => {
    if (navigationParams.hasParams) {
      return `${basePath}${navigationParams.queryString}`
    }
    return basePath
  }
  
  return {
    ...navigationParams,
    getNavigationPath
  }
}
