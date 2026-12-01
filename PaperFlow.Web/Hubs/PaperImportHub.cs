namespace PaperFlow.Web.Hubs
{
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.SignalR;


// Authenticated connections only. Identity's NameIdentifier is the SignalR user id.
// This hub deliberately exposes no client invokable methods.
[Authorize]
public sealed class PaperImportHub : Hub
{
       
}
}

