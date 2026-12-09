using System;
using System.Windows;

namespace CSharpDesignerWorkbench;

public static class Program
{
    // WPF 的 Window 要求入口线程为 STA。顶层语句生成的 <Main>$ 不带 [STAThread]，
    // 运行时会在 Window..ctor() 抛 InvalidOperationException，因此必须显式声明入口点。
    [STAThread]
    public static void Main()
    {
        var application = new Application();
        application.Run(new MainForm());
    }
}
