"use client"

import { createContext, useContext, ReactNode } from 'react'

/**
 * 🔐 CSP Nonce Context
 * 
 * 用於在客戶端組件中傳遞 CSP nonce
 * 確保所有動態生成的 <style> 標籤都帶有正確的 nonce
 */
const NonceContext = createContext<string | undefined>(undefined)

export function NonceProvider({ 
  nonce, 
  children 
}: { 
  nonce: string | undefined
  children: ReactNode 
}) {
  return (
    <NonceContext.Provider value={nonce}>
      {children}
    </NonceContext.Provider>
  )
}

/**
 * 🔐 Hook: 獲取 CSP Nonce
 * 
 * 用於需要動態生成 <style> 標籤的組件
 */
export function useNonce(): string | undefined {
  return useContext(NonceContext)
}
