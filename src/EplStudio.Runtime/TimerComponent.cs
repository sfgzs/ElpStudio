namespace EplStudio.Runtime;

public sealed class TimerComponent : IDisposable
{
    private readonly object _sync = new();
    private System.Threading.Timer? _timer;
    private int _intervalMs;
    private int _callbackActive;
    private bool _disposed;

    public TimerComponent(int intervalMs = 1000)
    {
        ValidateInterval(intervalMs);
        _intervalMs = intervalMs;
    }

    public event EventHandler? Tick;

    public int IntervalMs
    {
        get
        {
            lock (_sync) return _intervalMs;
        }
        set
        {
            ValidateInterval(value);
            lock (_sync)
            {
                ThrowIfDisposed();
                _intervalMs = value;
                _timer?.Change(value, value);
            }
        }
    }

    public bool IsEnabled
    {
        get
        {
            lock (_sync) return _timer is not null;
        }
    }

    public void Start()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            _timer ??= new System.Threading.Timer(OnTimer, null, _intervalMs, _intervalMs);
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            _timer?.Dispose();
            _timer = null;
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            _timer?.Dispose();
            _timer = null;
        }
    }

    private void OnTimer(object? state)
    {
        if (Interlocked.Exchange(ref _callbackActive, 1) != 0) return;
        try
        {
            lock (_sync)
            {
                if (_disposed || _timer is null) return;
            }
            Tick?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            Volatile.Write(ref _callbackActive, 0);
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private static void ValidateInterval(int intervalMs)
    {
        if (intervalMs is < 1 or > 86_400_000)
            throw new ArgumentOutOfRangeException(nameof(intervalMs), intervalMs, "定时器间隔必须在 1 到 86400000 毫秒之间。");
    }
}
