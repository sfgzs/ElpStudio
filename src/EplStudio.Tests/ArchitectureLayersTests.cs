using ArchitectureLayersLab;
using Xunit;

namespace EplStudio.Tests;

/// <summary>阶段 32：四层架构规范、依赖方向与 DI 行为测试。</summary>
public sealed class ArchitectureLayersTests
{
    [Fact]
    public void 四层依赖方向_上层依赖下层且Core零依赖()
    {
        Assert.True(LayerRules.IsAllowedDependency("View", "ViewModel"));
        Assert.True(LayerRules.IsAllowedDependency("ViewModel", "Core"));
        Assert.True(LayerRules.IsAllowedDependency("ViewModel", "Infrastructure"));
        Assert.False(LayerRules.IsAllowedDependency("Core", "ViewModel"));
        Assert.False(LayerRules.IsAllowedDependency("Infrastructure", "View"));
        Assert.False(LayerRules.IsAllowedDependency("Unknown", "Core"));
    }

    [Fact]
    public void 命名规范_接口I开头服务Service结尾()
    {
        Assert.True(LayerRules.IsInterfaceName("IDeviceService"));
        Assert.False(LayerRules.IsInterfaceName("device"));
        Assert.True(LayerRules.IsServiceName("SimulatedDeviceService"));
        Assert.False(LayerRules.IsServiceName("Device"));
        Assert.Equal(4, LayerRules.Layers.Length);
    }

    [Fact]
    public void ViewModel_只依赖接口_授权与状态联动()
    {
        IDeviceService device = new SimulatedDeviceService();
        var vm = new WorkOrderViewModel(device);
        Assert.False(vm.Start()); // 未授权
        Assert.Equal("未授权或状态不允许启动", vm.Message);
        vm.HasPermission = true;
        Assert.True(vm.Start());
        Assert.Equal("进行中", vm.Status);
        Assert.Equal("设备 SimulatedDevice：OK", vm.Message);
        Assert.Equal("进行中", WorkOrderRules.NextStatus("待处理"));
    }
}
