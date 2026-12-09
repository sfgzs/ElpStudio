using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace EplStudio.App;

internal sealed record MsBuildPropertyRow(string Name, string Value);

internal sealed class MsBuildProjectPropertiesWindow : Window
{
    public MsBuildProjectPropertiesWindow(string projectPath, string targetFramework, IEnumerable<MsBuildPropertyRow> properties)
    {
        Title = "MSBuild 项目属性（只读）";
        Width = 820;
        Height = 620;
        MinWidth = 680;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = System.Windows.Media.Brushes.White;

        var grid = new Grid { Margin = new Thickness(16) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        heading.Children.Add(new TextBlock { Text = Path.GetFileName(projectPath), FontSize = 18, FontWeight = FontWeights.SemiBold });
        heading.Children.Add(new TextBlock
        {
            Text = $"{projectPath}    •    当前目标框架：{targetFramework}",
            Margin = new Thickness(0, 4, 0, 0),
            Foreground = System.Windows.Media.Brushes.DimGray,
            TextTrimming = TextTrimming.CharacterEllipsis,
            ToolTip = projectPath,
        });
        grid.Children.Add(heading);

        var propertiesGrid = new DataGrid
        {
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserAddRows = false,
            CanUserDeleteRows = false,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            ItemsSource = properties.ToArray(),
        };
        propertiesGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "MSBuild 属性",
            Binding = new Binding(nameof(MsBuildPropertyRow.Name)),
            Width = new DataGridLength(220),
        });
        propertiesGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "评估值",
            Binding = new Binding(nameof(MsBuildPropertyRow.Value)),
            Width = new DataGridLength(1, DataGridLengthUnitType.Star),
        });
        Grid.SetRow(propertiesGrid, 1);
        grid.Children.Add(propertiesGrid);

        var footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        footer.Children.Add(new TextBlock
        {
            Text = "显示所选配置与目标框架下 MSBuild 的评估结果；请在项目文件或共享 props 文件中编辑。",
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = System.Windows.Media.Brushes.DimGray,
            TextWrapping = TextWrapping.Wrap,
        });
        var closeButton = new Button { Content = "关闭", Width = 84, Padding = new Thickness(10, 5, 10, 5), IsCancel = true };
        DockPanel.SetDock(closeButton, Dock.Right);
        footer.Children.Add(closeButton);
        Grid.SetRow(footer, 2);
        grid.Children.Add(footer);
        Content = grid;
    }
}
