using System.Windows;
using DesignerMvvmWorkbench;

public partial class CodeBehindForm
{
    private int _count;

    public CodeBehindForm()
    {
        InitializeComponent();
        Loaded += (_, _) => 状态栏.Text = "code-behind：事件方法直接读写控件。";
    }

    // 设计器 Button 的 ClickHandler 填“提交”，生成器扫描到本方法后自动绑定 Click。
    private void 提交()
    {
        _count++;
        结果.Text = MvvmRules.Evaluate(输入.Text) + $"（code-behind 第 {_count} 次提交）";
        状态栏.Text = $"已提交 {_count} 次，窗体自身持有计数状态。";
    }
}
