using Club.Common.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace UnitTests.Services;

public class JobMasterBasicAuthMiddlewareTests
{
    [Fact]
    public async Task MissingCredentials_DeniesDashboard()
    {
        var called = false;
        var middleware = new JobMasterBasicAuthMiddleware(
            _ =>
            {
                called = true;
                return Task.CompletedTask;
            },
            new ConfigurationBuilder().Build()
        );
        var context = new DefaultHttpContext();
        context.Request.Path = "/jm-dashboard/api/club/jobs";

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.False(called);
    }
}
