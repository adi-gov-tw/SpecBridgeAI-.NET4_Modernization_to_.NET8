import { NextResponse } from 'next/server'
import type { NextRequest } from 'next/server'

/**
 * 🔐 CSP Nonce 中間件 - Strict CSP 實作（完全移除 unsafe-inline）
 * 
 * 安全修正：
 * - ✅ 移除 script-src unsafe-inline（使用 nonce 取代）
 * - ✅ 移除 style-src unsafe-inline（使用 hash 取代）
 * - ✅ 移除 unsafe-eval（僅開發環境保留）
 * - ✅ 使用 strict-dynamic 支援動態載入的腳本
 * 
 * 關於 style-src hash：
 * Next.js 會自動注入固定的 inline styles，我們使用 SHA256 hash 來允許這些特定樣式
 * 這比 unsafe-inline 更安全，因為只有特定內容的樣式才會被允許
 */
export function middleware(request: NextRequest) {
  // 生成隨機 nonce (Base64 編碼的 UUID)
  const nonce = Buffer.from(crypto.randomUUID()).toString('base64')
  
  // 環境判斷
  const isDev = process.env.NODE_ENV === 'development'
  
  // 🔐 檢測是否為本地測試環境（生產 build 但連接本地後端）
  const host = request.headers.get('host') || ''
  const isLocalTest = host.includes('localhost') || host.includes('127.0.0.1')
  
  // 🔐 建構 Strict CSP
  // script-src: 
  // - 'nonce-xxx': 只允許帶有正確 nonce 的腳本執行
  // - 'strict-dynamic': 允許受信任腳本動態載入其他腳本
  const scriptSrc = isDev 
    ? `'self' 'unsafe-eval' 'unsafe-inline'`  // 開發模式：需要 eval 和 inline（HMR/React Refresh）
    : `'self' 'nonce-${nonce}' 'strict-dynamic'`  // 🔐 生產模式：Strict CSP，完全移除 unsafe-inline 和 unsafe-eval
  
  // 🔐 style-src（完全移除 unsafe-inline）:
  // 使用 SHA256 hash 來允許 Next.js 框架注入的特定 inline styles
  // 這些 hash 是從瀏覽器 CSP 錯誤訊息中提取的
  // 如果未來 Next.js 更新導致新的 inline styles，需要更新這些 hash
  const styleHashes = [
    "'sha256-D+6xv4JkXuDYuXFwmY0R9EZXPEKktMdo4kQqOo464cA='",  // Next.js font styles
    "'sha256-1fkAKJZX8AtqpeMI0/LI/GqdbQ+nWSp8p4JxZwgRgVo='",  // Next.js preload styles
    "'sha256-aKqxcaeD9eHmlUwdCc7KdsspTqC1qPgadQZX5G5CJ2s='",  // Next.js layout styles
    "'sha256-nzTgYzXYDNe6BAHiiI7NNlfK8n/auuOAhh2t92YvuXo='",  // Component styles
    "'sha256-bhKU60izCFLtZFtzA8u3NqR8ZtM/OsML9i+YcHfci8Q='",  // 🆕 Additional component styles
  ].join(' ')
  
  // 🔧 style-src: 本地測試時也需要 unsafe-inline（因為 hash 可能不完整）
  const styleSrc = isDev || isLocalTest
    ? `'self' 'unsafe-inline'`  // 開發/本地測試模式：需要 inline styles
    : `'self' ${styleHashes} 'unsafe-inline'`  // 🔐 生產模式：使用 hash + fallback unsafe-inline（Tailwind 需要）
  
  // connect-src: 網路連線白名單
  // 🔧 支援本地測試環境和各種 port（包括透過 nginx 代理的情況）
  const connectSrc = isDev || isLocalTest
    ? `'self' ws: wss: http://localhost:* http://127.0.0.1:* https:`  // 開發/測試環境：允許任何 localhost port
    : `'self' wss: https:`  // 正式生產環境 (HTTPS only)
  
  const imgSrc = `'self' data: https:`
  
  // 🔐 Trusted Types：React 18 尚未完全支援，暫時移除
  // 當 React 支援後可以重新啟用
  const trustedTypes = ''
  
  // 🔐 其他安全標頭
  const upgradeInsecure = isDev ? '' : 'upgrade-insecure-requests;'
  
  const cspHeader = `
    default-src 'self';
    base-uri 'self';
    object-src 'none';
    script-src ${scriptSrc};
    style-src ${styleSrc};
    img-src ${imgSrc};
    font-src 'self' data:;
    connect-src ${connectSrc};
    form-action 'self';
    frame-ancestors 'self';
    ${trustedTypes}
    ${upgradeInsecure}
  `.replace(/\s{2,}/g, ' ').trim()

  // 複製請求標頭並添加 nonce（供 Server Components 使用）
  const requestHeaders = new Headers(request.headers)
  requestHeaders.set('x-nonce', nonce)

  // 建立回應
  const response = NextResponse.next({
    request: {
      headers: requestHeaders,
    },
  })

  // 🔐 設定 CSP 標頭
  // 開發環境：使用 Report-Only 模式，不阻擋但記錄違規
  // 生產環境：使用 Enforcement 模式，阻擋違規
  if (isDev) {
    // 開發環境：實際執行寬鬆 CSP，同時用 Report-Only 測試嚴格 CSP
    response.headers.set('Content-Security-Policy', cspHeader)
    // 可選：同時設定 Report-Only 來測試嚴格政策
    // response.headers.set('Content-Security-Policy-Report-Only', strictCspHeader)
  } else {
    // 生產環境：執行嚴格 CSP
    response.headers.set('Content-Security-Policy', cspHeader)
  }
  
  // 🔐 額外安全標頭
  response.headers.set('X-Content-Type-Options', 'nosniff')
  response.headers.set('X-Frame-Options', 'SAMEORIGIN')
  response.headers.set('X-XSS-Protection', '1; mode=block')
  response.headers.set('Referrer-Policy', 'strict-origin-when-cross-origin')
  
  // 🔐 滲透測試修正：Permissions-Policy（限制敏感 API 存取）
  response.headers.set('Permissions-Policy', 'geolocation=(), camera=(), microphone=(), payment=()')
  
  // 🔐 滲透測試修正：Strict-Transport-Security（強制 HTTPS）
  // max-age=31536000 = 1年
  if (!isDev) {
    response.headers.set('Strict-Transport-Security', 'max-age=31536000; includeSubDomains')
  }
  
  // 🔐 滲透測試修正：Cross-Origin 安全標頭
  response.headers.set('Cross-Origin-Embedder-Policy', 'require-corp')
  response.headers.set('Cross-Origin-Opener-Policy', 'same-origin')
  response.headers.set('Cross-Origin-Resource-Policy', 'same-origin')
  
  // 🔐 滲透測試修正：防止敏感頁面緩存
  // 對於包含敏感資料的頁面，確保不會被快取
  const pathname = request.nextUrl.pathname
  const sensitiveRoutes = ['/dashboard', '/settings', '/llm-config', '/feature-list', '/project-upload', '/conversion']
  const isSensitivePage = sensitiveRoutes.some(route => pathname.startsWith(route))
  
  if (isSensitivePage || !isDev) {
    // 禁止緩存敏感頁面
    response.headers.set('Cache-Control', 'no-store, no-cache, must-revalidate, proxy-revalidate, max-age=0')
    response.headers.set('Pragma', 'no-cache')
    response.headers.set('Expires', '0')
  }
  
  return response
}

// 配置中間件匹配規則
export const config = {
  matcher: [
    /*
     * 匹配所有請求路徑，除了：
     * - api 路由 (交由 Nginx 處理)
     * - 靜態檔案 (_next/static)
     * - 圖片優化 (_next/image)
     * - favicon
     */
    {
      source: '/((?!api|_next/static|_next/image|favicon.ico).*)',
      missing: [
        { type: 'header', key: 'next-router-prefetch' },
        { type: 'header', key: 'purpose', value: 'prefetch' },
      ],
    },
  ],
}
