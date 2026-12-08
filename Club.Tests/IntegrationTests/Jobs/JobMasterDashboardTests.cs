using System.Net;
using System.Text.Json;
using Club.Jobs;
using IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace IntegrationTests.Jobs;

[Collection("AppFixture collection")]
public class JobMasterDashboardTests(AppFixture app)
{
    [Theory]
    [InlineData("/jm-dashboard/")]
    [InlineData("/jm-dashboard/jobmaster-config.json")]
    [InlineData("/jm-dashboard/api/club/recurring-schedules")]
    public async Task DashboardAndApi_RequireBasicAuthentication(string path)
    {
        using var client = app.Server.CreateClient();
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.Single().Scheme.ShouldBe("Basic");
    }

    [Theory]
    [InlineData("Basic bm90LWNvcnJlY3Q=")]
    [InlineData("Basic !!!")]
    public async Task Dashboard_RejectsInvalidCredentials(string authorization)
    {
        using var client = app.Server.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/jm-dashboard/");
        request.Headers.TryAddWithoutValidation("Authorization", authorization);
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Dashboard_IsAvailableInTesting()
    {
        using var response = await app.Client.GetAsync("/jm-dashboard/", TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DashboardConfiguration_PointsToJobMasterApi()
    {
        using var response = await app.Client.GetAsync("/jm-dashboard/jobmaster-config.json", TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        await using var content = await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken);
        using var config = await JsonDocument.ParseAsync(content, cancellationToken: TestContext.Current.CancellationToken);
        config.RootElement.GetProperty("apiBaseUrl").GetString().ShouldBe("/jm-dashboard/api");
    }

    [Fact]
    public async Task ExistingJobs_CanBeScheduledWithJobMaster()
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = app.Server.Services.CreateScope();
        var scheduler = scope.ServiceProvider.GetRequiredService<IJobScheduler>();
        var slots = await scheduler.CreateSlotsAsync(ct);
        var users = await scheduler.SyncKeycloakUsersAsync(ct);
        var sql = await scheduler.RunSqlAsync("SELECT 1", ct);

        slots.Context.JobDefinitionId.ShouldBe("create-slots");
        users.Context.JobDefinitionId.ShouldBe("sync-keycloak-users");
        sql.Context.JobDefinitionId.ShouldBe("sql");
        sql.Context.MsgData.GetStringValue("sql").ShouldBe("SELECT 1");
        slots.JobId.ShouldNotBe(Guid.Empty);
        users.JobId.ShouldNotBe(Guid.Empty);
        sql.JobId.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task RecurringBookingExpiry_IsRegistered()
    {
        using var response = await app.Client.GetAsync("/jm-dashboard/api/club/recurring-schedules", TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        json.ShouldContain("clear-expired-bookings");
    }
}
