using System.Windows;

/// <summary>
/// 这是学员维护的 code-behind 文件；界面字段和 InitializeComponent() 由窗口设计器在构建时生成的 partial 文件提供。
/// </summary>
public partial class MainForm
{
    private int _orderCount;

    public MainForm()
    {
        InitializeComponent();
        // 窗口级生命周期事件用标准 WPF 方式在 code-behind 订阅。
        // 设计器里的 LoadedHandler/ClosingHandler 指向 EPL 代码页（forms/<Name>.e）子程序，
        // C# 生成器不会把它们绑成方法调用，否则会生成对不存在方法的调用并触发 CS1061。
        Loaded += (_, _) => 状态栏.Text = "窗口已加载：界面来自设计器，事件逻辑来自 C#";
    }

    private void 登记工单()
    {
        string deviceId = 设备输入.Text.Trim();
        string description = 描述输入.Text.Trim();

        if (deviceId.Length == 0 || description.Length == 0)
        {
            结果文本.Text = "登记失败：设备编号和描述都不能为空。";
            状态栏.Text = "错误：缺少必填字段";
            return;
        }

        _orderCount++;
        结果文本.Text = $"已登记第 {_orderCount} 张工单：{deviceId} — {description}";
        状态栏.Text = $"成功：本地计数 {_orderCount}，未写入数据库或设备";
    }
}
