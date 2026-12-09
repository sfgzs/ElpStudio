using EplStudio.Runtime.Communication;
using Opc.Ua;
using Xunit;

namespace EplStudio.Tests;

public sealed class OpcUaDemoServerTests
{
    [Fact]
    public async Task ExplicitLoopbackServerSupportsBrowseReadWriteAndChangingValueSubscription()
    {
        using var client = new OpcUaClientComponent
        {
            EndpointUrl = OpcUaClientComponent.DemoServerEndpointUrl,
        };

        Assert.False(client.IsDemoServerRunning);
        Assert.False(client.IsConnected);
        Assert.False(client.AllowWrites);
        Assert.False(client.TrustServerCertificate);

        client.StartDemoServer();
        Assert.True(client.IsDemoServerRunning);
        client.StartDemoServer();
        client.Connect();

        OpcUaNodeInfo demoFolder = Assert.Single(client.BrowseNodes("i=85"), node => node.BrowseName == "Demo");
        IReadOnlyList<OpcUaNodeInfo> values = client.BrowseNodes(demoFolder.NodeId);
        OpcUaNodeInfo counter = Assert.Single(values, node => node.BrowseName == "Counter");
        OpcUaNodeInfo temperature = Assert.Single(values, node => node.BrowseName == "Temperature");

        Assert.Equal(0, client.ReadInt32(counter.NodeId));
        Assert.Throws<InvalidOperationException>(() => client.WriteValue(counter.NodeId, 42));
        client.AllowWrites = true;
        client.WriteValue(counter.NodeId, 42);
        Assert.Equal(42, client.ReadInt32(counter.NodeId));

        var changed = new TaskCompletionSource<OpcUaValueChangedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.SubscribeToControl(temperature.NodeId, value => changed.TrySetResult(value), 200);
        OpcUaValueChangedEventArgs notification = await changed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(temperature.NodeId, notification.NodeId);
        Assert.IsType<double>(notification.Value);
        Assert.True(StatusCode.IsGood(notification.StatusCode));

        client.Unsubscribe(temperature.NodeId);
        client.Disconnect();
        client.StopDemoServer();
        Assert.False(client.IsDemoServerRunning);
        Assert.False(client.IsConnected);
    }
}
