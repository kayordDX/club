using Club.Data;
using Club.Models;
using Club.Services;
using IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace IntegrationTests.Features;

[Collection("AppFixture collection")]
public class EmailSchedulingTests(AppFixture app)
{
    [Fact]
    public async Task EnqueueEmail_PersistsEmailAndSchedulesJob()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = app.Server.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IEmailService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var subject = Guid.NewGuid().ToString();

        await service.EnqueueEmailAsync([new EmailTarget("test@example.com")], subject, "Hello", cancellationToken: ct);
        (await db.EmailLog.AnyAsync(x => x.Subject == subject && !x.IsSent, ct)).ShouldBeTrue();
        using var response = await app.Client.GetAsync("/jm-dashboard/api/club/jobs", ct);
        response.EnsureSuccessStatusCode();
        (await response.Content.ReadAsStringAsync(ct)).ShouldContain("email");
    }
}
