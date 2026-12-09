using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace EplStudio.App;

public sealed class DesignerItemsEditorWindow : Window
{
    private readonly ObservableCollection<string> _items;
    private readonly ListBox _itemsList;
    private readonly TextBox _itemText;
    private readonly TextBlock _validationText;

    public string ItemsText => string.Join(';', _items);

    public DesignerItemsEditorWindow(string items, string title)
    {
        Title = title;
        Width = 420;
        Height = 460;
        MinWidth = 340;
        MinHeight = 340;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.CanResize;

        _items = new ObservableCollection<string>(items.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        _itemsList = new ListBox { ItemsSource = _items, MinHeight = 140, Margin = new Thickness(0, 0, 0, 8) };
        _itemsList.SelectionChanged += ItemsList_SelectionChanged;
        _itemText = new TextBox { MinHeight = 28, VerticalContentAlignment = VerticalAlignment.Center };
        _itemText.KeyDown += ItemText_KeyDown;
        _validationText = new TextBlock { Foreground = System.Windows.Media.Brushes.Firebrick, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4) };

        var addButton = new Button { Content = "添加", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0) };
        addButton.Click += Add_Click;
        var updateButton = new Button { Content = "更新所选", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0) };
        updateButton.Click += Update_Click;
        var removeButton = new Button { Content = "删除", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0) };
        removeButton.Click += Remove_Click;
        var upButton = new Button { Content = "上移", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0) };
        upButton.Click += (_, _) => MoveSelected(-1);
        var downButton = new Button { Content = "下移", Padding = new Thickness(8, 3, 8, 3) };
        downButton.Click += (_, _) => MoveSelected(1);

        var listActions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        listActions.Children.Add(addButton);
        listActions.Children.Add(updateButton);
        listActions.Children.Add(removeButton);
        listActions.Children.Add(upButton);
        listActions.Children.Add(downButton);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var okButton = new Button { Content = "确定", IsDefault = true, MinWidth = 76, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 8, 0) };
        okButton.Click += (_, _) => { DialogResult = true; };
        var cancelButton = new Button { Content = "取消", IsCancel = true, MinWidth = 76, Padding = new Thickness(10, 4, 10, 4) };
        buttons.Children.Add(okButton);
        buttons.Children.Add(cancelButton);

        var content = new DockPanel { Margin = new Thickness(14) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        content.Children.Add(buttons);
        var editor = new StackPanel();
        editor.Children.Add(new TextBlock { Text = "集合项（列表选中后可编辑；可调整顺序）：", Margin = new Thickness(0, 0, 0, 5) });
        editor.Children.Add(_itemsList);
        editor.Children.Add(new TextBlock { Text = "项目文字（不能包含分号）：", Margin = new Thickness(0, 0, 0, 3) });
        editor.Children.Add(_itemText);
        editor.Children.Add(_validationText);
        editor.Children.Add(listActions);
        editor.Children.Add(new TextBlock
        {
            Text = "此集合以分号分隔保存在窗体文件中；空白项目会被忽略。",
            Foreground = System.Windows.Media.Brushes.Gray,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
        });
        content.Children.Add(editor);
        Content = content;
    }

    private void ItemsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_itemsList.SelectedItem is string selected)
        {
            _itemText.Text = selected;
            _validationText.Text = "";
        }
    }

    private void ItemText_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        if (_itemsList.SelectedIndex >= 0) Update_Click(this, new RoutedEventArgs());
        else Add_Click(this, new RoutedEventArgs());
        e.Handled = true;
    }

    private bool TryGetItemText(out string value)
    {
        value = _itemText.Text.Trim();
        if (value.Length > 0 && !value.Contains(';')) return true;
        _validationText.Text = "项目不能为空，也不能包含分号。";
        return false;
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetItemText(out string value)) return;
        _items.Add(value);
        _itemsList.SelectedIndex = _items.Count - 1;
        _validationText.Text = "";
        _itemText.Focus();
        _itemText.SelectAll();
    }

    private void Update_Click(object sender, RoutedEventArgs e)
    {
        int index = _itemsList.SelectedIndex;
        if (index < 0)
        {
            _validationText.Text = "请先选择要更新的项目。";
            return;
        }
        if (!TryGetItemText(out string value)) return;
        _items[index] = value;
        _itemsList.SelectedIndex = index;
        _validationText.Text = "";
        _itemText.Focus();
        _itemText.SelectAll();
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        int index = _itemsList.SelectedIndex;
        if (index < 0) return;
        _items.RemoveAt(index);
        _itemsList.SelectedIndex = Math.Min(index, _items.Count - 1);
        _validationText.Text = "";
    }

    private void MoveSelected(int offset)
    {
        int index = _itemsList.SelectedIndex;
        int target = index + offset;
        if (index < 0 || target < 0 || target >= _items.Count) return;
        _items.Move(index, target);
        _itemsList.SelectedIndex = target;
    }
}
