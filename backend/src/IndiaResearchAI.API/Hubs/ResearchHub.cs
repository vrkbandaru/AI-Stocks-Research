using IndiaResearchAI.Core.DTOs;
using Microsoft.AspNetCore.SignalR;

namespace IndiaResearchAI.API.Hubs
{
    public class ResearchHub : Hub
    {
        public async Task JoinRunGroup(string runId) =>
            await Groups.AddToGroupAsync(Context.ConnectionId, $"run:{runId}");

        public async Task LeaveRunGroup(string runId) =>
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"run:{runId}");
    }

    public static class ResearchHubExtensions
    {
        public static async Task SendPipelineUpdate(
            this IHubContext<ResearchHub> hub, string runId, PipelineStatusDto status) =>
            await hub.Clients.Group($"run:{runId}").SendAsync("PipelineUpdate", status);

        public static async Task SendReportComplete(
            this IHubContext<ResearchHub> hub, string runId, StockReportDto report) =>
            await hub.Clients.Group($"run:{runId}").SendAsync("ReportComplete", report);
    }
}
