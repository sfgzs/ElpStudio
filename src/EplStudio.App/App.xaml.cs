using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace EplStudio.App;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        string? startupPath = GetStartupPath(e.Args);
        var mainWindow = new MainWindow(startupPath);
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is OutOfMemoryException)
            TryReleaseMemory();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // 只兜底内存耗尽；其他异常保持原行为，避免掩盖真实缺陷。
        if (e.Exception is not OutOfMemoryException) return;

        TryReleaseMemory();
        e.Handled = true;

        try
        {
            MessageBox.Show(
                "程序内存不足（常见原因：打开了超大图片，或输出日志过长）。\n\n" +
                "已自动释放图片缓存并折叠过长输出。\n" +
                "请先保存当前工程，然后重启软件；重启前避免同时预览超大图片。",
                "内存不足", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch
        {
            // 内存极度紧张时 MessageBox 也可能失败，此时保持已处理状态即可。
        }
    }

    private static void TryReleaseMemory()
    {
        try
        {
            if (Current?.MainWindow is MainWindow window)
                window.ReleaseMemory();
        }
        catch
        {
            // 释放过程本身不应再抛异常。
        }

        try
        {
            GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
        }
        catch
        {
            // 忽略 GC 期间的异常。
        }
    }

    private static string? GetStartupPath(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--open", StringComparison.OrdinalIgnoreCase))
                return i + 1 < args.Length ? args[i + 1] : null;
        }

        string? entryAssemblyPath = System.Reflection.Assembly.GetEntryAssembly()?.Location;
        return args.FirstOrDefault(argument =>
            !argument.StartsWith("--", StringComparison.Ordinal) &&
            !string.Equals(argument, entryAssemblyPath, StringComparison.OrdinalIgnoreCase));
    }
}
