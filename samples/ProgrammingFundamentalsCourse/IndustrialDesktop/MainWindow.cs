using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

namespace IndustrialDesktop;

public sealed class MainWindow : Window
{
    public MainWindow()
    {
        Title = "设备点检模拟台 - EplStudio C#";
        Width = 760;
        Height = 470;
        MinWidth = 680;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        DataContext = new EquipmentViewModel(new LocalEquipmentSimulator());

        var layout = new Grid { Margin = new Thickness(24) };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var heading = new StackPanel();
        heading.Children.Add(new TextBlock
        {
            Text = "离线设备点检模拟台",
            FontSize = 24,
            FontWeight = FontWeights.Bold,
        });
        heading.Children.Add(new TextBlock
        {
            Text = "只模拟本地演示设备，不连接 PLC、串口或网络目标。",
            Margin = new Thickness(0, 6, 0, 0),
            Foreground = new SolidColorBrush(Color.FromRgb(86, 98, 115)),
        });
        layout.Children.Add(heading);

        var deviceRow = new Grid { Margin = new Thickness(0, 22, 0, 0) };
        deviceRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        deviceRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        deviceRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var deviceLabel = new TextBlock { Text = "演示设备", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        var devicePicker = new ComboBox { Margin = new Thickness(12, 0, 12, 0), MinWidth = 220 };
        devicePicker.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(EquipmentViewModel.Devices)));
        devicePicker.SetBinding(Selector.SelectedItemProperty, new Binding(nameof(EquipmentViewModel.SelectedDevice))
        {
            Mode = BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
        });
        var deviceState = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(52, 120, 246)), VerticalAlignment = VerticalAlignment.Center };
        deviceState.SetBinding(TextBlock.TextProperty, new Binding(nameof(EquipmentViewModel.DeviceState)));
        Grid.SetColumn(devicePicker, 1);
        Grid.SetColumn(deviceState, 2);
        deviceRow.Children.Add(deviceLabel);
        deviceRow.Children.Add(devicePicker);
        deviceRow.Children.Add(deviceState);
        Grid.SetRow(deviceRow, 1);
        layout.Children.Add(deviceRow);

        var progressLabel = new TextBlock { Text = "点检进度", Margin = new Thickness(0, 14, 0, 0) };
        Grid.SetRow(progressLabel, 2);
        layout.Children.Add(progressLabel);
        var progressBar = new ProgressBar { Height = 20, Margin = new Thickness(0, 8, 0, 0), Minimum = 0, Maximum = 100 };
        progressBar.SetBinding(RangeBase.ValueProperty, new Binding(nameof(EquipmentViewModel.ProgressPercent)) { Mode = BindingMode.OneWay });
        Grid.SetRow(progressBar, 3);
        layout.Children.Add(progressBar);

        var statusPanel = new Border
        {
            Margin = new Thickness(0, 18, 0, 18),
            Padding = new Thickness(14),
            Background = new SolidColorBrush(Color.FromRgb(245, 247, 250)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(216, 222, 232)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
        };
        var statusLayout = new DockPanel();
        var statusCaption = new TextBlock { Text = "运行状态", Foreground = new SolidColorBrush(Color.FromRgb(102, 112, 133)) };
        DockPanel.SetDock(statusCaption, Dock.Top);
        statusLayout.Children.Add(statusCaption);
        var statusMessage = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        statusMessage.SetBinding(TextBlock.TextProperty, new Binding(nameof(EquipmentViewModel.StatusMessage)));
        statusLayout.Children.Add(new ScrollViewer { Content = statusMessage, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        statusPanel.Child = statusLayout;
        Grid.SetRow(statusPanel, 4);
        layout.Children.Add(statusPanel);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var startButton = new Button { Content = "开始点检", MinWidth = 128, Margin = new Thickness(0, 0, 10, 0), Padding = new Thickness(12, 7, 12, 7) };
        startButton.SetBinding(Button.CommandProperty, new Binding(nameof(EquipmentViewModel.StartCommand)));
        var cancelButton = new Button { Content = "取消", MinWidth = 100, Padding = new Thickness(12, 7, 12, 7) };
        cancelButton.SetBinding(Button.CommandProperty, new Binding(nameof(EquipmentViewModel.CancelCommand)));
        actions.Children.Add(startButton);
        actions.Children.Add(cancelButton);
        Grid.SetRow(actions, 5);
        layout.Children.Add(actions);

        Content = layout;
    }
}
