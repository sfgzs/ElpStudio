using System.Windows;

namespace NetworkDebugWorkbench;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        var application = new Application();
        application.Run(new MainWindow());
    }
}
