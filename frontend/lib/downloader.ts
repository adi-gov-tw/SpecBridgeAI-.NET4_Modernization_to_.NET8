import { fetchApi } from "./api";

export interface DownloadOptions {
  filename?: string;
  onProgress?: (progress: number) => void;
  onError?: (error: string) => void;
  onSuccess?: () => void;
}

export class PDFDownloader {
  private static instance: PDFDownloader;

  public static getInstance(): PDFDownloader {
    if (!PDFDownloader.instance) {
      PDFDownloader.instance = new PDFDownloader();
    }
    return PDFDownloader.instance;
  }

  public async downloadFromURL(url: string, options: DownloadOptions = {}): Promise<void> {
    const {
      filename = 'document.pdf',
      onProgress,
      onError,
      onSuccess
    } = options;

    try {
      onProgress?.(0);
      const controller = new AbortController();
      const timeoutId = setTimeout(() => controller.abort(), 300000); // 300秒超時
      
      console.log(`[PDFDownloader] Fetching: ${url}`);
      const response = await fetch(url, { signal: controller.signal });
      clearTimeout(timeoutId);
      
      if (!response.ok) {
        // 嘗試取得錯誤訊息
        let errorDetail = '';
        try {
          const text = await response.text();
          errorDetail = text.length < 500 ? text : text.substring(0, 500);
        } catch {}
        console.error(`[PDFDownloader] HTTP error! status: ${response.status}, detail: ${errorDetail}`);
        throw new Error(`HTTP error! status: ${response.status}${errorDetail ? `: ${errorDetail}` : ''}`);
      }

      const contentType = response.headers.get('content-type');
      console.log(`[PDFDownloader] Content-Type: ${contentType}`);
      
      if (!contentType || !contentType.includes('application/pdf')) {
        // 如果不是 PDF，嘗試讀取回應內容以了解錯誤
        let bodyText = '';
        try {
          bodyText = await response.text();
        } catch {}
        console.error(`[PDFDownloader] Not a PDF response. Body: ${bodyText.substring(0, 500)}`);
        throw new Error(`The URL does not point to a PDF file. Content-Type: ${contentType || 'unknown'}`);
      }

      const total = parseInt(response.headers.get('content-length') || '0', 10);
      const reader = response.body?.getReader();
      
      if (!reader) {
        throw new Error('Unable to read response body');
      }

      const chunks: Uint8Array[] = [];
      let received = 0;

      while (true) {
        const { done, value } = await reader.read();
        
        if (done) break;
        
        chunks.push(value);
        received += value.length;
        
        if (total > 0) {
          onProgress?.(Math.round((received / total) * 100));
        }
      }

      console.log(`[PDFDownloader] Downloaded ${received} bytes`);
      const blob = new Blob(chunks as BlobPart[], { type: 'application/pdf' });
      this.downloadBlob(blob, filename);
      
      onSuccess?.();
    } catch (error) {
      const errorMessage = error instanceof Error ? error.message : 'Unknown error occurred';
      console.error(`[PDFDownloader] Error: ${errorMessage}`);
      onError?.(errorMessage);
    }
  }

  public downloadBlob(blob: Blob, filename: string): void {
    const url = window.URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = filename;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    window.URL.revokeObjectURL(url);
  }
}