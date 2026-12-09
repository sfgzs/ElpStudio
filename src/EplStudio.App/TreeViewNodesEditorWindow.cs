using System.Windows;
using System.Windows.Controls;
using EplStudio.Language.Compiler;

namespace EplStudio.App;

public sealed class TreeViewNodesEditorWindow : Window
{
    private const int MaximumNodes = 1000;
    private const int MaximumDepth = 32;
    private readonly TreeView _tree;
    private readonly TextBox _nodeTextBox;
    private readonly TextBlock _validationText;
    private List<DesignerTreeNodeDefinition> _roots;

    public List<DesignerTreeNodeDefinition> Nodes => _roots.Select(CloneNode).ToList();

    public TreeViewNodesEditorWindow(DesignerControlDefinition control, string title)
    {
        Title = title;
        Width = 560;
        Height = 520;
        MinWidth = 430;
        MinHeight = 380;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.CanResize;
        _roots = control.TreeViewNodes is { Count: > 0 }
            ? control.TreeViewNodes.Select(CloneNode).ToList()
            : (control.Items ?? "").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(text => new DesignerTreeNodeDefinition { Text = text }).ToList();

        _tree = new TreeView { MinHeight = 170, Margin = new Thickness(0, 0, 0, 8) };
        _tree.SelectedItemChanged += Tree_SelectedItemChanged;
        _nodeTextBox = new TextBox { MinHeight = 28, VerticalContentAlignment = VerticalAlignment.Center };
        _validationText = new TextBlock { Foreground = System.Windows.Media.Brushes.Firebrick, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 8) };

        var addRootButton = CreateActionButton("添加根节点", (_, _) => AddNode(parent: null));
        var addChildButton = CreateActionButton("添加子节点", (_, _) => AddNode(SelectedNode()));
        var renameButton = CreateActionButton("改名", (_, _) => RenameNode());
        var removeButton = CreateActionButton("删除", (_, _) => RemoveNode());
        var moveUpButton = CreateActionButton("上移", (_, _) => MoveNode(-1));
        var moveDownButton = CreateActionButton("下移", (_, _) => MoveNode(1));
        var actions = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        actions.Children.Add(addRootButton);
        actions.Children.Add(addChildButton);
        actions.Children.Add(renameButton);
        actions.Children.Add(removeButton);
        actions.Children.Add(moveUpButton);
        actions.Children.Add(moveDownButton);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var okButton = new Button { Content = "确定", IsDefault = true, MinWidth = 76, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 8, 0) };
        okButton.Click += Confirm_Click;
        buttons.Children.Add(okButton);
        buttons.Children.Add(new Button { Content = "取消", IsCancel = true, MinWidth = 76, Padding = new Thickness(10, 4, 10, 4) });

        var content = new DockPanel { Margin = new Thickness(14) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        content.Children.Add(buttons);
        var editor = new StackPanel();
        editor.Children.Add(new TextBlock { Text = "节点层级：", Margin = new Thickness(0, 0, 0, 4) });
        editor.Children.Add(_tree);
        editor.Children.Add(new TextBlock { Text = "节点文本（最多 64 个字符）：", Margin = new Thickness(0, 0, 0, 3) });
        editor.Children.Add(_nodeTextBox);
        editor.Children.Add(actions);
        editor.Children.Add(_validationText);
        editor.Children.Add(new TextBlock
        {
            Text = "选择节点后可添加子节点、改名、删除或调整同级顺序。",
            Foreground = System.Windows.Media.Brushes.Gray,
            TextWrapping = TextWrapping.Wrap,
        });
        content.Children.Add(editor);
        Content = content;
        RebuildTree();
    }

    private static Button CreateActionButton(string text, RoutedEventHandler handler)
    {
        var button = new Button { Content = text, Padding = new Thickness(7, 3, 7, 3), Margin = new Thickness(0, 0, 6, 6) };
        button.Click += handler;
        return button;
    }

    private static DesignerTreeNodeDefinition CloneNode(DesignerTreeNodeDefinition node) => new()
    {
        Text = node.Text ?? "",
        Children = (node.Children ?? new List<DesignerTreeNodeDefinition>()).Select(CloneNode).ToList(),
    };

    private DesignerTreeNodeDefinition? SelectedNode() => (_tree.SelectedItem as TreeViewItem)?.Tag as DesignerTreeNodeDefinition;

    private List<DesignerTreeNodeDefinition>? FindSiblings(DesignerTreeNodeDefinition? node, out int index)
    {
        if (node is null)
        {
            index = -1;
            return null;
        }
        if (FindIn(_roots, node, out List<DesignerTreeNodeDefinition>? siblings, out index)) return siblings;
        index = -1;
        return null;
    }

    private static bool FindIn(List<DesignerTreeNodeDefinition> nodes, DesignerTreeNodeDefinition target,
        out List<DesignerTreeNodeDefinition>? siblings, out int index)
    {
        index = nodes.IndexOf(target);
        if (index >= 0)
        {
            siblings = nodes;
            return true;
        }
        foreach (DesignerTreeNodeDefinition node in nodes)
        {
            if (FindIn(node.Children, target, out siblings, out index)) return true;
        }
        siblings = null;
        index = -1;
        return false;
    }

    private void RebuildTree(DesignerTreeNodeDefinition? select = null)
    {
        _tree.Items.Clear();
        foreach (DesignerTreeNodeDefinition root in _roots)
            _tree.Items.Add(CreateTreeItem(root));
        if (select is not null)
        {
            TreeViewItem? item = FindTreeItem(_tree.Items, select);
            if (item is not null)
            {
                item.IsSelected = true;
                item.BringIntoView();
            }
        }
    }

    private static TreeViewItem CreateTreeItem(DesignerTreeNodeDefinition node)
    {
        var item = new TreeViewItem { Header = node.Text, Tag = node };
        foreach (DesignerTreeNodeDefinition child in node.Children)
            item.Items.Add(CreateTreeItem(child));
        return item;
    }

    private static TreeViewItem? FindTreeItem(ItemCollection items, DesignerTreeNodeDefinition node)
    {
        foreach (TreeViewItem item in items)
        {
            if (ReferenceEquals(item.Tag, node)) return item;
            TreeViewItem? nested = FindTreeItem(item.Items, node);
            if (nested is not null) return nested;
        }
        return null;
    }

    private void Tree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        _nodeTextBox.Text = SelectedNode()?.Text ?? "";
        _validationText.Text = "";
    }

    private bool TryGetNodeText(out string text)
    {
        text = _nodeTextBox.Text.Trim();
        if (text.Length is > 0 and <= 64 && !text.Contains('\r') && !text.Contains('\n')) return true;
        _validationText.Text = "节点文本不能为空、不能超过 64 个字符或包含换行。";
        return false;
    }

    private void AddNode(DesignerTreeNodeDefinition? parent)
    {
        if (!TryGetNodeText(out string text)) return;
        if (CountNodes(_roots) >= MaximumNodes) { _validationText.Text = $"最多支持 {MaximumNodes} 个节点。"; return; }
        int newDepth = parent is null ? 1 : FindDepth(_roots, parent, 1) + 1;
        if (newDepth > MaximumDepth) { _validationText.Text = $"节点层级不能超过 {MaximumDepth} 层。"; return; }
        var node = new DesignerTreeNodeDefinition { Text = text };
        (parent?.Children ?? _roots).Add(node);
        RebuildTree(node);
        _validationText.Text = "";
    }

    private void RenameNode()
    {
        DesignerTreeNodeDefinition? node = SelectedNode();
        if (node is null) { _validationText.Text = "请先选择要改名的节点。"; return; }
        if (!TryGetNodeText(out string text)) return;
        node.Text = text;
        RebuildTree(node);
        _validationText.Text = "";
    }

    private void RemoveNode()
    {
        DesignerTreeNodeDefinition? node = SelectedNode();
        List<DesignerTreeNodeDefinition>? siblings = FindSiblings(node, out int index);
        if (siblings is null) { _validationText.Text = "请先选择要删除的节点。"; return; }
        siblings.RemoveAt(index);
        RebuildTree();
        _nodeTextBox.Clear();
        _validationText.Text = "";
    }

    private void MoveNode(int offset)
    {
        DesignerTreeNodeDefinition? node = SelectedNode();
        List<DesignerTreeNodeDefinition>? siblings = FindSiblings(node, out int index);
        int target = index + offset;
        if (siblings is null || target < 0 || target >= siblings.Count) return;
        siblings.RemoveAt(index);
        siblings.Insert(target, node!);
        RebuildTree(node);
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        int nodeCount = CountNodes(_roots);
        if (nodeCount > MaximumNodes || _roots.Any(root => GetMaximumDepth(root) > MaximumDepth))
        {
            _validationText.Text = $"树最多支持 {MaximumNodes} 个节点，最大深度为 {MaximumDepth} 层。";
            return;
        }
        if (_roots.Any(root => !ValidateNode(root)))
        {
            _validationText.Text = "所有节点文本必须非空、最多 64 个字符且不能包含换行。";
            return;
        }
        DialogResult = true;
    }

    private static int CountNodes(IEnumerable<DesignerTreeNodeDefinition> nodes) => nodes.Sum(node => 1 + CountNodes(node.Children));

    private static int FindDepth(IEnumerable<DesignerTreeNodeDefinition> nodes, DesignerTreeNodeDefinition target, int depth)
    {
        foreach (DesignerTreeNodeDefinition node in nodes)
        {
            if (ReferenceEquals(node, target)) return depth;
            int nestedDepth = FindDepth(node.Children, target, depth + 1);
            if (nestedDepth > 0) return nestedDepth;
        }
        return 0;
    }

    private static int GetMaximumDepth(DesignerTreeNodeDefinition node) => 1 + (node.Children.Count == 0 ? 0 : node.Children.Max(GetMaximumDepth));

    private static bool ValidateNode(DesignerTreeNodeDefinition node) =>
        node.Text is { Length: > 0 and <= 64 } && !node.Text.Contains('\r') && !node.Text.Contains('\n') && node.Children.All(ValidateNode);
}
