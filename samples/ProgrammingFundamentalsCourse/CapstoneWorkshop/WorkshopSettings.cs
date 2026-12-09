using Microsoft.Extensions.Configuration;

public sealed record WorkshopSettings(int DelayMilliseconds)
{
    public static WorkshopSettings FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        int delayMilliseconds = configuration.GetValue<int>("Demo:Simulation:DelayMilliseconds");
        if (delayMilliseconds is < 0 or > 2_000)
            throw new InvalidOperationException("Demo:Simulation:DelayMilliseconds 必须在 0 到 2000 之间。");

        return new WorkshopSettings(delayMilliseconds);
    }
}
