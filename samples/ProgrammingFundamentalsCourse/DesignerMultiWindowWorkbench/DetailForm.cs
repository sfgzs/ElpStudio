using System.Windows;
using DesignerMultiWindowWorkbench;

public partial class DetailForm
{
    public DetailForm(string item)
    {
        InitializeComponent();
        详情文本.Text = NavigationRules.FormatDetail(item);
        Loaded += (_, _) => 状态栏.Text = "详情来自构造参数，界面来自 forms/DetailForm.json。";
    }

    private void 关闭详情() => Close();
}
