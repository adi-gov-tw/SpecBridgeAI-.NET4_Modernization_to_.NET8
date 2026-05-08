import * as signalR from "@microsoft/signalr";
import { useEffect, useRef } from "react";
import { toast } from "sonner"; // 使用 toast 提示使用者
import { fetchApi } from "./api";

// export type JobStatus = "Pending" | "Processing" | "Completed" | "Failed";
 enum JobStatus
 {
     Pending = "Pending",
     Processing = "Processing",
     Completed = "Completed",
     Failed = "Failed"
 }
interface ReportJobStatus {
  jobId: string;
  status: JobStatus;
  downloadUrl?: string;
  progress?: number;
  currentSection?: string;
}

export interface ProgressInfo {
  progress: number;
  currentSection: string;
  totalSections: number;
  completedSections: number;
}

export class ReportStatusClient {
  private connection: signalR.HubConnection;
  private jobId: string = "";
  private intervalId?: NodeJS.Timeout;
  private onCompleted: (downloadUrl: string | undefined) => void;
  private onStatusUpdate?: (status: JobStatus) => void;
  private onProgressUpdate?: (progressInfo: ProgressInfo) => void;

  constructor(
    hubUrl: string, 
    onCompleted: (downloadUrl: string | undefined) => void, 
    onStatusUpdate?: (status: JobStatus) => void,
    onProgressUpdate?: (progressInfo: ProgressInfo) => void
  ) {
    this.onCompleted = onCompleted;
    this.onStatusUpdate = onStatusUpdate;
    this.onProgressUpdate = onProgressUpdate;
    this.connection = new signalR.HubConnectionBuilder()
      .withUrl(hubUrl)
      .withAutomaticReconnect()
      .build();
  }

  public async start(jobId: string): Promise<void> {
    this.jobId = jobId;
    await this.connection.start();
    console.log("SignalR connected");
    await this.connection.invoke("JoinGroup", this.jobId);

    toast.info("已接收報告任務，系統正在背景分析中…");

    this.connection.on("ReportReady", (data: { jobId: string, downloadUrl: string }) => {
      if (data.jobId === this.jobId) {
        console.log("Report is ready!");
        toast.success("報告產出完成！即將開始下載。");
        this.cleanup();
        this.onCompleted(data.downloadUrl);
      }
    });

    // 新增進度更新監聽
    this.connection.on("ProgressUpdate", (data: { jobId: string, progress: number, currentSection: string, totalSections: number, completedSections: number }) => {
      if (data.jobId === this.jobId) {
        console.log("Progress update:", data);
        this.onProgressUpdate?.({
          progress: data.progress,
          currentSection: data.currentSection,
          totalSections: data.totalSections,
          completedSections: data.completedSections
        });
      }
    });

    // 啟動輪詢，每分鐘詢問一次狀態
    this.intervalId = setInterval(() => this.pollStatus(), 60000);
    this.pollStatus(); // 立即先查一次
  }

  private async pollStatus() {
    try {
      const json: ReportJobStatus = await fetchApi(`Document/job-status/${this.jobId}`);
      console.log("Polled status:", json.status);

      this.onStatusUpdate?.(json.status);

      // 如果有進度信息，也通知進度更新
      if (json.progress !== undefined && json.currentSection) {
        this.onProgressUpdate?.({
          progress: json.progress,
          currentSection: json.currentSection,
          totalSections: 8, // 預設章節數，可以從後端獲取
          completedSections: Math.floor(json.progress / 12.5) // 假設 8 個章節，每個約 12.5%
        });
      }

      if (json.status === JobStatus.Completed) {
        toast.success("報告分析完成，自動下載中…");
        this.cleanup();
        console.log("Report download URL:", json.downloadUrl);
        this.onCompleted(json.downloadUrl);
      } else if (json.status === JobStatus.Failed) {
        toast.error("報告產生失敗，請稍後重試。");
        this.cleanup();
        console.error("Report generation failed");
      } else {
        const progressText = json.progress ? ` (${json.progress.toFixed(0)}%)` : "";
        const sectionText = json.currentSection ? ` - ${json.currentSection}` : "";
        toast(`報告處理中：${json.status}${progressText}${sectionText}`);
      }
    } catch (err) {
      console.error("Error polling report status", err);
      toast.error("無法取得報告狀態，請確認網路或重新整理。");
    }
  }

  public stop(): void {
    this.cleanup();
  }

  private cleanup(): void {
    if (this.intervalId) {
      clearInterval(this.intervalId);
      this.intervalId = undefined;
    }
    this.connection.stop();
  }
}


