using Microsoft.AspNetCore.SignalR;

namespace CodeUpdateAIBackEnd.Hubs
{
    public class ReportHub : Hub
    {
        public async Task JoinGroup(string jobId)
        {
            if (string.IsNullOrEmpty(jobId))
            {
                return;
            }
            await Groups.AddToGroupAsync(Context.ConnectionId, jobId);
        }

        public async Task LeaveGroup(string jobId)
        {
            if (string.IsNullOrEmpty(jobId))
            {
                return;
            }
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, jobId);
        }

        public async Task SendStatusUpdate(string jobId, string status, string? resultFilePath = null, string? errorMessage = null)
        {
            if (string.IsNullOrEmpty(jobId))
            {
                return;
            }
            await Clients.Group(jobId).SendAsync("ReceiveStatusUpdate", jobId, status, resultFilePath, errorMessage);
        }

        public async Task SendProgressUpdate(string jobId, double progress, string currentSection, int totalSections, int completedSections)
        {
            if (string.IsNullOrEmpty(jobId))
            {
                return;
            }
            await Clients.Group(jobId).SendAsync("ProgressUpdate", new
            {
                jobId,
                progress,
                currentSection,
                totalSections,
                completedSections
            });
        }
    }
}
