using IndustrialDesktop;
using Xunit;

namespace EplStudio.Tests;

public sealed class IndustrialDesktopViewModelTests
{
    [Fact]
    public async Task StartAsync_UpdatesBoundStateAndCompletesSimulation()
    {
        var simulator = new RecordingSimulator();
        var viewModel = new EquipmentViewModel(simulator);
        var changes = new List<string?>();
        viewModel.PropertyChanged += (_, eventArgs) => changes.Add(eventArgs.PropertyName);

        Task run = viewModel.StartAsync();
        Assert.True(viewModel.IsRunning);
        Assert.Equal("点检中", viewModel.DeviceState);
        Assert.Equal("P-101 循环泵（模拟）", simulator.Device);
        Assert.False(viewModel.StartCommand.CanExecute(null));
        Assert.True(viewModel.CancelCommand.CanExecute(null));

        simulator.Complete(new EquipmentProgress(55, "本机模拟步骤"));
        await run;

        Assert.False(viewModel.IsRunning);
        Assert.Equal("正常", viewModel.DeviceState);
        Assert.Equal(100, viewModel.ProgressPercent);
        Assert.Contains("点检完成", viewModel.StatusMessage);
        Assert.Contains(nameof(viewModel.ProgressPercent), changes);
        Assert.True(viewModel.StartCommand.CanExecute(null));
        Assert.False(viewModel.CancelCommand.CanExecute(null));
    }

    [Fact]
    public async Task StartAsync_CancellationReturnsToResponsiveIdleState()
    {
        var simulator = new RecordingSimulator();
        var viewModel = new EquipmentViewModel(simulator);
        Task run = viewModel.StartAsync();

        viewModel.Cancel();
        simulator.Cancel();
        await run;

        Assert.False(viewModel.IsRunning);
        Assert.Equal("已取消", viewModel.DeviceState);
        Assert.Contains("已取消", viewModel.StatusMessage);
        Assert.True(viewModel.StartCommand.CanExecute(null));
    }

    [Fact]
    public async Task StartAsync_ShowsSimulationFailureInsteadOfSuccessState()
    {
        var simulator = new RecordingSimulator();
        var viewModel = new EquipmentViewModel(simulator);
        Task run = viewModel.StartAsync();

        simulator.Fail(new InvalidOperationException("模拟传感器不可用"));
        await run;

        Assert.False(viewModel.IsRunning);
        Assert.Equal("错误", viewModel.DeviceState);
        Assert.Contains("模拟传感器不可用", viewModel.StatusMessage);
        Assert.NotEqual("正常", viewModel.DeviceState);
    }

    private sealed class RecordingSimulator : IEquipmentSimulator
    {
        private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private CancellationToken _token;
        private IProgress<EquipmentProgress>? _progress;

        public string? Device { get; private set; }

        public Task RunInspectionAsync(string device, IProgress<EquipmentProgress> progress, CancellationToken cancellationToken)
        {
            Device = device;
            _token = cancellationToken;
            _progress = progress;
            return _completion.Task;
        }

        public void Complete(EquipmentProgress progress)
        {
            _progress?.Report(progress);
            _completion.TrySetResult();
        }

        public void Cancel() => _completion.TrySetCanceled(_token);

        public void Fail(Exception exception) => _completion.TrySetException(exception);
    }
}
