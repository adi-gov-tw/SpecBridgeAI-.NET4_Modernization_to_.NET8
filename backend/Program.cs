using CodeUpdateAIBackEnd.Hubs;
using CodeUpdateAIBackEnd.Interfaces.Service;
using CodeUpdateAIBackEnd.Models; // Added
using CodeUpdateAIBackEnd.Services;
using CodeUpdateAI.Services.TestValidation;
using CodeUpdateAI.Interfaces.Service;
using CodeUpdateAI.Services;
using Microsoft.AspNetCore.Http.Features; // Added
using WkHtmlToPdfDotNet;
using WkHtmlToPdfDotNet.Contracts;
using Serilog;
using Serilog.Events;

namespace CodeUpdateAIBackEnd
{
    public class Program
    {
        public static void Main(string[] args)
        {
            try
            {
                var builder = WebApplication.CreateBuilder(args);

            // Configure layered appsettings: base file, environment-specific overrides, and optional local overrides.
            builder.Configuration
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true)
                .AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true) // Allow developers to override locally.
                .AddEnvironmentVariables(); // Permit container/host overrides through environment variables.

            // Configure Serilog for file and console logging
            var logDirectory = Path.Combine(Directory.GetCurrentDirectory(), "logs");
            Directory.CreateDirectory(logDirectory);

            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                .MinimumLevel.Override("System", LogEventLevel.Warning)
                .Enrich.FromLogContext()
                // 🔐 添加敏感資訊遮罩 Enricher，自動過濾日誌中的 API Key、LLM 提示詞等敏感資訊
                .Enrich.With<CodeUpdateAIBackEnd.Services.SensitiveDataMaskingEnricher>()
                .WriteTo.Console()
                .WriteTo.File(
                    path: Path.Combine(logDirectory, "app-.log"),
                    rollingInterval: RollingInterval.Day,
                    outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss}] [{Level:u3}] {Message:lj}{NewLine}{Exception}",
                    retainedFileCountLimit: 30,
                    fileSizeLimitBytes: 10 * 1024 * 1024 // 10MB
                )
                .CreateLogger();

            builder.Host.UseSerilog();

            // Keep debug logging for development
            if (builder.Environment.IsDevelopment())
            {
                builder.Logging.AddDebug();
            }

            // Add services to the container.
            builder.Services.Configure<FileStorageSettings>(builder.Configuration.GetSection("FileStorageSettings"));
            
            // 🔒 Cookie 安全設定
            // 🔧 修復：根據環境動態設定 Cookie 策略
            // 生產環境使用 HTTPS 時才強制 Secure，避免 Session ID 每次請求都變化
            var isProduction = builder.Environment.IsProduction();
            builder.Services.Configure<CookiePolicyOptions>(options =>
            {
                // 只在確定使用 HTTPS 時才設為 Always，否則設為 SameAsRequest
                options.Secure = isProduction ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.SameAsRequest;
                options.HttpOnly = Microsoft.AspNetCore.CookiePolicy.HttpOnlyPolicy.Always;
                // 使用 Lax 允許同站導航時攜帶 Cookie
                options.MinimumSameSitePolicy = SameSiteMode.Lax;
            });
            
            // 🔒 添加 Session 支援（用於 FileId 安全綁定）
            builder.Services.AddDistributedMemoryCache();
            builder.Services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromHours(24);
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
                // 🔧 修復：使用 SameAsRequest 而非 Always，確保 HTTP 環境也能使用 Session
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                // 使用 Lax 確保同站請求能攜帶 Cookie
                options.Cookie.SameSite = SameSiteMode.Lax;
            });
            
            builder.Services.AddScoped<IProjectAnalysisService, ProjectAnalysisService>();
            builder.Services.AddScoped<IFileTreeInterface, FileTreeService>();
            builder.Services.AddSingleton<DependencyRiskService>();
            builder.Services.Configure<FormOptions>(options =>
            {
                options.MultipartBodyLengthLimit = 200 * 1024 * 1024; // 200MB
            });
            // Register both LLM clients to support dynamic switching.
            var analysisSettings = builder.Configuration.GetSection("AnalysisSettings");
            var timeout = analysisSettings.GetValue<int>("HttpClientTimeoutSeconds", 1200);

            Log.Information("⏱️ HttpClient 超時設定: {TimeoutSeconds} 秒 ({TimeoutMinutes:F1} 分鐘)", timeout, timeout / 60.0);

            builder.Services.AddLogging(logging =>
            {
                logging.AddConsole();
                logging.AddDebug();
            });

            // TokenizerService 需要先註冊，因為 HuggingFaceLLMClient 依賴它
            builder.Services.AddSingleton<ITokenizerService, HuggingFaceTokenizerService>();

            // ✅ LLM Clients - 使用正確的 HttpClient 工廠模式確保超時設定生效
            // 註冊 HttpClient 工廠 (只用於配置 HttpClient，不註冊服務本身)
            builder.Services.AddHttpClient("OpenAIHttpClient")
                .SetHandlerLifetime(TimeSpan.FromMinutes(8))
                .ConfigureHttpClient(c => 
                {
                    c.Timeout = TimeSpan.FromSeconds(timeout);
                    Log.Information("✅ OpenAI HttpClient 超時: {TimeoutSeconds} 秒", c.Timeout.TotalSeconds);
                });

            builder.Services.AddHttpClient("GptOssHttpClient")
                .SetHandlerLifetime(TimeSpan.FromMinutes(8))
                .ConfigureHttpClient(c => 
                {
                    c.Timeout = TimeSpan.FromSeconds(timeout);
                    Log.Information("✅ GptOss HttpClient 超時: {TimeoutSeconds} 秒", c.Timeout.TotalSeconds);
                });

            builder.Services.AddHttpClient("HuggingFaceHttpClient")
                .SetHandlerLifetime(TimeSpan.FromMinutes(8))
                .ConfigureHttpClient(c => 
                {
                    c.Timeout = TimeSpan.FromSeconds(timeout);
                    Log.Information("✅ HuggingFace HttpClient 超時: {TimeoutSeconds} 秒", c.Timeout.TotalSeconds);
                });

            // 註冊 LLM Clients 為 Singleton，使用工廠方法從 IHttpClientFactory 取得已配置的 HttpClient
            builder.Services.AddSingleton<OpenAILLMClient>(sp => 
            {
                var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();
                var httpClient = httpClientFactory.CreateClient("OpenAIHttpClient");
                return new OpenAILLMClient(
                    httpClient, 
                    sp.GetRequiredService<IConfiguration>(), 
                    sp.GetRequiredService<ILogger<OpenAILLMClient>>(),
                    sp.GetRequiredService<UrlWhitelistService>());
            });

            builder.Services.AddSingleton<GptOssLLMClient>(sp => 
            {
                var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();
                var httpClient = httpClientFactory.CreateClient("GptOssHttpClient");
                return new GptOssLLMClient(
                    httpClient, 
                    sp.GetRequiredService<ILogger<GptOssLLMClient>>(),
                    sp.GetRequiredService<IConfiguration>(), 
                    sp.GetRequiredService<UrlWhitelistService>());
            });

            builder.Services.AddSingleton<HuggingFaceLLMClient>(sp => 
            {
                var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();
                var httpClient = httpClientFactory.CreateClient("HuggingFaceHttpClient");
                return new HuggingFaceLLMClient(
                    httpClient, 
                    sp.GetRequiredService<IConfiguration>(), 
                    sp.GetRequiredService<ILogger<HuggingFaceLLMClient>>(),
                    sp.GetRequiredService<ITokenizerService>(),
                    sp.GetRequiredService<UrlWhitelistService>());
            });

            // Register an LLM client based on the configured default provider.
            var defaultLlmProvider = builder.Configuration["LLMProvider"] ?? "GptOss";
            if (defaultLlmProvider.Equals("OpenAI", StringComparison.OrdinalIgnoreCase))
            {
                builder.Services.AddSingleton<ILLMClient>(sp => sp.GetRequiredService<OpenAILLMClient>());
            }
            else if (defaultLlmProvider.Equals("HuggingFace", StringComparison.OrdinalIgnoreCase))
            {
                builder.Services.AddSingleton<ILLMClient>(sp => sp.GetRequiredService<HuggingFaceLLMClient>());
            }
            else
            {
                builder.Services.AddSingleton<ILLMClient>(sp => sp.GetRequiredService<GptOssLLMClient>());
            }

            // Register supporting services required by the conversion pipeline.
            // (ITokenizerService 已在上方註冊，LLM Clients 依賴它)
            builder.Services.AddScoped<IOpenAiService, OpenAiService>();
            builder.Services.AddScoped<IModuleListService, ModuleListService>();
            builder.Services.AddScoped<IModuleListDocumentService, ModuleListDocumentService>();
            builder.Services.AddSingleton<UsingStatementAnalyzer>();
            //builder.Services.AddScoped<IChunkingService, ChunkingService>();
            
            // 🆕 LLM Prompt 規則服務
            builder.Services.AddSingleton<LLMPromptRulesService>();
            
            // 🆕 LLM 配置服務 (Singleton 以保持配置一致性)
            builder.Services.AddSingleton<ILlmConfigService, LlmConfigService>();

            builder.Services.AddScoped<IFileFilterService, FileFilterService>();
            builder.Services.AddScoped<IRoslynAnalysisService, RoslynAnalysisService>();
            builder.Services.AddScoped<ICshtmlAnalysisService, CshtmlAnalysisService>();
            builder.Services.AddScoped<ISystemArchitectureService, SystemArchitectureService>();
            builder.Services.AddSingleton(typeof(IConverter), new SynchronizedConverter(new PdfTools()));
            builder.Services.AddSingleton<IReportJobService, ReportJobService>();
            builder.Services.AddScoped<ISaDocumentService, SaDocumentService>();
            builder.Services.AddScoped<ISystemDesignDocumentService, SystemDesignDocumentService>();
            builder.Services.AddScoped<ISystemFunctionListService, SystemFunctionListService>();
            builder.Services.AddScoped<CodeUpdateAIBackEnd.Interfaces.Service.IProjectUploadService, CodeUpdateAIBackEnd.Services.ProjectUploadService>();
            builder.Services.AddScoped<CodeUpdateAIBackEnd.Interfaces.Service.IProjectScannerService, CodeUpdateAIBackEnd.Services.ProjectScannerService>();
            builder.Services.AddScoped<IManifestServiceInterface, CodeUpdateAIBackEnd.Services.ManifestService>();

            // Core code-conversion services.
            builder.Services.AddScoped<IFileAnalysisService, FileAnalysisService>();
            builder.Services.AddScoped<IErrorAnalysisService, ErrorAnalysisService>();
            builder.Services.AddScoped<IPromptGenerationService, PromptGenerationService>();
            builder.Services.AddScoped<IPromptBasedQualityService, PromptBasedQualityService>();
            builder.Services.AddScoped<IStrictCompilationValidationService, StrictCompilationValidationService>();
            builder.Services.AddScoped<ICodeConversionEngine, CodeConversionEngine>();
            builder.Services.AddScoped<IFilePackagingService, FilePackagingService>();
            builder.Services.AddScoped<ICompilationValidationService, CompilationValidationService>();
            
            // Cancellation token management for long-running conversions.
            builder.Services.AddSingleton<CancellationTokenManager>();
            builder.Services.AddScoped<ConversionCleanupService>();

            // Incremental conversion workflow using the enhanced LLM pipeline.
            builder.Services.AddScoped<Interfaces.Service.IMinimalProjectTemplateService, MinimalProjectTemplateService>();
            builder.Services.AddScoped<Interfaces.Service.IFunctionalRequirementAnalyzer, FunctionalRequirementAnalyzer>();
            builder.Services.AddScoped<Interfaces.Service.IIncrementalProjectBuilder, IncrementalProjectBuilderEnhanced>();
            builder.Services.AddScoped<Interfaces.Service.IEnhancedCompilationValidator, EnhancedCompilationValidator>();

            // Multi-stage AI agent pipeline.
            builder.Services.AddScoped<MultiStageConversionOrchestrator>();

            // 🔒 資安掃描與功能驗證服務
            builder.Services.AddScoped<CodeUpdateAIBackEnd.Services.Agents.SecurityAgent>();
            builder.Services.AddScoped<ISecurityScanService, SecurityScanService>();
            builder.Services.AddScoped<IFeatureValidationService, FeatureValidationService>();
            builder.Services.AddScoped<IIterationReportService, IterationReportService>();

            // Conversion orchestrators built on the incremental workflow.
            builder.Services.AddScoped<IIncrementalConversionOrchestrator, IncrementalConversionOrchestrator>();
            builder.Services.AddScoped<ICodeConversionOrchestrator>(provider => provider.GetRequiredService<IIncrementalConversionOrchestrator>());

            // Public-facing conversion service wrapper and provider switching.
            builder.Services.AddScoped<ICodeConversionService, CodeConversionServiceWrapper>();
            builder.Services.AddScoped<ILLMProviderService, LLMProviderService>();

            // Syntax validator used to auto-correct generated Razor files.
            builder.Services.AddScoped<UsingStatementAnalyzer>();
            builder.Services.AddScoped<NullSafetyConverter>();
            builder.Services.AddScoped<CodeSyntaxValidatorService>();

            // 🔐 安全性服務
            builder.Services.AddSingleton<DownloadTokenService>();
            builder.Services.AddSingleton<FileIdSecurityService>();
            builder.Services.AddSingleton<BrowserFingerprintService>(); // 🔐 瀏覽器指紋識別服務
            builder.Services.AddSingleton<UrlWhitelistService>();
            builder.Services.AddSingleton<PathSecurityService>(); // 🔐 路徑安全驗證服務（防止 Path Manipulation）
            builder.Services.AddSingleton<LogAccessControlService>(); // 🔐 系統日誌存取控制服務（RBAC）
            builder.Services.AddScoped<FileUploadSecurityService>();

            // Prompt loader caches and supplies chat templates for prompting services.
            builder.Services.AddScoped<PromptLoaderService>();

            // Test validation services.
            builder.Services.AddSingleton<IAIFixSuggestionService, AIFixSuggestionService>();
            builder.Services.AddSingleton<StaticAnalysisService>();
            builder.Services.AddScoped<ProjectPreparationService>();
            builder.Services.AddScoped<CompilationTestService>();
            builder.Services.AddSingleton<IFileStorageService, FileStorageService>();
            builder.Services.AddSingleton<ITestJobStore, TestJobStore>();
            builder.Services.AddScoped<IProjectTestService, ProjectTestService>();

            builder.Services.AddSignalR();

            builder.Services.AddControllers()
                .AddJsonOptions(options =>
                {
                    // 支援 camelCase 序列化/反序列化
                    options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
                    options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
                    // 🔧 支援 enum 的字串轉換（前端發送 "High" 可以正確轉換為 SeverityLevel.High）
                    options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
                });
            builder.Services.AddCors(options =>
            {
                options.AddPolicy("code-update-project", policy =>
                {
                    var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? new string[] { "http://localhost:3000" };
                    policy.WithOrigins(allowedOrigins)
                    // 🔒 只允許必要的 HTTP 方法
                    .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS")
                    // 🔒 允許 SignalR 必要的標頭
                    .WithHeaders("Content-Type", "Authorization", "X-Requested-With", "Accept", "x-signalr-user-agent")
                    .AllowCredentials()
                    // 🔒 暴露自定義標頭
                    .WithExposedHeaders("Content-Disposition");
                });
            });
            builder.WebHost.ConfigureKestrel(serverOptions =>
            {
                serverOptions.Limits.MaxRequestBodySize = 200 * 1024 * 1024; // 200MB
                
                // 🔐 禁用 Server 標頭
                serverOptions.AddServerHeader = false;
            }); // Added
            // Ensure storage base path exists
            try
            {
                var storageBase = builder.Configuration.GetSection("FileStorageSettings").GetValue<string>("BasePath");
                if (!string.IsNullOrWhiteSpace(storageBase))
                {
                    Directory.CreateDirectory(Path.GetFullPath(storageBase));
                }
            }
            catch { /* ignore */ }
            var app = builder.Build();

            // Configure the HTTP request pipeline.

            //app.UseHttpsRedirection();
            app.UseCors("code-update-project");

            // 🔒 添加安全響應標頭
            app.Use(async (context, next) =>
            {
                // 🔐 為每個請求生成唯一的 CSP nonce（符合弱掃建議：使用隨機數取代 unsafe-inline）
                var nonce = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
                context.Items["CspNonce"] = nonce;
                
                // 🔐 使用 OnStarting 回調確保在 response 開始前設定標頭
                context.Response.OnStarting(() =>
                {
                    // 防止 Clickjacking 攻擊
                    context.Response.Headers["X-Frame-Options"] = "DENY";
                    // 防止 MIME 類型嗅探
                    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
                    // 🔐 停用已棄用的 X-XSS-Protection 標頭（現代瀏覽器已不支援，且可能造成安全問題）
                    // 改用 Content-Security-Policy 提供更完整的 XSS 防護
                    context.Response.Headers["X-XSS-Protection"] = "0";
                    // 🔐 Referrer Policy - 使用 strict-origin-when-cross-origin（弱掃建議）
                    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                    // 🔐 移除伺服器版本資訊（弱掃修復）
                    context.Response.Headers.Remove("Server");
                    context.Response.Headers.Remove("X-Powered-By");
                    context.Response.Headers.Remove("X-AspNet-Version");
                    context.Response.Headers.Remove("X-AspNetMvc-Version");
                    
                    // 🔐 Content Security Policy（弱掃修復：使用 nonce 取代 unsafe-inline）
                    // 對於 API 端點，使用最嚴格的 CSP 政策
                    var contentType = context.Response.ContentType ?? "";
                    
                    if (contentType.Contains("text/html"))
                    {
                        // HTML 頁面：使用 nonce 允許特定的內聯腳本
                        // 🔐 弱掃修復：移除萬用字元（https:, wss:），改用具體的來源
                        context.Response.Headers["Content-Security-Policy"] = 
                            $"default-src 'self'; " +
                            $"base-uri 'self'; " +
                            $"object-src 'none'; " +
                            $"script-src 'self' 'nonce-{nonce}' 'strict-dynamic'; " +
                            $"style-src 'self' 'nonce-{nonce}'; " +
                            $"img-src 'self' data:; " +  // 移除 https: 萬用字元
                            $"font-src 'self' data:; " +
                            $"connect-src 'self'; " +  // 移除 wss: https: 萬用字元，WebSocket 會自動使用 'self'
                            $"form-action 'self'; " +
                            $"frame-ancestors 'none'; " +
                            $"upgrade-insecure-requests;";
                    }
                    else
                    {
                        // API 端點（JSON 等）：使用最嚴格的 CSP，完全禁止腳本執行
                        context.Response.Headers["Content-Security-Policy"] = 
                            "default-src 'none'; " +
                            "base-uri 'none'; " +
                            "object-src 'none'; " +
                            "script-src 'none'; " +
                            "style-src 'none'; " +
                            "img-src 'none'; " +
                            "font-src 'none'; " +
                            "connect-src 'none'; " +
                            "form-action 'none'; " +
                            "frame-ancestors 'none'; " +
                            "sandbox;";
                    }
                    
                    // 🔐 Permissions-Policy（限制瀏覽器功能）- 滲透測試建議
                    context.Response.Headers["Permissions-Policy"] = 
                        "geolocation=(), camera=(), microphone=(), payment=(), usb=(), sync-xhr=(), magnetometer=(), gyroscope=(), accelerometer=(), fullscreen=(self)";
                    
                    return Task.CompletedTask;
                });
                
                await next();
            });

            // 🔒 啟用 Cookie Policy 中間件
            app.UseCookiePolicy();

            // 🔒 啟用 Session 中間件（用於 FileId 安全綁定）
            app.UseSession();

            app.UseAuthorization();

            // Health check endpoint.
            app.MapGet("/health", () => Results.Ok(new {
                Status = "Healthy",
                Timestamp = DateTime.UtcNow,
                Version = "1.0.0"
            }));

            app.MapControllers();
            app.MapHub<ReportHub>("/reportHub");

            Log.Information("應用程式已啟動");
            app.Run();
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "應用程式啟動失敗");
                throw;
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }
    }
}
