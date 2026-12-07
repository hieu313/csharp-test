using Hangfire;
using JobService.Jobs;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ??
                       throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured");

builder.Services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSqlServerStorage(connectionString));
builder.Services.AddHangfireServer();

var app = builder.Build();

var dashboardOptions = new DashboardOptions();
if (app.Environment.IsDevelopment())
{
    dashboardOptions.Authorization = [];
}

app.UseHangfireDashboard("/hangfire", dashboardOptions);

var recurringJobs = app.Services.GetRequiredService<IRecurringJobManager>();
recurringJobs.AddOrUpdate<HelloJob>("hello-job", job => job.RunAsync(), Cron.Minutely());

app.Run();
