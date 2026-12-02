namespace PaperFlow.Web.Tests.Notifications
{
    using Microsoft.AspNetCore.SignalR;
    using Microsoft.Extensions.Logging.Abstractions;
    using Moq;
    using NUnit.Framework;
    using PaperFlow.Web.Hubs;
    using PaperFlow.Web.Notifications;


[TestFixture]
public sealed class SignalRPaperImportNotifierTests
{
    private Mock<IHubContext<PaperImportHub>> hub = null!;
    private Mock<IHubClients> clients = null!;
    private Mock<IClientProxy> recipient = null!;
    private SignalRPaperImportNotifier notifier = null!;

    [SetUp]
    public void SetUp()
    {
        hub = new Mock<IHubContext<PaperImportHub>>(MockBehavior.Strict);
        clients = new Mock<IHubClients>(MockBehavior.Strict);
        recipient = new Mock<IClientProxy>(MockBehavior.Strict);
        hub.SetupGet(h => h.Clients).Returns(clients.Object);
        notifier = new SignalRPaperImportNotifier(hub.Object,
            NullLogger<SignalRPaperImportNotifier>.Instance);
    }

    [TestCase(null, 1)]
    [TestCase("", 1)]
    [TestCase("   ", 1)]
    [TestCase("alice", 0)]
    [TestCase("alice", -1)]
    public async Task ImportedAsync_InvalidUserOrCount_DoesNotSend(string? userId, int count)
    {
        await notifier.ImportedAsync(userId!, count);
        clients.Verify(c => c.User(It.IsAny<string>()), Times.Never);
        recipient.VerifyNoOtherCalls();
    }

    [TestCase(1)]
    [TestCase(4)]
    public async Task ImportedAsync_ValidImport_SendsOnlyToRequestedUser(int count)
    {
        clients.Setup(c => c.User("alice")).Returns(recipient.Object);
        recipient.Setup(c => c.SendCoreAsync("PaperImported",
                It.Is<object?[]>(args => args.Length == 1 && args[0] is int && (int)args[0]! == count),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await notifier.ImportedAsync("alice", count);

        clients.Verify(c => c.User("alice"), Times.Once);
        clients.Verify(c => c.User("bob"), Times.Never);
        recipient.VerifyAll();
    }

    [Test]
    public async Task ImportedAsync_PreservesCancellationToken()
    {
        using var cts = new CancellationTokenSource();
        clients.Setup(c => c.User("alice")).Returns(recipient.Object);
        recipient.Setup(c => c.SendCoreAsync("PaperImported",
                It.IsAny<object?[]>(), cts.Token)).Returns(Task.CompletedTask);

        await notifier.ImportedAsync("alice", 1, cts.Token);

        recipient.Verify(c => c.SendCoreAsync("PaperImported",
            It.IsAny<object?[]>(), cts.Token), Times.Once);
    }

    [Test]
    public void ImportedAsync_DeliveryFails_DoesNotFailAlreadySavedImport()
    {
        clients.Setup(c => c.User("alice")).Returns(recipient.Object);
        recipient.Setup(c => c.SendCoreAsync("PaperImported",
                It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("transport disconnected"));

        Assert.DoesNotThrowAsync(async () => await notifier.ImportedAsync("alice", 1));
    }

    [Test]
    public void ImportedAsync_CancelledSend_PropagatesCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        clients.Setup(c => c.User("alice")).Returns(recipient.Object);
        recipient.Setup(c => c.SendCoreAsync("PaperImported",
                It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException(cts.Token));

        Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await notifier.ImportedAsync("alice", 1, cts.Token));
    }
}
}
