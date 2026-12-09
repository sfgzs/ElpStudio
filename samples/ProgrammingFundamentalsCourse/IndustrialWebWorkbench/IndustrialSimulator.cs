using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IndustrialWebWorkbench;

/// <summary>确定性离线仿真：只生成数值和教学报警，不连接 PLC、串口或网络。</summary>
public sealed class IndustrialSimulator : BackgroundService
{
    private readonly IndustrialDataStore _store;
    private readonly ILogger<IndustrialSimulator> _logger;
    private readonly TimeSpan _interval;

    public IndustrialSimulator(IndustrialDataStore store, ILogger<IndustrialSimulator> logger)
        : this(store, logger, TimeSpan.FromSeconds(1))
    {
    }

    public IndustrialSimulator(
        IndustrialDataStore store,
        ILogger<IndustrialSimulator> logger,
        TimeSpan interval)
    {
        _store = store;
        _logger = logger;
        _interval = interval;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        int tick = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            tick++;
            foreach ((DeviceDescriptor device, int index) in IndustrialDataStore.Devices.Select((device, index) => (device, index)))
            {
                double temperature = 62 + 9 * Math.Sin((tick + index) * 0.35);
                double pressure = 2.4 + 0.35 * Math.Cos((tick + index) * 0.4);
                DateTime now = DateTime.UtcNow;

                await _store.RecordTelemetryAsync(
                    device.Id, Math.Round(temperature, 2), Math.Round(pressure, 2), now);
                if (temperature > 68)
                {
                    bool created = await _store.RaiseAlarmIfNoneActiveAsync(
                        device.Id, $"{device.Name} 温度超过 68°C（仿真值）", now);
                    if (created)
                        _logger.LogInformation("仿真报警：{DeviceId} {Message}", device.Id, device.Name);
                }
            }

            try
            {
                await Task.Delay(_interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
