using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace EplStudio.Update;

/// <summary>
/// 访问 GitHub Releases API 并下载更新包。注入 HttpClient 便于单测；
/// 未认证请求受 GitHub 每小时 60 次限制，检查更新属于低频操作，足够使用。
/// </summary>
public sealed class GitHubUpdateClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly bool _ownsClient;

    public GitHubUpdateClient(HttpClient? httpClient = null)
    {
        if (httpClient is null)
        {
            _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            _ownsClient = true;
        }
        else
        {
            _httpClient = httpClient;
            _ownsClient = false;
        }
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("EplStudio-Updater/1.0");
        _httpClient.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
    }

    /// <summary>获取最新发布信息；HTTP 层错误转换成可展示的原因。</summary>
    public async Task<IReadOnlyList<UpdateRelease>> GetReleasesAsync(string url, CancellationToken cancellationToken = default)
    {
        string json;
        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new UpdateSourceException("找不到该 GitHub 仓库或还没有任何 Release。");
            if (response.StatusCode == HttpStatusCode.Forbidden)
                throw new UpdateSourceException("GitHub 拒绝了本次请求（可能是未认证访问频率超限，请稍后再试）。");
            response.EnsureSuccessStatusCode();
            json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (UpdateSourceException) { throw; }
        catch (TaskCanceledException ex) when (ex is not OperationCanceledException)
        {
            throw new UpdateSourceException("连接更新服务器超时，请检查网络后重试。", ex);
        }
        catch (OperationCanceledException) { throw; }
        catch (HttpRequestException ex)
        {
            throw new UpdateSourceException($"无法连接更新服务器：{ex.Message}", ex);
        }
        return UpdateRules.ParseReleases(json);
    }

    /// <summary>下载更新包到指定路径；返回实际字节数。</summary>
    public async Task<long> DownloadAsync(UpdateAsset asset, string destination,
        IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        string? directory = Path.GetDirectoryName(destination);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        string temp = destination + ".part";
        try
        {
            using (HttpResponseMessage response = await _httpClient.GetAsync(
                       asset.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                long? total = response.Content.Headers.ContentLength ?? (asset.Size > 0 ? asset.Size : null);
                await using Stream source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                await using FileStream target = new(temp, FileMode.Create, FileAccess.Write, FileShare.None,
                    81920, useAsync: true);
                var buffer = new byte[81920];
                long written = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    written += read;
                    if (total.HasValue && total.Value > 0)
                        progress?.Report(Math.Min(1.0, (double)written / total.Value));
                }
                if (total.HasValue && written < total.Value)
                    throw new UpdateSourceException($"下载不完整：期望 {total.Value} 字节，实际 {written} 字节。");
            }
            File.Move(temp, destination, overwrite: true);
            return new FileInfo(destination).Length;
        }
        catch (UpdateSourceException) { throw; }
        catch (OperationCanceledException) { throw; }
        catch (HttpRequestException ex)
        {
            throw new UpdateSourceException($"下载更新包失败：{ex.Message}", ex);
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { /* 清理失败可忽略 */ }
        }
    }

    public void Dispose()
    {
        if (_ownsClient) _httpClient.Dispose();
    }
}
