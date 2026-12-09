#nullable enable annotations
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace IndustrialDesktop;

public sealed class EquipmentViewModel : INotifyPropertyChanged
{
    private readonly IEquipmentSimulator _simulator;
    private CancellationTokenSource? _runCancellation;
    private string? _selectedDevice;
    private string _deviceState = "待机";
    private string _statusMessage = "选择一台模拟设备，然后开始点检。";
    private int _progressPercent;
    private bool _isRunning;

    public EquipmentViewModel(IEquipmentSimulator simulator)
    {
        _simulator = simulator ?? throw new ArgumentNullException(nameof(simulator));
        Devices = new ObservableCollection<string> { "P-101 循环泵（模拟）", "C-204 输送机（模拟）" };
        _selectedDevice = Devices[0];
        StartCommand = new AsyncCommand(StartAsync, () => !IsRunning && SelectedDevice is not null);
        CancelCommand = new RelayCommand(Cancel, () => IsRunning);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<string> Devices { get; }
    public ICommand StartCommand { get; }
    public ICommand CancelCommand { get; }

    public string? SelectedDevice
    {
        get => _selectedDevice;
        set
        {
            if (SetProperty(ref _selectedDevice, value))
                RefreshCommands();
        }
    }

    public string DeviceState
    {
        get => _deviceState;
        private set => SetProperty(ref _deviceState, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public int ProgressPercent
    {
        get => _progressPercent;
        private set => SetProperty(ref _progressPercent, value);
    }

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (SetProperty(ref _isRunning, value))
                RefreshCommands();
        }
    }

    public async Task StartAsync()
    {
        if (IsRunning || string.IsNullOrWhiteSpace(SelectedDevice))
            return;

        string selectedDevice = SelectedDevice;
        _runCancellation = new CancellationTokenSource();
        IsRunning = true;
        ProgressPercent = 0;
        DeviceState = "点检中";
        StatusMessage = $"开始对 {selectedDevice} 执行本地模拟点检…";

        var progress = new ContextualProgress<EquipmentProgress>(update =>
        {
            if (!IsRunning)
                return;

            ProgressPercent = update.Percent;
            StatusMessage = update.Message;
        }, SynchronizationContext.Current);

        try
        {
            await _simulator.RunInspectionAsync(selectedDevice, progress, _runCancellation.Token);
            ProgressPercent = 100;
            DeviceState = "正常";
            StatusMessage = $"{selectedDevice} 点检完成。所有结果来自本地模拟数据。";
        }
        catch (OperationCanceledException) when (_runCancellation.IsCancellationRequested)
        {
            DeviceState = "已取消";
            StatusMessage = "点检已取消；没有向任何设备发送操作。";
        }
        catch (Exception exception)
        {
            DeviceState = "错误";
            StatusMessage = $"点检失败：{exception.Message}";
        }
        finally
        {
            IsRunning = false;
            _runCancellation.Dispose();
            _runCancellation = null;
        }
    }

    public void Cancel() => _runCancellation?.Cancel();

    private void RefreshCommands()
    {
        if (StartCommand is AsyncCommand startCommand)
            startCommand.RaiseCanExecuteChanged();
        if (CancelCommand is RelayCommand cancelCommand)
            cancelCommand.RaiseCanExecuteChanged();
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}

public interface IEquipmentSimulator
{
    Task RunInspectionAsync(string device, IProgress<EquipmentProgress> progress, CancellationToken cancellationToken);
}

public sealed record EquipmentProgress(int Percent, string Message);

public sealed class LocalEquipmentSimulator : IEquipmentSimulator
{
    private static readonly string[] Steps = ["读取模拟温度", "检查模拟振动", "确认模拟状态"];

    public async Task RunInspectionAsync(string device, IProgress<EquipmentProgress> progress, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(device);
        ArgumentNullException.ThrowIfNull(progress);

        for (int index = 0; index < Steps.Length; index++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(350), cancellationToken);
            int percent = (index + 1) * 100 / Steps.Length;
            progress.Report(new EquipmentProgress(percent, $"{device}：{Steps[index]}… {percent}%"));
        }
    }
}

public sealed class AsyncCommand(Func<Task> execute, Func<bool> canExecute) : ICommand
{
    private bool _isExecuting;

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => !_isExecuting && canExecute();

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
            return;

        _isExecuting = true;
        RaiseCanExecuteChanged();
        try
        {
            await execute();
        }
        finally
        {
            _isExecuting = false;
            RaiseCanExecuteChanged();
        }
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

public sealed class RelayCommand(Action execute, Func<bool> canExecute) : ICommand
{
    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => canExecute();

    public void Execute(object? parameter) => execute();

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

internal sealed class ContextualProgress<T>(Action<T> report, SynchronizationContext? context) : IProgress<T>
{
    public void Report(T value)
    {
        if (context is null)
            report(value);
        else
            context.Post(static state =>
            {
                var update = ((Action<T> Report, T Value))state!;
                update.Report(update.Value);
            }, (report, value));
    }
}
