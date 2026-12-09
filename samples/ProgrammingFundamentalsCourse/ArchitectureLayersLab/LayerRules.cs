#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Linq;

namespace ArchitectureLayersLab;

/// <summary>设备服务抽象：上层只依赖这个接口，不依赖具体硬件实现。</summary>
public interface IDeviceService
{
    string Name { get; }
    string Read();
}

/// <summary>Infrastructure 层：离线模拟设备，真实项目里换成串口/TCP/PLC 实现。</summary>
public sealed class SimulatedDeviceService : IDeviceService
{
    public string Name => "SimulatedDevice";
    public string Read() => "OK";
}

/// <summary>Core 层：业务规则，不引用任何界面或服务实现。</summary>
public static class WorkOrderRules
{
    public static bool CanStart(string? status, bool permission)
        => status is "待处理" or "Pending" && permission;

    public static string NextStatus(string? status)
        => status == "待处理" ? "进行中" : status ?? "未知";
}

/// <summary>ViewModel 层：界面状态 + 调用服务（不直接操作控件）。</summary>
public sealed class WorkOrderViewModel
{
    private readonly IDeviceService _device;
    public WorkOrderViewModel(IDeviceService device) => _device = device;

    public string Status { get; private set; } = "待处理";
    public string Message { get; private set; } = "";
    public bool HasPermission { get; set; }

    public bool Start()
    {
        if (!WorkOrderRules.CanStart(Status, HasPermission))
        {
            Message = "未授权或状态不允许启动";
            return false;
        }
        Status = WorkOrderRules.NextStatus(Status);
        Message = "设备 " + _device.Name + "：" + _device.Read();
        return true;
    }
}

/// <summary>分层规范检查：纯函数，用于课程自检与 CI 门禁。</summary>
public static class LayerRules
{
    public static readonly string[] Layers = { "View", "ViewModel", "Core", "Infrastructure" };

    /// <summary>依赖方向：上层可以依赖下层；Core 不得依赖任何层与界面。</summary>
    public static bool IsAllowedDependency(string from, string to)
    {
        int a = Array.IndexOf(Layers, from);
        int b = Array.IndexOf(Layers, to);
        if (a < 0 || b < 0) return false;
        if (from == "Core") return false;                 // Core 零依赖
        if (from == "ViewModel") return to is "Core" or "Infrastructure";
        if (from == "View") return to == "ViewModel";
        return false;                                     // Infrastructure 不反向依赖
    }

    public static bool IsInterfaceName(string name)
        => name.StartsWith('I') && name.Length > 1 && char.IsUpper(name[1]);

    public static bool IsServiceName(string name)
        => name.EndsWith("Service", StringComparison.Ordinal);

    public static string Describe()
        => "View 只显示并转发操作；ViewModel 保存界面状态并调用服务；Core 是纯业务规则不依赖界面；Infrastructure 实现硬件/外部接口。";
}
