using EplStudio.Runtime;
using Xunit;

namespace EplStudio.Tests;

public class NativeApiInvokerTests
{
    [Fact]
    public void Invoke_CallsNativeFunctionWithNoArguments()
    {
        if (!OperatingSystem.IsWindows()) return;

        object? result = NativeApiInvoker.Invoke("kernel32.dll", "GetCurrentProcessId", "uint");

        Assert.IsType<uint>(result);
        Assert.True((uint)result! > 0);
    }

    [Fact]
    public void Invoke_MarshalsUtf16ArgumentAndReturnsPointer()
    {
        if (!OperatingSystem.IsWindows()) return;

        object? result = NativeApiInvoker.Invoke("kernel32.dll", "GetModuleHandleW", "pointer", "string", "kernel32.dll");

        Assert.IsType<IntPtr>(result);
        Assert.NotEqual(IntPtr.Zero, result);
    }

    [Fact]
    public void Invoke_RejectsUnsupportedTypesAndUnpairedArguments()
    {
        Assert.Throws<ArgumentException>(() => NativeApiInvoker.Invoke("kernel32.dll", "GetCurrentProcessId", "unknown"));
        Assert.Throws<ArgumentException>(() => NativeApiInvoker.Invoke("kernel32.dll", "GetCurrentProcessId", "uint", "int"));
    }
}
