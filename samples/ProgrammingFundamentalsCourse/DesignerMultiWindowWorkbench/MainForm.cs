using System.Windows;
using DesignerMultiWindowWorkbench;

public partial class MainForm
{
    private readonly string _user;

    public MainForm(string user)
    {
        _user = user;
        InitializeComponent();
        欢迎文本.Text = NavigationRules.Welcome(user);
        Loaded += (_, _) => 状态栏.Text = $"已登录：{_user}。选择工单后打开详情。";
    }

    private void 选中工单()
    {
        if (工单列表.SelectedItem is string item)
            状态栏.Text = "已选中：" + item;
    }

    private void 打开详情()
    {
        string item = 工单列表.SelectedItem as string ?? "";
        new DetailForm(item) { Owner = this }.ShowDialog();
        状态栏.Text = "详情窗口已关闭，返回主窗口。";
    }

    private void 注销()
    {
        new LoginForm().Show();
        Close();
    }
}
