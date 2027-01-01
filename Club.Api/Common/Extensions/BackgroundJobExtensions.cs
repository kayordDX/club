using Club.Jobs;
using JobMaster.Api.AspNetCore;
using JobMaster.Dashboard.Ioc;
using JobMaster.Dashboard.Middleware;
using JobMaster.Ioc.Extensions;
using JobMaster.Postgres;

namespace Club.Common.Extensions;

public static class BackgroundJobExtensions
{
    public static void ConfigureBackgroundJobs(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        services.AddScoped<EmailJob>();
        services.AddScoped<FunctionJob>();
        services.AddScoped<SlotJob>();
        services.AddScoped<UserJob>();
        services.AddScoped<IJobScheduler, JobScheduler>();
        services.AddJobMasterCluster(config =>
        {
            var cluster = config.UseStandaloneCluster().ClusterId("club").UsePostgres(configuration.GetConnectionString("DefaultConnection")!);
            if (!environment.IsEnvironment("Testing"))
                cluster.AddWorker();
        });
        if (environment.IsDevelopment() || environment.IsEnvironment("Testing"))
        {
            services.UseJobMasterApi(options =>
            {
                options.BasePath = "/jm-dashboard/api";
                options.RequireAuthentication = false;
            });
            services.AddJobMasterDashboard(dashboard =>
            {
                dashboard.UseApiUrl("/jm-dashboard/api");
                dashboard.ConfigCluster("club");
            });
        }
    }

    public static async Task UseBackgroundJobsAsync(this WebApplication app)
    {
        await app.Services.StartJobMasterRuntimeAsync();
        if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
        {
            app.MapJobMasterApi();
            app.StartJobMasterDashboard();
        }
    }
}
