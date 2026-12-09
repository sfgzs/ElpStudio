namespace EplStudio.Runtime;

public sealed class FileWatcherComponent : IDisposable
{
    private readonly object _sync = new();
    private FileSystemWatcher? _watcher;
    private bool _disposed;
    private string _directoryPath;
    private string _filter;
    private bool _includeSubdirectories;
    private string _lastPath = "";
    private string _lastChangeType = "";

    public FileWatcherComponent(string directoryPath, string filter = "*.*", bool includeSubdirectories = false)
    {
        _directoryPath = ValidateDirectoryPath(directoryPath);
        _filter = ValidateFilter(filter);
        _includeSubdirectories = includeSubdirectories;
    }

    public event EventHandler? Changed;

    public string DirectoryPath
    {
        get { lock (_sync) return _directoryPath; }
        set
        {
            string normalized = ValidateDirectoryPath(value);
            lock (_sync)
            {
                ThrowIfDisposed();
                ThrowIfRunning();
                _directoryPath = normalized;
            }
        }
    }

    public string Filter
    {
        get { lock (_sync) return _filter; }
        set
        {
            string validated = ValidateFilter(value);
            lock (_sync)
            {
                ThrowIfDisposed();
                ThrowIfRunning();
                _filter = validated;
            }
        }
    }

    public bool IncludeSubdirectories
    {
        get { lock (_sync) return _includeSubdirectories; }
        set
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                ThrowIfRunning();
                _includeSubdirectories = value;
            }
        }
    }

    public bool IsRunning
    {
        get { lock (_sync) return _watcher is not null; }
    }

    public string LastPath
    {
        get { lock (_sync) return _lastPath; }
    }

    public string LastChangeType
    {
        get { lock (_sync) return _lastChangeType; }
    }

    public void Start()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_watcher is not null) return;
            if (!Directory.Exists(_directoryPath))
                throw new DirectoryNotFoundException($"文件监视器目录不存在：{_directoryPath}");

            var watcher = new FileSystemWatcher(_directoryPath, _filter)
            {
                IncludeSubdirectories = _includeSubdirectories,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
            };
            watcher.Changed += OnChanged;
            watcher.Created += OnChanged;
            watcher.Deleted += OnChanged;
            watcher.Renamed += OnRenamed;
            watcher.EnableRaisingEvents = true;
            _watcher = watcher;
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            StopWatcher();
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            StopWatcher();
            _disposed = true;
        }
    }

    private void OnChanged(object sender, FileSystemEventArgs e) => PublishChange(e.FullPath, e.ChangeType.ToString());

    private void OnRenamed(object sender, RenamedEventArgs e) => PublishChange(e.FullPath, e.ChangeType.ToString());

    private void PublishChange(string path, string changeType)
    {
        lock (_sync)
        {
            if (_disposed) return;
            _lastPath = path;
            _lastChangeType = changeType;
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void StopWatcher()
    {
        if (_watcher is null) return;
        _watcher.EnableRaisingEvents = false;
        _watcher.Changed -= OnChanged;
        _watcher.Created -= OnChanged;
        _watcher.Deleted -= OnChanged;
        _watcher.Renamed -= OnRenamed;
        _watcher.Dispose();
        _watcher = null;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private void ThrowIfRunning()
    {
        if (_watcher is not null)
            throw new InvalidOperationException("文件监视器运行时不能修改配置，请先调用 Stop()。");
    }

    private static string ValidateDirectoryPath(string directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
            throw new ArgumentException("文件监视器目录不能为空。", nameof(directoryPath));
        return Path.GetFullPath(directoryPath);
    }

    private static string ValidateFilter(string filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
            throw new ArgumentException("文件监视器筛选模式不能为空。", nameof(filter));
        return filter;
    }
}
