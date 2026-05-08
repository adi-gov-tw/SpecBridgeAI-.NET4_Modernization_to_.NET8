import { useState, useEffect } from 'react'

/**
 * Hook 用於處理時間顯示的 hydration 問題
 * 確保在客戶端渲染時才顯示時間，避免 SSR/CSR 不一致
 */
export function useClientTime(timestamp: Date) {
  const [isClient, setIsClient] = useState(false)
  
  useEffect(() => {
    setIsClient(true)
  }, [])
  
  // 在客戶端渲染之前返回空字串，避免 hydration mismatch
  if (!isClient) {
    return ''
  }
  
  // 客戶端渲染時返回格式化的時間
  return timestamp.toLocaleTimeString('zh-TW', {
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
    hour12: true
  })
}

/**
 * 格式化時間字串，確保一致性
 */
export function formatTimeString(timestamp: Date): string {
  return timestamp.toLocaleTimeString('zh-TW', {
    hour: '2-digit',
    minute: '2-digit', 
    second: '2-digit',
    hour12: true
  })
}
