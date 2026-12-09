#nullable enable annotations
using System.Collections.ObjectModel;
using System.Windows;
using DesignerDataGridWorkbench;

/// <summary>
/// 学员维护的 code-behind。控件字段与 InitializeComponent() 由设计器在构建期生成的 partial 提供。
/// </summary>
public partial class MainForm
{
    private readonly ObservableCollection<WorkOrderRow> _rows = new();

    public MainForm()
    {
        InitializeComponent();
        工单表格.ItemsSource = _rows;
        状态筛选.SelectedIndex = 0;
        Loaded += (_, _) => 状态栏.Text = "窗口已加载：表格列来自设计器，数据来自 C# 集合。";
    }

    private void 添加工单()
    {
        string deviceId = 设备输入.Text.Trim();
        string description = 描述输入.Text.Trim();
        if (!WorkOrderGridRules.TryValidate(deviceId, description, out string error))
        {
            状态栏.Text = "输入错误：" + error;
            return;
        }
        工单表格.ItemsSource = _rows;
        _rows.Add(new WorkOrderRow { 设备编号 = deviceId, 描述 = description, 状态 = WorkOrderGridRules.Pending });
        设备输入.Text = "";
        描述输入.Text = "";
        状态栏.Text = $"已添加 {deviceId}，共 {_rows.Count} 条（仅内存，退出即丢失）。";
    }

    private void 完成选中()
    {
        if (工单表格.SelectedItem is not WorkOrderRow row)
        {
            状态栏.Text = "请先在表格中选中一行。";
            return;
        }
        WorkOrderGridRules.Complete(row);
        工单表格.Items.Refresh();
        状态栏.Text = $"{row.设备编号} 已标记完成。";
    }

    private void 筛选变更() => 应用筛选();
    private void 过滤变更() => 应用筛选();

    private void 选中变更()
    {
        if (工单表格.SelectedItem is WorkOrderRow row)
            状态栏.Text = $"当前选中：{row.设备编号} — {row.状态}";
    }

    private void 应用筛选()
    {
        string status = 状态筛选.SelectedItem?.ToString() ?? "全部";
        bool onlyOpen = 仅显示未完成.IsChecked == true;
        var view = WorkOrderGridRules.Filter(_rows, status, onlyOpen);
        工单表格.ItemsSource = view;
        状态栏.Text = $"筛选 {status}{(onlyOpen ? " / 仅未完成" : "")}：显示 {view.Count} / {_rows.Count} 条。";
    }
}
