namespace JobService.Jobs;

public class HelloJob(ILogger<HelloJob> logger)
{
    public Task RunAsync()
    {
        logger.LogInformation("Hello from Hangfire at {Time}", DateTime.UtcNow);
        return Task.CompletedTask;
    }
}
