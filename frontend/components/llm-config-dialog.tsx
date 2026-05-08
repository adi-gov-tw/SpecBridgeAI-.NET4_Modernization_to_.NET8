"use client"

import React, { useState, useEffect } from "react"
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from "@/components/ui/dialog"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select"
import { Settings, Loader2, CheckCircle, AlertCircle } from "lucide-react"
import { Alert, AlertDescription } from "@/components/ui/alert"
import { fetchApi } from "@/lib/api"

interface LlmConfig {
  provider: string
  apiKey?: string
  modelId?: string
  baseUrl?: string
  modelProvider?: string
  maxTokens: number
  temperature: number
}

interface LlmConfigDialogProps {
  trigger?: React.ReactNode
}

export function LlmConfigDialog({ trigger }: LlmConfigDialogProps) {
  const [open, setOpen] = useState(false)
  const [loading, setLoading] = useState(false)
  const [testing, setTesting] = useState(false)
  const [providers, setProviders] = useState<string[]>([])
  const [currentProvider, setCurrentProvider] = useState<string>("")
  const [originalApiKey, setOriginalApiKey] = useState<string>("") // 追蹤原始 API Key（遮罩版本）
  const [config, setConfig] = useState<LlmConfig>({
    provider: "GptOss",
    apiKey: "",
    modelId: "gpt-oss-120b",
    baseUrl: "",
    modelProvider: "OSS",
    maxTokens: 130000,
    temperature: 0.0
  })
  const [message, setMessage] = useState<{ type: "success" | "error", text: string } | null>(null)

  // 載入當前配置
  useEffect(() => {
    if (open) {
      loadConfig()
      loadProviders()
    }
  }, [open])

  const loadConfig = async () => {
    try {
      setLoading(true)
      const data = await fetchApi('LlmConfig')
      
      if (data.success && data.config) {
        // 保存原始的遮罩 API Key
        setOriginalApiKey(data.config.apiKey || "")
        
        // 使用後端配置的實際 provider 和設定值
        const configToSet = {
          provider: data.config.provider || "GptOss",
          apiKey: "", // 始終清空，讓用戶輸入新的或使用 placeholder 提示
          modelId: data.config.modelId || "",
          baseUrl: data.config.baseUrl || "",
          modelProvider: data.config.modelProvider || "",
          maxTokens: data.config.maxTokens || 16384,
          temperature: data.config.temperature ?? 0.0
        }
        setConfig(configToSet)
      }
    } catch (error) {
      console.error("載入配置失敗:", error)
      setMessage({ type: "error", text: "載入配置失敗" })
    } finally {
      setLoading(false)
    }
  }

  // 檢查是否為遮罩的 API Key
  const isMaskedApiKey = (apiKey?: string) => {
    if (!apiKey) return true
    if (apiKey === "****") return true
    if (apiKey.includes("...") || apiKey.includes("***")) return true
    if (apiKey.length <= 8) return true
    return false
  }

  const hasValidApiKey = () => {
    // 檢查是否有有效的 API Key（用戶輸入的新 key 或原始配置中有 key）
    return (config.apiKey && config.apiKey.length > 10) || (originalApiKey && !isMaskedApiKey(originalApiKey))
  }

  const loadProviders = async () => {
    try {
      const data = await fetchApi('LlmConfig/providers')
      
      if (data.providers) {
        setProviders(data.providers)
        setCurrentProvider(data.currentProvider)
      }
    } catch (error) {
      console.error("載入提供商列表失敗:", error)
    }
  }

  const handleSave = async () => {
    try {
      setLoading(true)
      setMessage(null)

      const data = await fetchApi('LlmConfig', {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
        },
        body: JSON.stringify(config),
      })

      if (data.success) {
        setMessage({ type: "success", text: "配置保存成功" })
        setTimeout(() => {
          setOpen(false)
          setMessage(null)
        }, 500)
      } else {
        setMessage({ type: "error", text: data.message || "保存失敗" })
      }
    } catch (error) {
      console.error("保存配置失敗:", error)
      setMessage({ type: "error", text: "保存配置失敗,請稍後再試" })
    } finally {
      setLoading(false)
    }
  }

  const handleTest = async () => {
    try {
      setTesting(true)
      setMessage(null)

      const data = await fetchApi('LlmConfig/test', {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
        },
        body: JSON.stringify(config),
      })

      if (data.success) {
        setMessage({ type: "success", text: `連接測試成功!` })
      } else {
        setMessage({ type: "error", text: data.message || "連接測試失敗" })
      }
    } catch (error) {
      console.error("測試連接失敗:", error)
      setMessage({ type: "error", text: "測試連接失敗,請檢查網絡" })
    } finally {
      setTesting(false)
    }
  }

  const handleProviderChange = (provider: string) => {
    setConfig(prev => ({ ...prev, provider }))
    
    // 根據提供商設置默認值
    switch (provider) {
      case "OpenAI":
        setConfig(prev => ({
          ...prev,
          modelId: prev.modelId || "gpt-4o",
          maxTokens: 16384,
          baseUrl: prev.baseUrl || ""
        }))
        break
      case "HuggingFace":
        setConfig(prev => ({
          ...prev,
          modelId: prev.modelId || "",
          maxTokens: 3000,
          baseUrl: prev.baseUrl || ""
        }))
        break
      case "GptOss":
        setConfig(prev => ({
          ...prev,
          modelId: prev.modelId || "local-120b",
          maxTokens: 130000,
          baseUrl: prev.baseUrl || ""
        }))
        break
      case "Custom":
        // Custom 提供商 - 使用者需要自行填入 3 個參數
        setConfig(prev => ({
          ...prev,
          modelId: "",  // 需要使用者輸入
          maxTokens: 32000,
          baseUrl: ""   // 需要使用者輸入
        }))
        break
    }
  }

  return (
    <Dialog open={open} onOpenChange={setOpen}>
      <DialogTrigger asChild>
        {trigger || (
          <Button variant="outline" size="sm" className="gap-2">
            <Settings className="h-4 w-4" />
            LLM 設定
          </Button>
        )}
      </DialogTrigger>
      <DialogContent className="sm:max-w-[600px] max-h-[90vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle>LLM 模型設定</DialogTitle>
          <DialogDescription>
            配置您要使用的 LLM 模型和 API 設定。變更會立即生效。
          </DialogDescription>
        </DialogHeader>

        {loading && !testing ? (
          <div className="flex items-center justify-center py-8">
            <Loader2 className="h-8 w-8 animate-spin text-primary" />
          </div>
        ) : (
          <div className="grid gap-4 py-4">
            {/* 提供商選擇 */}
            <div className="grid gap-2">
              <Label htmlFor="provider">LLM 提供商</Label>
              <Select value={config.provider} onValueChange={handleProviderChange}>
                <SelectTrigger id="provider">
                  <SelectValue placeholder="選擇提供商" />
                </SelectTrigger>
                <SelectContent>
                  {providers
                    .filter(provider => provider !== "HuggingFace") // 隱藏 HuggingFace 選項
                    .map(provider => (
                    <SelectItem key={provider} value={provider}>
                      {provider === "Custom" ? "🔧 自訂 API" : provider}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
              {config.provider === "Custom" && (
                <div className="text-sm text-blue-600 space-y-1">
                  <p>💡 自訂 API 支援任何 OpenAI 相容格式的 LLM 服務</p>
                </div>
              )}
            </div>

            {/* 模型名稱 */}
            <div className="grid gap-2">
              <Label htmlFor="modelId">
                模型名稱 {config.provider === "Custom" && <span className="text-red-500">*</span>}
              </Label>
              <Input
                id="modelId"
                placeholder={config.provider === "Custom" 
                  ? "例如: meta-llama3.3-70b-inst-32k" 
                  : "gpt-oss-120b"}
                value={config.modelId}
                onChange={(e) => setConfig(prev => ({ ...prev, modelId: e.target.value }))}
                className={config.provider === "Custom" && !config.modelId ? "border-red-500" : ""}
              />
              <p className="text-sm text-muted-foreground">
                {config.provider === "Custom" 
                  ? "📍 輸入 API 服務提供的模型名稱（必填）"
                  : "例如: gpt-oss-120b (不需要 ./ 前綴)"}
              </p>
            </div>

            {/* API Key */}
            <div className="grid gap-2">
              <Label htmlFor="apiKey">API Key</Label>
              <Input
                id="apiKey"
                type="password"
                placeholder={
                  originalApiKey && isMaskedApiKey(originalApiKey)
                    ? `已設定 (${originalApiKey}) - 留空以保留原設定`
                    : "您的密鑰"
                }
                value={config.apiKey}
                onChange={(e) => setConfig(prev => ({ ...prev, apiKey: e.target.value }))}
              />
              <p className="text-sm text-muted-foreground">
                {originalApiKey && !config.apiKey ? (
                  <span className="text-blue-600">💡 已有配置的 API Key，留空將保留原設定。輸入新的 Key 可覆蓋。</span>
                ) : config.provider === "Custom" ? (
                  "API 服務提供商提供的密鑰"
                ) : (
                  "Local LLM 的 API Key"
                )}
              </p>
            </div>

            {/* Base URL */}
            <div className="grid gap-2">
              <Label htmlFor="baseUrl">
                Base URL {config.provider === "Custom" && <span className="text-red-500">*</span>}
              </Label>
              <Input
                id="baseUrl"
                placeholder={config.provider === "Custom" 
                  ? "https://api.example.com/v1/chat/completions"
                  : "http://伺服器IP:埠號/v1"}
                value={config.baseUrl}
                onChange={(e) => setConfig(prev => ({ ...prev, baseUrl: e.target.value }))}
                className={config.provider === "Custom" && !config.baseUrl ? "border-red-500" : !config.baseUrl ? "border-blue-500" : ""}
              />
              <p className="text-sm text-blue-600">
                {config.provider === "Custom" 
                  ? "📍 完整的 API 端點 URL。"
                  : "📍 Local LLM 格式: http://伺服器IP:埠號/v1"}
              </p>
            </div>

            {/* Model Provider - 暫時隱藏 */}
            {/* {config.provider === "GptOss" && (
              <div className="grid gap-2">
                <Label htmlFor="modelProvider">
                  模型提供者 <span className="text-blue-600">(必填)</span>
                </Label>
                <Input
                  id="modelProvider"
                  placeholder="例如: OSS, OpenAI, TWSC 等"
                  value={config.modelProvider || ""}
                  onChange={(e) => setConfig(prev => ({ ...prev, modelProvider: e.target.value }))}
                  className={config.provider === "GptOss" && !config.modelProvider ? "border-blue-500" : ""}
                />
                <p className="text-sm text-blue-600">
                  🔧 指定 GPT-OSS 使用的底層模型提供者 (例如: OSS、OpenAI、TWSC)
                </p>
              </div>
            )} */}

            {/* Max Tokens */}
            <div className="grid gap-2">
              <Label htmlFor="maxTokens">最大 Token 數量</Label>
              <Input
                id="maxTokens"
                type="number"
                min="100"
                max="200000"
                value={config.maxTokens}
                onChange={(e) => setConfig(prev => ({ ...prev, maxTokens: parseInt(e.target.value) || 16384 }))}
              />
            </div>

            {/* Temperature */}
            <div className="grid gap-2">
              <Label htmlFor="temperature">Temperature (0-2)</Label>
              <Input
                id="temperature"
                type="number"
                min="0"
                max="2"
                step="0.1"
                value={config.temperature}
                onChange={(e) => setConfig(prev => ({ ...prev, temperature: parseFloat(e.target.value) || 0.0 }))}
              />
              <p className="text-sm text-muted-foreground">
                0 = 最保守, 2 = 最創意
              </p>
            </div>

            {/* 訊息提示 */}
            {message && (
              <Alert variant={message.type === "success" ? "default" : "destructive"}>
                {message.type === "success" ? (
                  <CheckCircle className="h-4 w-4" />
                ) : (
                  <AlertCircle className="h-4 w-4" />
                )}
                <AlertDescription>{message.text}</AlertDescription>
              </Alert>
            )}
          </div>
        )}

        <DialogFooter>
          <Button variant="outline" onClick={() => setOpen(false)} disabled={loading || testing}>
            取消
          </Button>
          <Button variant="secondary" onClick={handleTest} disabled={loading || testing}>
            {testing ? (
              <>
                <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                測試中...
              </>
            ) : (
              "測試連接"
            )}
          </Button>
          <Button onClick={handleSave} disabled={loading || testing}>
            {loading && !testing ? (
              <>
                <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                保存中...
              </>
            ) : (
              "保存設定"
            )}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
