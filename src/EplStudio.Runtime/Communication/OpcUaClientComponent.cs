using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Opc.Ua;
using Opc.Ua.Client;
using Opc.Ua.Configuration;
using ISession = Opc.Ua.Client.ISession;

namespace EplStudio.Runtime.Communication;

public sealed class OpcUaClientComponent : IDisposable
{
    public const string PackageVersion = "1.5.378.182";
    public const string DemoServerEndpointUrl = "opc.tcp://127.0.0.1:4840";
    private readonly object _sync = new();
    private readonly Dictionary<string, (Opc.Ua.Client.Subscription Subscription, Opc.Ua.Client.MonitoredItem Item)> _subscriptions = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, OpcUaValueChangedEventArgs> _latestValues = new(StringComparer.Ordinal);
    private LoopbackOpcUaDemoServer? _demoServer;
    private Opc.Ua.Client.ISession? _session;
    private bool _disposed;

    public string EndpointUrl { get; set; } = "opc.tcp://127.0.0.1:4840";
    public int TimeoutMs { get; set; } = 5000;
    public bool UseSecurity { get; set; }
    public bool TrustServerCertificate { get; set; }
    public bool AllowWrites { get; set; }

    public event Action<OpcUaValueChangedEventArgs>? ValueChanged;

    public bool IsDemoServerRunning
    {
        get
        {
            lock (_sync) return _demoServer?.IsRunning == true;
        }
    }

    public bool IsConnected
    {
        get
        {
            lock (_sync) return _session?.Connected == true;
        }
    }

    public void Connect() => ConnectCore(new UserIdentity());

    public void Connect(string userName, string password)
    {
        if (string.IsNullOrWhiteSpace(userName))
            throw new ArgumentException("OPC UA 用户名不能为空。", nameof(userName));
        ArgumentNullException.ThrowIfNull(password);
        ConnectCore(new UserIdentity(userName, Encoding.UTF8.GetBytes(password)));
    }

    public void Disconnect()
    {
        lock (_sync)
        {
            if (_disposed) return;
            DisconnectCore();
        }
    }

    public void StartDemoServer()
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_demoServer?.IsRunning == true) return;
            _demoServer?.Dispose();
            _demoServer = new LoopbackOpcUaDemoServer();
            _demoServer.Start();
        }
    }

    public void StopDemoServer()
    {
        lock (_sync)
        {
            _demoServer?.Dispose();
            _demoServer = null;
        }
    }

    public object? ReadValue(string nodeId)
    {
        lock (_sync)
        {
            ISession session = GetSession();
            DataValue value = session.ReadValueAsync(ParseNodeId(nodeId)).GetAwaiter().GetResult();
            if (StatusCode.IsBad(value.StatusCode))
                throw new ServiceResultException(value.StatusCode, $"读取 OPC UA NodeId “{nodeId}”失败。");
            return value.Value;
        }
    }

    public IReadOnlyList<OpcUaNodeInfo> BrowseNodes(string nodeId)
    {
        lock (_sync)
        {
            ISession session = GetSession();
            NodeId startNode = ParseNodeId(nodeId);
            IReadOnlyList<ReferenceDescription> references = session.FetchReferencesAsync(startNode).GetAwaiter().GetResult();
            var nodes = new List<OpcUaNodeInfo>(references.Count);
            AddReferences(session, references, nodes);
            return nodes;
        }
    }

    public string BrowseNodeDescriptions(string nodeId) => string.Join(Environment.NewLine, BrowseNodes(nodeId)
        .Select(node => $"{node.NodeId} | {node.BrowseName} | {node.DisplayName} | {node.NodeClass}"));

    public void Subscribe(string nodeId, int samplingIntervalMs = 1000) => Subscribe(nodeId, null, samplingIntervalMs);

    public void Subscribe(string nodeId, Action<OpcUaValueChangedEventArgs>? callback, int samplingIntervalMs = 1000)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(samplingIntervalMs);
        lock (_sync)
        {
            ISession session = GetSession();
            NodeId parsedNodeId = ParseNodeId(nodeId);
            if (_subscriptions.ContainsKey(nodeId))
                throw new InvalidOperationException($"NodeId “{nodeId}”已经订阅。");

            var subscription = new Opc.Ua.Client.Subscription(session.DefaultSubscription)
            {
                PublishingInterval = samplingIntervalMs,
            };
            var item = new Opc.Ua.Client.MonitoredItem(subscription.DefaultItem)
            {
                StartNodeId = parsedNodeId,
                AttributeId = Attributes.Value,
                DisplayName = nodeId,
                SamplingInterval = samplingIntervalMs,
            };
            item.Notification += (_, _) =>
            {
                foreach (DataValue value in item.DequeueValues())
                {
                    var notification = new OpcUaValueChangedEventArgs(nodeId, value.Value, value.SourceTimestamp, value.StatusCode);
                    _latestValues[nodeId] = notification;
                    ValueChanged?.Invoke(notification);
                    callback?.Invoke(notification);
                }
            };
            subscription.AddItem(item);
            session.AddSubscription(subscription);
            try
            {
                subscription.CreateAsync().GetAwaiter().GetResult();
                _subscriptions.Add(nodeId, (subscription, item));
            }
            catch
            {
                session.RemoveSubscriptionAsync(subscription).GetAwaiter().GetResult();
                subscription.Dispose();
                throw;
            }
        }
    }

    public void SubscribeToControl(string nodeId, Action<OpcUaValueChangedEventArgs> callback, int samplingIntervalMs = 1000) =>
        Subscribe(nodeId, callback ?? throw new ArgumentNullException(nameof(callback)), samplingIntervalMs);

    public void Unsubscribe(string nodeId)
    {
        lock (_sync)
        {
            ISession session = GetSession();
            if (!_subscriptions.Remove(nodeId, out (Opc.Ua.Client.Subscription Subscription, Opc.Ua.Client.MonitoredItem Item) entry)) return;
            try
            {
                entry.Subscription.DeleteAsync(true).GetAwaiter().GetResult();
                session.RemoveSubscriptionAsync(entry.Subscription).GetAwaiter().GetResult();
            }
            finally
            {
                entry.Subscription.Dispose();
                _latestValues.TryRemove(nodeId, out _);
            }
        }
    }

    public OpcUaValueChangedEventArgs? GetLatestValue(string nodeId) =>
        _latestValues.TryGetValue(nodeId, out OpcUaValueChangedEventArgs? value) ? value : null;

    public bool ReadBool(string nodeId) => Convert.ToBoolean(ReadValue(nodeId), System.Globalization.CultureInfo.InvariantCulture);
    public sbyte ReadSByte(string nodeId) => Convert.ToSByte(ReadValue(nodeId), System.Globalization.CultureInfo.InvariantCulture);
    public byte ReadByte(string nodeId) => Convert.ToByte(ReadValue(nodeId), System.Globalization.CultureInfo.InvariantCulture);
    public short ReadInt16(string nodeId) => Convert.ToInt16(ReadValue(nodeId), System.Globalization.CultureInfo.InvariantCulture);
    public ushort ReadUInt16(string nodeId) => Convert.ToUInt16(ReadValue(nodeId), System.Globalization.CultureInfo.InvariantCulture);
    public int ReadInt32(string nodeId) => Convert.ToInt32(ReadValue(nodeId), System.Globalization.CultureInfo.InvariantCulture);
    public uint ReadUInt32(string nodeId) => Convert.ToUInt32(ReadValue(nodeId), System.Globalization.CultureInfo.InvariantCulture);
    public long ReadInt64(string nodeId) => Convert.ToInt64(ReadValue(nodeId), System.Globalization.CultureInfo.InvariantCulture);
    public ulong ReadUInt64(string nodeId) => Convert.ToUInt64(ReadValue(nodeId), System.Globalization.CultureInfo.InvariantCulture);
    public float ReadFloat(string nodeId) => Convert.ToSingle(ReadValue(nodeId), System.Globalization.CultureInfo.InvariantCulture);
    public double ReadDouble(string nodeId) => Convert.ToDouble(ReadValue(nodeId), System.Globalization.CultureInfo.InvariantCulture);
    public string ReadString(string nodeId) => Convert.ToString(ReadValue(nodeId), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;

    public void WriteValue(string nodeId, object? value)
    {
        lock (_sync)
        {
            if (!AllowWrites)
                throw new InvalidOperationException("OPC UA 写入默认已禁用；请显式将 AllowWrites 设为 true 后再写入 PLC。");
            ISession session = GetSession();
            var writeValue = new WriteValue
            {
                NodeId = ParseNodeId(nodeId),
                AttributeId = Attributes.Value,
                Value = new DataValue(new Variant(value)),
            };
            WriteResponse response = session.WriteAsync(null, new WriteValueCollection { writeValue }, CancellationToken.None).GetAwaiter().GetResult();
            StatusCodeCollection results = response.Results;
            if (results.Count != 1 || StatusCode.IsBad(results[0]))
            {
                StatusCode status = results.Count == 1 ? results[0] : StatusCodes.BadUnexpectedError;
                throw new ServiceResultException(status, $"写入 OPC UA NodeId “{nodeId}”失败。");
            }
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            DisconnectCore();
            _demoServer?.Dispose();
            _demoServer = null;
            _disposed = true;
        }
    }

    private void ConnectCore(IUserIdentity identity)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ValidateConfiguration();
            DisconnectCore();

            ApplicationConfiguration configuration = CreateConfiguration();
            configuration.ValidateAsync(ApplicationType.Client).GetAwaiter().GetResult();
            configuration.CertificateValidator.CertificateValidation += ValidateServerCertificate;
            var application = new ApplicationInstance(new OpcUaTelemetryContext())
            {
                ApplicationName = configuration.ApplicationName,
                ApplicationType = ApplicationType.Client,
                ApplicationConfiguration = configuration,
            };
            application.CheckApplicationInstanceCertificatesAsync(false).GetAwaiter().GetResult();

            ITelemetryContext telemetryContext = new OpcUaTelemetryContext();
            EndpointDescription endpointDescription = CoreClientUtils.SelectEndpointAsync(
                configuration, EndpointUrl, UseSecurity, TimeoutMs, telemetryContext).GetAwaiter().GetResult()
                ?? throw new InvalidOperationException($"Could not select OPC UA endpoint '{EndpointUrl}'.");
            var endpoint = new ConfiguredEndpoint(null, endpointDescription, EndpointConfiguration.Create(configuration));
            _session = new DefaultSessionFactory(telemetryContext).CreateAsync(
                configuration,
                endpoint,
                updateBeforeConnect: false,
                checkDomain: false,
                sessionName: configuration.ApplicationName,
                sessionTimeout: (uint)TimeoutMs,
                identity: identity,
                preferredLocales: null).GetAwaiter().GetResult();
        }
    }

    private ApplicationConfiguration CreateConfiguration()
    {
        string pkiRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EplStudio", "OpcUa", "pki");
        string certificateStore = Path.Combine(pkiRoot, "own");
        string trustedStore = Path.Combine(pkiRoot, "trusted");
        string issuerStore = Path.Combine(pkiRoot, "issuer");
        string rejectedStore = Path.Combine(pkiRoot, "rejected");
        Directory.CreateDirectory(certificateStore);
        Directory.CreateDirectory(trustedStore);
        Directory.CreateDirectory(issuerStore);
        Directory.CreateDirectory(rejectedStore);

        return new ApplicationConfiguration
        {
            ApplicationName = "EplStudio OPC UA Client",
            ApplicationUri = $"urn:{Dns.GetHostName()}:EplStudio:OpcUaClient",
            ProductUri = "urn:EplStudio:OpcUaClient",
            ApplicationType = ApplicationType.Client,
            SecurityConfiguration = new SecurityConfiguration
            {
                ApplicationCertificate = new CertificateIdentifier
                {
                    StoreType = CertificateStoreType.Directory,
                    StorePath = certificateStore,
                    SubjectName = "CN=EplStudio OPC UA Client",
                },
                TrustedPeerCertificates = new CertificateTrustList { StoreType = CertificateStoreType.Directory, StorePath = trustedStore },
                TrustedIssuerCertificates = new CertificateTrustList { StoreType = CertificateStoreType.Directory, StorePath = issuerStore },
                RejectedCertificateStore = new CertificateStoreIdentifier { StoreType = CertificateStoreType.Directory, StorePath = rejectedStore },
                AutoAcceptUntrustedCertificates = false,
                AddAppCertToTrustedStore = true,
            },
            TransportConfigurations = new TransportConfigurationCollection(),
            TransportQuotas = new TransportQuotas { OperationTimeout = TimeoutMs },
            ClientConfiguration = new ClientConfiguration { DefaultSessionTimeout = TimeoutMs },
        };
    }

    private void ValidateServerCertificate(CertificateValidator sender, CertificateValidationEventArgs e)
    {
        if (TrustServerCertificate && e.Error.StatusCode == StatusCodes.BadCertificateUntrusted)
            e.Accept = true;
    }

    private void ValidateConfiguration()
    {
        if (!Uri.TryCreate(EndpointUrl, UriKind.Absolute, out Uri? endpoint) || endpoint.Scheme is not ("opc.tcp" or "https"))
            throw new ArgumentException("OPC UA 端点必须是有效的 opc.tcp:// 或 https:// URL。", nameof(EndpointUrl));
        if (TimeoutMs is < 100 or > 60000)
            throw new ArgumentOutOfRangeException(nameof(TimeoutMs), "OPC UA 超时必须在 100 到 60000 毫秒之间。");
    }

    private Opc.Ua.Client.ISession GetSession()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _session?.Connected == true
            ? _session
            : throw new InvalidOperationException("OPC UA 客户端尚未连接，请先调用 Connect()。");
    }

    private static NodeId ParseNodeId(string nodeId)
    {
        if (string.IsNullOrWhiteSpace(nodeId))
            throw new ArgumentException("OPC UA NodeId 不能为空。", nameof(nodeId));
        try
        {
            return NodeId.Parse(nodeId);
        }
        catch (Exception ex) when (ex is FormatException or ServiceResultException)
        {
            throw new ArgumentException($"无效的 OPC UA NodeId：{nodeId}", nameof(nodeId), ex);
        }
    }

    private void DisconnectCore()
    {
        Opc.Ua.Client.ISession? session = _session;
        _session = null;
        if (session is null) return;
        foreach ((Opc.Ua.Client.Subscription subscription, _) in _subscriptions.Values)
        {
            try
            {
                subscription.DeleteAsync(true).GetAwaiter().GetResult();
            }
            catch
            {
                // The session may already be closing; still dispose every local subscription.
            }
            finally
            {
                subscription.Dispose();
            }
        }
        _subscriptions.Clear();
        _latestValues.Clear();
        try
        {
            session.CloseAsync().GetAwaiter().GetResult();
        }
        finally
        {
            session.Dispose();
        }
    }

    private static void AddReferences(Opc.Ua.Client.ISession session, IEnumerable<ReferenceDescription>? references, ICollection<OpcUaNodeInfo> nodes)
    {
        if (references is null) return;
        foreach (ReferenceDescription reference in references)
        {
            NodeId? nodeId = ExpandedNodeId.ToNodeId(reference.NodeId, session.NamespaceUris);
            if (nodeId is null) continue;
            nodes.Add(new OpcUaNodeInfo(nodeId.ToString(), reference.BrowseName.Name ?? string.Empty,
                reference.DisplayName.Text ?? string.Empty, reference.NodeClass.ToString()));
        }
    }
}

public sealed record OpcUaNodeInfo(string NodeId, string BrowseName, string DisplayName, string NodeClass);

public sealed record OpcUaValueChangedEventArgs(string NodeId, object? Value, DateTime SourceTimestamp, StatusCode StatusCode);
