#nullable enable annotations
using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace DesignerMvvmWorkbench;

/// <summary>纯规则：不依赖任何 UI 类型，可直接单元测试。</summary>
public static class MvvmRules
{
    public static string Evaluate(string? deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId)) return "提交失败：设备编号不能为空。";
        string trimmed = deviceId.Trim();
        if (trimmed.Length > 32) return "提交失败：设备编号最多 32 个字符。";
        return $"已受理设备 {trimmed}：教学校验通过（未访问数据库或设备）。";
    }
}

public sealed class WorkOrderViewModel : INotifyPropertyChanged
{
    private string _input = "P-101";
    private string _result = "尚未提交。";

    public WorkOrderViewModel() => Submit = new RelayCommand(_ => 提交());

    public string Input
    {
        get => _input;
        set { if (_input != value) { _input = value; OnPropertyChanged(); } }
    }

    public string Result
    {
        get => _result;
        private set { if (_result != value) { _result = value; OnPropertyChanged(); } }
    }

    public ICommand Submit { get; }

    private void 提交()
    {
        Result = MvvmRules.Evaluate(Input);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => _execute(parameter);
    public event EventHandler? CanExecuteChanged;
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
