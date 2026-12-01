namespace PaperFlow.Web.Notifications;

public interface IPaperImportNotifier
{
    Task ImportedAsync(string userId, int count, CancellationToken cancellationToken = default);
}

