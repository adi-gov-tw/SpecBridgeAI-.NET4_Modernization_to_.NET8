CodeUpdateAI – Development Notes

Overview
- Backend: ASP.NET Core (`backend`)
- Frontend: Next.js (`frontend`)
- LLM providers: GptOss and OpenAI (switchable)

Local Output and Paths
- All backend outputs (uploads, manifests, PDFs, zips) write to `backend/var`.
- Configuration key: `FileStorageSettings.BasePath = "var"` in appsettings.
- The folder is created automatically on startup.

Prompts
- Prompt files live in `backend/Prompts`.
- Configuration key: `PromptSettings.BasePath = "Prompts"`.

Environment Variables
- Frontend consumes `NEXT_PUBLIC_API_BASE_URL` to reach the backend (example: `http://localhost:5098`).
- Backend selects provider by `LLMProvider` (values: `GptOss` or `OpenAI`).
- Use `appsettings.Local.json` (gitignored) or environment variables for secrets like API keys.

Start Scripts
- `start-gptoss.bat`: sets `LLMProvider=GptOss` and launches backend.
- `start-openai.bat`: sets `ASPNETCORE_ENVIRONMENT=Development` and `LLMProvider=OpenAI` and launches backend.

Frontend
- From `frontend`, create `.env.local`:
  - `NEXT_PUBLIC_API_BASE_URL=http://localhost:5098`
- Then run: `npm install` and `npm run dev`.

⚠️ **重要：地端部署注意事項**
- 如果沒有使用 Docker + Nginx，**必須設定 `NEXT_PUBLIC_API_BASE_URL`** 指向後端 API 位址
- 例如：`NEXT_PUBLIC_API_BASE_URL=http://localhost:5098`（後端預設 port）
- 若未設定，SignalR 會嘗試連接到前端伺服器，導致 404 錯誤

Backend
- From `backend`, run `dotnet run`.
- Optional: set `LLMProvider` to switch LLM without changing files.

Docker (optional)
- `docker-compose.yml` includes defaults for `NEXT_PUBLIC_API_BASE_URL`.
- Override via `.env` if needed.

Notes
- Avoid committing `appsettings.Local.json` and any keys.
- Remaining `localhost:5098` in launch/HTTP files are for local tooling only.
 - Provider-specific files `appsettings.OpenAI.json` and `appsettings.GptOss.json` were removed. Use `LLMProvider` to switch providers.
