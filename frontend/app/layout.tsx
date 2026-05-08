import type React from "react"
import type { Metadata } from "next"
import { Inter } from "next/font/google"
import { headers } from "next/headers"
import Script from "next/script"
import { NonceProvider } from "@/components/nonce-provider"
import "./globals.css"

const inter = Inter({ subsets: ["latin"] })

export const metadata: Metadata = {
  title: "AI智慧轉碼",
  description: "透過智能分析和自動化文件產生，將您的 .NET Framework 應用程式現代化至 .NET 8。",
  generator: 'v0.dev'
}

/**
 * 🔐 Root Layout with CSP Nonce Support
 * 
 * 從 middleware 獲取 nonce 並傳遞給所有需要的腳本和樣式
 * 確保只有帶正確 nonce 的腳本/樣式才能執行
 * 資安修正：完全移除 unsafe-inline
 */
export default async function RootLayout({
  children,
}: {
  children: React.ReactNode
}) {
  // 🔐 從中間件獲取 nonce
  const headersList = await headers()
  const nonce = headersList.get('x-nonce') ?? undefined

  return (
    <html lang="zh-TW">
      <head>
        {/* 🔐 如果有第三方腳本需要載入，使用 nonce 屬性 */}
        {/* 範例：<Script src="https://example.com/script.js" nonce={nonce} /> */}
      </head>
      <body className={inter.className} data-nonce={nonce}>
        {/* 🔐 NonceProvider: 讓客戶端組件可以獲取 nonce */}
        <NonceProvider nonce={nonce}>
          {children}
        </NonceProvider>
      </body>
    </html>
  )
}
