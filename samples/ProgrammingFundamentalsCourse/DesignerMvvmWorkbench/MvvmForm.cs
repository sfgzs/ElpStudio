using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DesignerMvvmWorkbench;

public partial class MvvmForm
{
    private readonly WorkOrderViewModel _viewModel = new();

    public MvvmForm()
    {
        InitializeComponent();
        DataContext = _viewModel;
        // 设计器负责生成控件与坐标；绑定关系由 code-behind 声明，窗体类不直接读写控件内容。
        输入.SetBinding(TextBox.TextProperty, new Binding(nameof(WorkOrderViewModel.Input))
        {
            Mode = BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });
        结果.SetBinding(TextBlock.TextProperty, new Binding(nameof(WorkOrderViewModel.Result)));
        提交按钮.Command = _viewModel.Submit;
        Loaded += (_, _) => 状态栏.Text = "MVVM：状态在 ViewModel，界面通过 Binding 与 ICommand 更新。";
    }
}
