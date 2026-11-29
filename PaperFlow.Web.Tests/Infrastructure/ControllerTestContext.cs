namespace PaperFlow.Web.Tests.Infrastructure
{
    using System.Security.Claims;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.AspNetCore.Mvc.ViewFeatures;
    using Moq;

    internal static class ControllerTestContext
    {
        public static T Attach<T>(T controller, string? userId = "alice") where T : Controller
        {
            ArgumentNullException.ThrowIfNull(controller);

            var httpContext = new DefaultHttpContext();
            if (userId is not null)
            {
                var identity = new ClaimsIdentity(
                    new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, userId),
                        new Claim(ClaimTypes.Name, userId)
                    },
                    authenticationType: "PaperFlow.UnitTest");
                httpContext.User = new ClaimsPrincipal(identity);
            }

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = httpContext
            };
            controller.TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());
            return controller;
        }
    }
}

