using System.Windows;
using DesignerMultiWindowWorkbench;

public partial class LoginForm
{
    private bool _warned;

    public LoginForm()
    {
        InitializeComponent();
        // 窗口级 Closing 事件按约定在 code-behind 用标准 WPF 方式订阅，不进入生成代码。
        Closing += (_, e) =>
        {
            if (NavigationRules.ShouldWarnBeforeClose(用户名输入.Text.Trim().Length > 0, _warned))
            {
                e.Cancel = true;
                _warned = true;
                提示.Text = "已阻止一次关闭：用户名尚未提交。再次关闭即可退出（教学演示，不弹系统对话框）。";
                状态栏.Text = "关闭被拦截：请先登录或再次关闭。";
            }
        };
    }

    private void 登录()
    {
        string user = 用户名输入.Text.Trim();
        if (!NavigationRules.TryLogin(user, out string error))
        {
            状态栏.Text = "登录失败：" + error;
            return;
        }
        // 先显示新窗口再关闭自己，避免 Application.ShutdownMode 在最后一个窗口关闭时退出应用。
        new MainForm(user).Show();
        Close();
    }
}
