using System.Net;
using Opc.Ua;
using Opc.Ua.Configuration;
using Opc.Ua.Server;

namespace EplStudio.Runtime.Communication;

internal sealed class LoopbackOpcUaDemoServer : IDisposable
{
    public const string EndpointUrl = "opc.tcp://127.0.0.1:4840";
    private const string NamespaceUri = "urn:EplStudio:OpcUaDemo";
    private SimulatedServer? _server;
    private ApplicationInstance? _application;
    private Timer? _updateTimer;
    private bool _disposed;

    public bool IsRunning => _server is not null;

    public void Start() => StartAsync().GetAwaiter().GetResult();

    private async Task StartAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsRunning) return;

        ApplicationConfiguration configuration = CreateConfiguration();
        await configuration.ValidateAsync(ApplicationType.Server).ConfigureAwait(false);
        var server = new SimulatedServer();
        var application = new ApplicationInstance(new OpcUaTelemetryContext())
        {
            ApplicationName = "EplStudio OPC UA Loopback Demo Server",
            ApplicationType = ApplicationType.Server,
            ApplicationConfiguration = configuration,
        };
        try
        {
            await application.CheckApplicationInstanceCertificatesAsync(false).ConfigureAwait(false);
            await application.StartAsync(server).ConfigureAwait(false);
            _server = server;
            _application = application;
            _updateTimer = new Timer(_ => server.NodeManager?.AdvanceTemperature(), null, 1000, 1000);
        }
        catch
        {
            server.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _updateTimer?.Dispose();
        _updateTimer = null;
        SimulatedServer? server = _server;
        ApplicationInstance? application = _application;
        _server = null;
        _application = null;
        if (application is not null)
            application.StopAsync().GetAwaiter().GetResult();
        server?.Dispose();
    }

    private static ApplicationConfiguration CreateConfiguration()
    {
        string pkiRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EplStudio", "OpcUaDemo", "pki");
        string own = Path.Combine(pkiRoot, "own");
        string trusted = Path.Combine(pkiRoot, "trusted");
        string issuer = Path.Combine(pkiRoot, "issuer");
        string rejected = Path.Combine(pkiRoot, "rejected");
        Directory.CreateDirectory(own);
        Directory.CreateDirectory(trusted);
        Directory.CreateDirectory(issuer);
        Directory.CreateDirectory(rejected);

        return new ApplicationConfiguration
        {
            ApplicationName = "EplStudio OPC UA Loopback Demo Server",
            ApplicationUri = $"urn:{Dns.GetHostName()}:EplStudio:OpcUaDemoServer",
            ProductUri = "urn:EplStudio:OpcUaDemoServer",
            ApplicationType = ApplicationType.Server,
            SecurityConfiguration = new SecurityConfiguration
            {
                ApplicationCertificate = new CertificateIdentifier
                {
                    StoreType = CertificateStoreType.Directory,
                    StorePath = own,
                    SubjectName = "CN=EplStudio OPC UA Loopback Demo Server",
                },
                TrustedPeerCertificates = new CertificateTrustList { StoreType = CertificateStoreType.Directory, StorePath = trusted },
                TrustedIssuerCertificates = new CertificateTrustList { StoreType = CertificateStoreType.Directory, StorePath = issuer },
                RejectedCertificateStore = new CertificateStoreIdentifier { StoreType = CertificateStoreType.Directory, StorePath = rejected },
                AutoAcceptUntrustedCertificates = false,
                AddAppCertToTrustedStore = true,
            },
            TransportConfigurations = new TransportConfigurationCollection(),
            TransportQuotas = new TransportQuotas { OperationTimeout = 5000 },
            ServerConfiguration = new ServerConfiguration
            {
                BaseAddresses = new StringCollection { EndpointUrl },
                SecurityPolicies = new ServerSecurityPolicyCollection
                {
                    new() { SecurityMode = MessageSecurityMode.None, SecurityPolicyUri = SecurityPolicies.None },
                },
                UserTokenPolicies = new UserTokenPolicyCollection { new(UserTokenType.Anonymous) },
            },
        };
    }

    private sealed class SimulatedServer : StandardServer
    {
        public DemoNodeManager? NodeManager { get; private set; }

        protected override MasterNodeManager CreateMasterNodeManager(IServerInternal server, ApplicationConfiguration configuration)
        {
            NodeManager = new DemoNodeManager(server, NamespaceUri);
            return new MasterNodeManager(server, configuration, null, new INodeManager[] { NodeManager });
        }
    }

    private sealed class DemoNodeManager : CustomNodeManager2
    {
        private readonly ISystemContext _context;
        private BaseDataVariableState? _temperature;
        private double _temperatureValue = 21.5;
        private ushort _namespaceIndex;

        public DemoNodeManager(IServerInternal server, string namespaceUri) : base(server, new[] { namespaceUri })
        {
            _context = SystemContext;
        }

        public override void CreateAddressSpace(IDictionary<NodeId, IList<IReference>> externalReferences)
        {
            base.CreateAddressSpace(externalReferences);
            _namespaceIndex = NamespaceIndex;
            var folder = new FolderState(null)
            {
                NodeId = new NodeId("Demo", _namespaceIndex),
                BrowseName = new QualifiedName("Demo", _namespaceIndex),
                DisplayName = "Demo",
                TypeDefinitionId = ObjectTypeIds.FolderType,
            };
            folder.AddReference(ReferenceTypeIds.Organizes, true, ObjectIds.ObjectsFolder);
            if (!externalReferences.TryGetValue(ObjectIds.ObjectsFolder, out IList<IReference>? references))
                externalReferences[ObjectIds.ObjectsFolder] = references = new List<IReference>();
            references.Add(new NodeStateReference(ReferenceTypeIds.Organizes, false, folder.NodeId));

            var counter = new BaseDataVariableState(folder)
            {
                NodeId = new NodeId("Counter", _namespaceIndex),
                BrowseName = new QualifiedName("Counter", _namespaceIndex),
                DisplayName = "Writable Counter",
                TypeDefinitionId = VariableTypeIds.BaseDataVariableType,
                DataType = DataTypeIds.Int32,
                ValueRank = ValueRanks.Scalar,
                AccessLevel = AccessLevels.CurrentReadOrWrite,
                UserAccessLevel = AccessLevels.CurrentReadOrWrite,
                Value = 0,
                StatusCode = StatusCodes.Good,
                Timestamp = DateTime.UtcNow,
            };
            folder.AddChild(counter);

            _temperature = new BaseDataVariableState(folder)
            {
                NodeId = new NodeId("Temperature", _namespaceIndex),
                BrowseName = new QualifiedName("Temperature", _namespaceIndex),
                DisplayName = "Changing Temperature",
                TypeDefinitionId = VariableTypeIds.BaseDataVariableType,
                DataType = DataTypeIds.Double,
                ValueRank = ValueRanks.Scalar,
                AccessLevel = AccessLevels.CurrentRead,
                UserAccessLevel = AccessLevels.CurrentRead,
                Value = _temperatureValue,
                StatusCode = StatusCodes.Good,
                Timestamp = DateTime.UtcNow,
            };
            folder.AddChild(_temperature);
            AddPredefinedNode(SystemContext, folder);
        }

        public void AdvanceTemperature()
        {
            lock (Lock)
            {
                if (_temperature is null || _context is null) return;
                _temperatureValue = _temperatureValue >= 25 ? 20 : _temperatureValue + 0.5;
                _temperature.Value = _temperatureValue;
                _temperature.Timestamp = DateTime.UtcNow;
                _temperature.ClearChangeMasks(_context, false);
            }
        }
    }
}

internal sealed class OpcUaTelemetryContext : TelemetryContextBase
{
    public OpcUaTelemetryContext()
        : base(Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance)
    {
    }
}
