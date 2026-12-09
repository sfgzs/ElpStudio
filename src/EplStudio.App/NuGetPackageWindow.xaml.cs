using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using EplStudio.Language.Compiler;

namespace EplStudio.App;

internal sealed record NuGetPackageSearchResult(string Id, string Version, string Description);

public partial class NuGetPackageWindow : Window
{
    private static readonly HttpClient HttpClient = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly ObservableCollection<NuGetPackageReference> _packages;
    private readonly ObservableCollection<NuGetPackageSearchResult> _searchResults = new();

    public NuGetPackageWindow(IEnumerable<NuGetPackageReference> packages, string storageDescription = "project.json")
    {
        InitializeComponent();
        StorageHintText.Text = storageDescription;
        _packages = new ObservableCollection<NuGetPackageReference>(packages
            .GroupBy(package => package.Id, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.Last())
            .OrderBy(package => package.Id, StringComparer.OrdinalIgnoreCase));
        SearchResultsGrid.ItemsSource = _searchResults;
        InstalledPackagesGrid.ItemsSource = _packages;
        StatusText.Text = "搜索源：nuget.org";
    }

    public IReadOnlyList<NuGetPackageReference> Packages => _packages.ToArray();

    private async void Search_Click(object sender, RoutedEventArgs e) => await SearchPackagesAsync();

    private async void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await SearchPackagesAsync();
    }

    private async Task SearchPackagesAsync()
    {
        string query = SearchBox.Text.Trim();
        if (query.Length < 2)
        {
            StatusText.Text = "请输入至少两个字符。";
            return;
        }

        StatusText.Text = "正在搜索 nuget.org…";
        try
        {
            string url = "https://azuresearch-usnc.nuget.org/query?q=" + Uri.EscapeDataString(query) + "&take=30&prerelease=false";
            using HttpResponseMessage response = await HttpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();
            await using Stream stream = await response.Content.ReadAsStreamAsync();
            using JsonDocument document = await JsonDocument.ParseAsync(stream);
            var results = new List<NuGetPackageSearchResult>();
            foreach (JsonElement item in document.RootElement.GetProperty("data").EnumerateArray())
            {
                if (!item.TryGetProperty("id", out JsonElement idElement) ||
                    !item.TryGetProperty("version", out JsonElement versionElement)) continue;
                string id = idElement.GetString() ?? "";
                string version = versionElement.GetString() ?? "";
                if (id.Length == 0 || version.Length == 0) continue;
                string description = item.TryGetProperty("description", out JsonElement descriptionElement)
                    ? descriptionElement.GetString() ?? ""
                    : "";
                results.Add(new NuGetPackageSearchResult(id, version, description));
            }
            _searchResults.Clear();
            foreach (NuGetPackageSearchResult result in results) _searchResults.Add(result);
            StatusText.Text = results.Count == 0 ? "没有找到匹配的包。" : $"找到 {results.Count} 个包。";
            if (results.Count > 0) SearchResultsGrid.SelectedIndex = 0;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or KeyNotFoundException)
        {
            StatusText.Text = $"NuGet 搜索失败：{ex.Message}";
        }
    }

    private void SearchResultsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SearchResultsGrid.SelectedItem is not NuGetPackageSearchResult result) return;
        VersionBox.Text = result.Version;
    }

    private void AddPackage_Click(object sender, RoutedEventArgs e)
    {
        if (SearchResultsGrid.SelectedItem is not NuGetPackageSearchResult selected)
        {
            StatusText.Text = "请先从搜索结果中选择一个包。";
            return;
        }
        string version = VersionBox.Text.Trim();
        if (!Regex.IsMatch(version, @"^[0-9A-Za-z][0-9A-Za-z.+-]*$"))
        {
            StatusText.Text = "请输入有效的稳定版本号。";
            return;
        }
        int index = -1;
        for (int i = 0; i < _packages.Count; i++)
            if (string.Equals(_packages[i].Id, selected.Id, StringComparison.OrdinalIgnoreCase)) { index = i; break; }
        var package = new NuGetPackageReference(selected.Id, version);
        if (index >= 0) _packages[index] = package;
        else _packages.Add(package);
        StatusText.Text = $"已加入 {selected.Id} {version}；点击“应用”保存项目更改。";
    }

    private void RemovePackage_Click(object sender, RoutedEventArgs e)
    {
        if (InstalledPackagesGrid.SelectedItem is NuGetPackageReference package)
        {
            _packages.Remove(package);
            StatusText.Text = $"已移除 {package.Id}；点击“应用”保存项目更改。";
        }
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}
