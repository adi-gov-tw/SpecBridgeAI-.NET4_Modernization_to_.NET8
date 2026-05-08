
// lib/api.ts
const getBaseUrl = () => {
  // 如果環境變數有設定且不是空字串，使用環境變數
  if (process.env.NEXT_PUBLIC_API_BASE_URL && process.env.NEXT_PUBLIC_API_BASE_URL.trim()) {
    const trimmed = process.env.NEXT_PUBLIC_API_BASE_URL.replace(/\/+$/, '');
    const result = trimmed.toLowerCase().endsWith('/api')
      ? trimmed
      : `${trimmed}/api`;
    console.log('[API] Using env variable:', result);
    return result;
  }
  
  // 瀏覽器環境
  if (typeof window !== 'undefined') {
    const origin = window.location.origin;
    console.log('[API] Window origin:', origin);
    
    // 🔧 修正：只有在開發模式下直接訪問 port 3000 時才使用 5098
    // 其他情況（包括透過 nginx 代理的 localhost:8001）都使用相對路徑
    const port = window.location.port;
    if ((origin.includes('localhost') || origin.includes('127.0.0.1')) && port === '3000') {
      // 本地開發模式：直接訪問前端 dev server
      console.log('[API] Detected localhost:3000 (dev mode), using 5098');
      return 'http://localhost:5098/api';
    }
    
    // 生產環境或透過 nginx 代理: 使用當前域名 + /api
    const result = origin + '/api';
    console.log('[API] Production/nginx mode, using:', result);
    return result;
  }
  
  // SSR fallback
  console.log('[API] SSR fallback');
  return 'http://localhost:5098/api';
};

type FetchApiOptions = RequestInit & { rawResponse?: boolean };

export const fetchApi = async <T = any>(path: string, options: FetchApiOptions = {}): Promise<T> => {
  const { rawResponse, ...fetchOptions } = options;
  const buildUrl = (rawPath: string) => {
    if (/^https?:\/\//i.test(rawPath)) {
      return rawPath;
    }

    let normalized = rawPath.trim();

    if (normalized.startsWith('/')) {
      normalized = normalized.slice(1);
    }

    if (normalized.toLowerCase().startsWith('api/')) {
      normalized = normalized.slice(4);
    }

    const base = getBaseUrl().replace(/\/+$/, '');
    return normalized ? `${base}/${normalized}` : base;
  };

  const url = buildUrl(path);

  const response = await fetch(url, fetchOptions);

  if (!response.ok) {
    // You can add more robust error handling here
    const error = new Error(`An error occurred while fetching the data: ${response.statusText}`);
    console.error(error);
    throw error;
  }

  if (rawResponse) {
    return response as T;
  }

  return response.json() as Promise<T>;
};
