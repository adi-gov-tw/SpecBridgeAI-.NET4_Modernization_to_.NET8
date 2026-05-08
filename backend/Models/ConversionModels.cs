using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Http;
using CodeUpdateAIBackEnd.Services.StageOutputs;

namespace CodeUpdateAIBackEnd.Models
{
    /// <summary>
    /// Describes the payload the user uploads to start a conversion run.
    /// </summary>
    public class ConversionUploadRequest
    {
        public const string DefaultProjectName = "ConvertedProject";

        public string? ConversionId { get; set; }
        public List<IFormFile> SourceFiles { get; set; } = new();
        public IFormFile? SaDocument { get; set; }
        public IFormFile? IntermediateJson { get; set; }
        public string? TaskPlanJson { get; set; } // 🆕 前端確認的 TaskPlan JSON 字串
        public string TargetFramework { get; set; } = "net8.0";
        public string OutputFormat { get; set; } = "Razor Pages";
        public bool IncludeTests { get; set; } = true;
        public bool PreserveComments { get; set; } = true;
        public bool ModernizeCode { get; set; } = true;
        public string ConversionMethod { get; set; } = "standard"; // Alternate value: "functional"
        public string? LlmOption { get; set; }
        public string? CustomInstructions { get; set; }
        public string? TempDirectory { get; set; }
        public string? OutputDirectory { get; set; }
        public string ProjectName { get; set; } = DefaultProjectName;
        
        /// <summary>
        /// 🔄 基礎專案目錄 - 用於迭代修正時使用上一次轉換的結果
        /// </summary>
        public string? BaseProjectDirectory { get; set; }
    }

    /// <summary>
    /// Tracks progress for a conversion pipeline execution.
    /// </summary>
    public class ConversionProgress
    {
        public string Status { get; set; } = "idle"; // idle, analyzing, converting, completed, failed
        public int Progress { get; set; }
        public string CurrentStep { get; set; } = string.Empty;
        public string? Error { get; set; }
        public DateTime StartTime { get; set; } = DateTime.UtcNow;
        public DateTime? EndTime { get; set; }
        public List<string> ProcessedFiles { get; set; } = new();
        public List<string> ResultFiles { get; set; } = new();
    }

    /// <summary>
    /// Represents the outcome of a conversion stage, including the generated files.
    /// </summary>
    public class ConversionResult
    {
        public byte[] FileData { get; set; } = Array.Empty<byte>();
        public string FileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = "application/zip";
        public bool Success { get; set; } = true;
        public string ConversionId { get; set; } = string.Empty;
        public string? Error { get; set; }
        public List<string> ProcessedFiles { get; set; } = new();
        public List<string> ResultFiles { get; set; } = new();
        public string ProjectName { get; set; } = string.Empty;
        public string OutputDirectory { get; set; } = string.Empty;
        
        /// <summary>
        /// Service DI registrations extracted from LLM response (from ```service-registration block)
        /// Each string is in format: "AddScoped&lt;IXxxService, XxxService&gt;()"
        /// </summary>
        public List<string> ServiceRegistrations { get; set; } = new();

        /// <summary>
        /// 迭代報告 - 包含資安掃描、功能驗證、建置錯誤的整合報告
        /// </summary>
        public IterationReport? IterationReport { get; set; }
        
        /// <summary>
        /// 任務規劃 - 包含功能模組清單，供迭代時功能驗證使用
        /// </summary>
        public TaskPlan? TaskPlan { get; set; }
    }

    /// <summary>
    /// Holds details about an individual file before and after conversion.
    /// </summary>
    public class ConvertedFile
    {
        public string OriginalPath { get; set; } = string.Empty;
        public string ConvertedPath { get; set; } = string.Empty;
        public string OriginalContent { get; set; } = string.Empty;
        public string ConvertedContent { get; set; } = string.Empty;
        public string Language { get; set; } = string.Empty;
        public bool IsConverted { get; set; }
        public string? Error { get; set; }
        public FileAnalysisResult? FileInfo { get; set; }
        
        /// <summary>
        /// Indicates whether Razor syntax was automatically fixed for this file.
        /// </summary>
        public bool SyntaxWasAutoFixed { get; set; }
        
        /// <summary>
        /// Details about syntax fixes that were applied to this file.
        /// </summary>
        public List<string> SyntaxFixDetails { get; set; } = new();
    }

    /// <summary>
    /// Aggregates all data required to process a conversion request.
    /// </summary>
    public class ConversionJob
    {
        public string Id { get; set; } = string.Empty;
        public string WorkingDirectory { get; set; } = string.Empty;
        public ConversionProgress Progress { get; set; } = new();
        public List<ConvertedFile> ConvertedFiles { get; set; } = new();
        public List<ConvertedFile>? OriginalFiles { get; set; } = new();
        public string? TargetFramework { get; set; } = "net8.0";
        public string? SaDocumentContent { get; set; }
        public string? SaDocumentPath { get; set; }
        public string? IntermediateJsonContent { get; set; }
        public string? IntermediateAnalysisPath { get; set; }
        public string? SystemArchitectureAnalysis { get; set; }
        public Dictionary<string, string> AuxiliaryFiles { get; set; } = new();
        public ConversionUploadRequest Settings { get; set; } = new();
        
        /// <summary>
        /// 從原始專案中提取的專案名稱，用於保持命名空間一致性
        /// </summary>
        public string ExtractedProjectName { get; set; } = ConversionUploadRequest.DefaultProjectName;
        
        /// <summary>
        /// Huggingface API Key - 從分析階段延續使用
        /// </summary>
        public string? HuggingfaceApiKey { get; set; }
        
        /// <summary>
        /// Huggingface Model ID - 從分析階段延續使用
        /// </summary>
        public string? HuggingfaceModel { get; set; }
        
        /// <summary>
        /// List of files that had Razor syntax automatically fixed.
        /// </summary>
        public List<string> AutoFixedFiles { get; set; } = new();
        
        /// <summary>
        /// Dictionary mapping file paths to their Razor syntax warnings.
        /// </summary>
        public Dictionary<string, List<string>> RazorSyntaxWarnings { get; set; } = new();
    }

    /// <summary>
    /// Represents a later iteration request for additional changes or fixes.
    /// </summary>
    public class ConversionIterateRequest
    {
        /// <summary>
        /// 原始轉換 ID - 用於找到要迭代修正的轉換結果
        /// </summary>
        public string? OriginalConversionId { get; set; }
        
        public string UserMessage { get; set; } = string.Empty;
        public string? PreviousErrors { get; set; }
        public string? BuildOutput { get; set; }
        public string? AdditionalRequirements { get; set; }
        public List<string>? SpecificFiles { get; set; }
        public string? ConversationHistory { get; set; }
        
        /// <summary>
        /// 🆕 當前迭代次數（1-based）
        /// 用於決定資安問題過濾策略
        /// </summary>
        public int IterationNumber { get; set; } = 1;
    }

    /// <summary>
    /// High-level summary of compiler or runtime errors discovered during validation.
    /// </summary>
    public class ErrorAnalysisResult
    {
        public bool HasSyntaxErrors { get; set; }
        public bool HasAssemblyErrors { get; set; }
        public bool HasNamespaceErrors { get; set; }
        public bool HasTypeErrors { get; set; }
        public bool IsProgramFile { get; set; }
        public int SyntaxErrorCount { get; set; }
        public int AssemblyErrorCount { get; set; }
        public int NamespaceErrorCount { get; set; }
        public int TypeErrorCount { get; set; }
        public string Summary { get; set; } = string.Empty;
        public string PrimaryErrorType { get; set; } = string.Empty;
        public List<string> SpecificErrors { get; set; } = new();
        public List<string> SuggestedFixes { get; set; } = new();
        public List<string> CompilationErrors { get; set; } = new();
        public List<string> RuntimeErrors { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
    }

    /// <summary>
    /// Detailed roll-up of errors discovered during a build.
    /// </summary>
    public class ComprehensiveErrorAnalysis
    {
        public List<string> AllErrors { get; set; } = new();
        public Dictionary<string, List<string>> ErrorsByCategory { get; set; } = new();
        public Dictionary<string, List<string>> ErrorsByFile { get; set; } = new();
        public List<string> DependencyErrors { get; set; } = new();
        public List<string> NamespaceErrors { get; set; } = new();
        public List<string> RazorErrors { get; set; } = new();
        public List<string> XMLErrors { get; set; } = new();
        public int TotalErrorCount { get; set; }
        public string ErrorSummary { get; set; } = string.Empty;
    }

    /// <summary>
    /// Captures a remediation plan for the issues identified in <see cref="ComprehensiveErrorAnalysis"/>.
    /// </summary>
    public class ComprehensiveFixStrategy
    {
        public string OverallStrategy { get; set; } = string.Empty;
        public List<FixAction> FixActions { get; set; } = new();
        public int Priority { get; set; }
        public string Reasoning { get; set; } = string.Empty;
    }

    /// <summary>
    /// Represents a single remediation step proposed by the system.
    /// </summary>
    public class FixAction
    {
        public string ActionType { get; set; } = string.Empty; // CreateFile, ModifyFile, DeleteFile, AddPackage
        public string TargetFile { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int Priority { get; set; }
    }

    /// <summary>
    /// Records the outcome after applying a set of fixes.
    /// </summary>
    public class ErrorFixResult
    {
        public bool HasFixedAnyError { get; set; }
        public int FixedErrorCount { get; set; }
        public List<string> FixedErrors { get; set; } = new();
        public List<string> RemainingErrors { get; set; } = new();
        public string Summary { get; set; } = string.Empty;
    }

    /// <summary>
    /// Request payload for conversational follow-up iterations.
    /// </summary>
    public class ConversationIterationRequest
    {
        /// <summary>
        /// 原始轉換 ID - 用於找到要迭代修正的轉換結果
        /// </summary>
        public string? OriginalConversionId { get; set; }
        
        /// <summary>
        /// 當前迭代 ID - 用於儲存迭代結果
        /// </summary>
        public string? IterationId { get; set; }
        
        /// <summary>
        /// 當前迭代次數（1-based）
        /// </summary>
        public int IterationNumber { get; set; } = 1;
        
        public string UserMessage { get; set; } = string.Empty;
        public string ModificationInstructions { get; set; } = string.Empty;
        public string? PreviousErrors { get; set; }
        public string? BuildOutput { get; set; }
        public List<string>? SpecificFiles { get; set; }
        public string? ConversationHistory { get; set; }
    }

    /// <summary>
    /// Defines the folder and file layout recommended for a generated project.
    /// </summary>
    public class FileStructurePlan
    {
        public string ProjectName { get; set; } = ConversionUploadRequest.DefaultProjectName;
        public string RootDirectory { get; set; } = string.Empty;
        public string ProjectType { get; set; } = "Web Application";
        public string TargetFramework { get; set; } = "net8.0";
        public string OutputType { get; set; } = "Web Application";
        public string SpecialInstructions { get; set; } = string.Empty;
        public List<PlannedDirectory> Directories { get; set; } = new();
        public List<DirectoryPlan> DirectoryPlans { get; set; } = new();
        public List<PlannedFile> Files { get; set; } = new();
        public List<PackageReference> PackageReferences { get; set; } = new();
        public string CsprojContent { get; set; } = string.Empty;
        public Dictionary<string, string> AdditionalFiles { get; set; } = new();
    }

    /// <summary>
    /// High-level description of a directory that should exist in the output.
    /// </summary>
    public class DirectoryPlan
    {
        public string Name { get; set; } = string.Empty;
        public string Purpose { get; set; } = string.Empty;
        public List<string> Files { get; set; } = new();
    }

    /// <summary>
    /// Describes a directory path and the subdirectories it should contain.
    /// </summary>
    public class PlannedDirectory
    {
        public string Path { get; set; } = string.Empty;
        public string Purpose { get; set; } = string.Empty;
        public List<string> SubDirectories { get; set; } = new();
    }

    /// <summary>
    /// Describes a file to be created or migrated into the project structure.
    /// </summary>
    public class PlannedFile
    {
        public string SourcePath { get; set; } = string.Empty;
        public string OriginalPath { get; set; } = string.Empty;
        public string TargetPath { get; set; } = string.Empty;
        public string FileType { get; set; } = string.Empty;
        public string ConversionPlan { get; set; } = string.Empty;
        public int Priority { get; set; }
        public List<string> Dependencies { get; set; } = new();
    }

    /// <summary>
    /// Represents a package dependency the generated project should include.
    /// </summary>
    public class PackageReference
    {
        public string Id { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string? Description { get; set; }
    }

    /// <summary>
    /// Groups redesigned functionality into thematic areas for incremental builds.
    /// </summary>
    public class FunctionalRedesignPlan
    {
        public string RedesignApproach { get; set; } = "functional";
        public string ProjectName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string TargetFramework { get; set; } = "net8.0";
        public string ProjectType { get; set; } = "AspNetCore";
        public List<FunctionalArea> FunctionalAreas { get; set; } = new();
        public List<RedesignedFile> Files { get; set; } = new();
        public List<string> Dependencies { get; set; } = new();
        public string ArchitectureNotes { get; set; } = string.Empty;
    }

    /// <summary>
    /// Describes a logical area of functionality within the application.
    /// </summary>
    public class FunctionalArea
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public List<string> OriginalFiles { get; set; } = new();
        public string NewImplementation { get; set; } = string.Empty;
    }

    /// <summary>
    /// Captures the redesigned version of a specific file.
    /// </summary>
    public class RedesignedFile
    {
        public string FilePath { get; set; } = string.Empty;
        public string FileType { get; set; } = string.Empty;
        public string Purpose { get; set; } = string.Empty;
        public List<string> OriginalSources { get; set; } = new();
        public string FunctionalRequirements { get; set; } = string.Empty;
    }

    /// <summary>
    /// Instruction for updating an existing project file (e.g., .csproj).
    /// </summary>
    public class ModifyProjectFileAction
    {
        public string ActionType { get; set; } = "ModifyProjectFile";
        public string ProjectFile { get; set; } = string.Empty;
        public string ModificationType { get; set; } = string.Empty; // AddPackage, UpdateVersion, AddProperty
        public string Content { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    /// <summary>
    /// Instruction for creating a new file.
    /// </summary>
    public class AddFileAction
    {
        public string ActionType { get; set; } = "AddFile";
        public string FileName { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string FileType { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    /// <summary>
    /// Instruction for running a shell command as part of the workflow.
    /// </summary>
    public class RunCommandAction
    {
        public string ActionType { get; set; } = "RunCommand";
        public string Command { get; set; } = string.Empty;
        public string WorkingDirectory { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int TimeoutSeconds { get; set; } = 30;
    }

    /// <summary>
    /// Instruction for backing up a file before modifying it.
    /// </summary>
    public class BackupFileAction
    {
        public string ActionType { get; set; } = "BackupFile";
        public string FileName { get; set; } = string.Empty;
        public string BackupLocation { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    /// <summary>
    /// Request to validate the generated project by building it.
    /// </summary>
    public class ValidateBuildAction
    {
        public string ActionType { get; set; } = "ValidateBuild";
        public string ProjectPath { get; set; } = string.Empty;
        public bool FullRebuild { get; set; }
        public string Description { get; set; } = string.Empty;
    }

    /// <summary>
    /// Instruction to inspect and fix issues within a specific source file.
    /// </summary>
    public class InspectAndFixCodeAction
    {
        public string ActionType { get; set; } = "InspectAndFixCode";
        public string FileName { get; set; } = string.Empty;
        public string FixType { get; set; } = string.Empty; // Syntax, Reference, Namespace
        public List<string> IssuesFound { get; set; } = new();
        public string Description { get; set; } = string.Empty;
    }

    /// <summary>
    /// Functional module metadata used by incremental builders and analyzers.
    /// </summary>
    public class FunctionalModule
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public List<string> RequiredFiles { get; set; } = new();
        public Dictionary<string, object> Properties { get; set; } = new();
        public int Priority { get; set; } = 1;
        public FunctionalModuleType Type { get; set; } = FunctionalModuleType.Other;
        public List<string> Files { get; set; } = new();
        public List<string> Dependencies { get; set; } = new();
        public double Complexity { get; set; } = 0.5; // 0 (trivial) to 1 (very complex)
        public bool IsCore { get; set; }
        public int ExecutionOrder { get; set; }
        public string FunctionalRequirements { get; set; } = string.Empty;
    }

    /// <summary>
    /// Classifies functional modules so planners can order them appropriately.
    /// </summary>
    public enum FunctionalModuleType
    {
        Configuration,
        Model,
        Database,
        Service,
        Controller,
        View,
        Authentication,
        API,
        Logging,
        Validation,
        Other
    }
}

