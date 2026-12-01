namespace PaperFlow.Web.Notifications
{
    using Microsoft.AspNetCore.SignalR;
    using PaperFlow.Web.Hubs;


public sealed class SignalRPaperImportNotifier : IPaperImportNotifier
{
    private readonly IHubContext<PaperImportHub> hub;
    private readonly ILogger<SignalRPaperImportNotifier> logger;

    public SignalRPaperImportNotifier(IHubContext<PaperImportHub> hub,
        ILogger<SignalRPaperImportNotifier> logger)
    {
        this.hub = hub;
        this.logger = logger;
    }

    public async Task ImportedAsync(string userId, int count, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || count <= 0) return;
        try
        {
            
            await hub.Clients.User(userId).SendCoreAsync(
                "PaperImported", new object[] { count }, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
         
            logger.LogWarning(ex, "Paper import notification failed");
        }
    }
}

}

