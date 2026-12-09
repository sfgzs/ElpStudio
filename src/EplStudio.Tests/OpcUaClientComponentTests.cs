using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class OpcUaClientComponentTests
{
    [Fact]
    public void WritesAreDisabledByDefaultAndRejectedBeforeConnecting()
    {
        using var client = new OpcUaClientComponent();

        Assert.False(client.AllowWrites);
        Assert.False(client.UseSecurity);
        Assert.False(client.TrustServerCertificate);
        Assert.False(client.IsConnected);
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => client.WriteValue("ns=3;s=DataBlock.Enable", true));
        Assert.Contains("AllowWrites", exception.Message);
        Assert.False(client.IsConnected);
    }

    [Fact]
    public void BrowseAndSubscriptionRequireAnExplicitConnection()
    {
        using var client = new OpcUaClientComponent();

        Assert.Throws<InvalidOperationException>(() => client.BrowseNodes("ns=3;s=DataBlock"));
        Assert.Throws<InvalidOperationException>(() => client.Subscribe("ns=3;s=DataBlock.Enable"));
        Assert.Throws<InvalidOperationException>(() => client.Unsubscribe("ns=3;s=DataBlock.Enable"));
        Assert.Null(client.GetLatestValue("ns=3;s=DataBlock.Enable"));
        Assert.False(client.IsConnected);
    }

    [Fact]
    public void SubscribeRejectsInvalidSamplingIntervalsBeforeConnecting()
    {
        using var client = new OpcUaClientComponent();

        Assert.Throws<ArgumentOutOfRangeException>(() => client.Subscribe("ns=3;s=DataBlock.Enable", 0));
        Assert.False(client.IsConnected);
    }

    [Theory]
    [InlineData("http://127.0.0.1:4840")]
    [InlineData("not-a-url")]
    public void ConnectRejectsUnsupportedOrInvalidEndpoint(string endpointUrl)
    {
        using var client = new OpcUaClientComponent { EndpointUrl = endpointUrl };

        Assert.Throws<ArgumentException>(() => client.Connect());
        Assert.False(client.IsConnected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    [InlineData(60001)]
    public void ConnectRejectsTimeoutOutsideSupportedRange(int timeoutMs)
    {
        using var client = new OpcUaClientComponent { TimeoutMs = timeoutMs };

        Assert.Throws<ArgumentOutOfRangeException>(() => client.Connect());
        Assert.False(client.IsConnected);
    }
}
