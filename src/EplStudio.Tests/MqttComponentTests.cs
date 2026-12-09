using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using EplStudio.Runtime;
using Xunit;

namespace EplStudio.Tests;

public sealed class MqttComponentTests
{
    [Fact]
    public void EmbeddedBrokerSupportsPublishSubscribeAndRpcRoundTrip()
    {
        int port = GetFreePort();
        using var broker = NewComponent("Server", port, "broker");
        using var client = NewComponent("Client", port, "client");
        using var rpcServer = NewComponent("Client", port, "rpc-server");
        using var received = new ManualResetEventSlim();

        broker.Open();
        client.Open();
        rpcServer.Open();
        client.Subscribe("test/events/#");
        client.MessageReceived += (_, _) => received.Set();
        rpcServer.MessageReceived += (_, _) =>
        {
            if (rpcServer.LastRpcMethod == "echo")
                rpcServer.ReplyRpc(rpcServer.LastRpcRequestId, "reply:" + rpcServer.LastRpcPayload);
        };
        rpcServer.EnableRpcServer();

        client.Publish("test/events/line1", "machine-ready");
        Assert.True(received.Wait(TimeSpan.FromSeconds(3)));
        Assert.Equal("test/events/line1", client.LastTopic);
        Assert.Equal("machine-ready", client.LastPayload);
        Assert.Equal("reply:request-body", client.RequestRpc("echo", "request-body"));
    }

    [Fact]
    public void FileMessagesAreSavedInsideTheChosenDirectoryWithoutOverwriting()
    {
        int port = GetFreePort();
        string workingDirectory = Path.Combine(Path.GetTempPath(), "epl-mqtt-test-" + Guid.NewGuid().ToString("N"));
        string receiveDirectory = Path.Combine(workingDirectory, "received");
        Directory.CreateDirectory(workingDirectory);
        string source = Path.Combine(workingDirectory, "sample.bin");
        byte[] expected = { 0, 1, 2, 128, 255 };
        File.WriteAllBytes(source, expected);

        try
        {
            using var broker = NewComponent("Server", port, "broker");
            using var sender = NewComponent("Client", port, "sender");
            using var receiver = NewComponent("Client", port, "receiver");
            using var received = new ManualResetEventSlim();
            broker.Open();
            sender.Open();
            receiver.Open();
            receiver.Subscribe("test/files/#");
            receiver.MessageReceived += (_, _) =>
            {
                if (receiver.LastFileName == "sample.bin") received.Set();
            };

            sender.PublishFile(source, "test/files");
            Assert.True(received.Wait(TimeSpan.FromSeconds(3)));
            string saved = receiver.SaveLastFile(receiveDirectory);
            Assert.Equal(Path.Combine(receiveDirectory, "sample.bin"), saved);
            Assert.Equal(expected, File.ReadAllBytes(saved));
            Assert.Throws<IOException>(() => receiver.SaveLastFile(receiveDirectory));

            using var invalidFileNameReceived = new ManualResetEventSlim();
            receiver.MessageReceived += (_, _) =>
            {
                if (receiver.LastTopic == "test/files/..\\escape.bin") invalidFileNameReceived.Set();
            };
            sender.Publish("test/files/..\\escape.bin", "untrusted");
            Assert.True(invalidFileNameReceived.Wait(TimeSpan.FromSeconds(3)));
            Assert.Throws<InvalidDataException>(() => receiver.SaveLastFile(receiveDirectory));

            string tooLarge = Path.Combine(workingDirectory, "too-large.bin");
            File.WriteAllBytes(tooLarge, new byte[MqttComponent.MaximumMessageBytes + 1]);
            Assert.Throws<InvalidDataException>(() => sender.PublishFile(tooLarge, "test/files"));
        }
        finally
        {
            Directory.Delete(workingDirectory, recursive: true);
        }
    }

    [Fact]
    public void RpcRequestsReportTimeoutWhenNoServiceReplies()
    {
        int port = GetFreePort();
        using var broker = NewComponent("Server", port, "broker");
        using var client = new MqttComponent
        {
            Role = "Client",
            Host = "127.0.0.1",
            Port = port,
            TimeoutMs = 250,
            ClientId = "timeout-client",
        };
        broker.Open();
        client.Open();

        TimeoutException exception = Assert.Throws<TimeoutException>(() => client.RequestRpc("missing", "payload"));
        Assert.Contains("超时", exception.Message);
        Assert.Contains("超时", client.LastError);
        Assert.True(client.IsConnected);
    }

    [Fact]
    public void SampleContainsBrokerClientRpcAndFileWorkflowAndTranspiles()
    {
        (string generated, List<FormDefinition> forms) = EplProjectTestHelper.TranspileProject("MqttTestBench");
        FormDefinition form = forms.Single(item => item.Name == "MainForm");
        Assert.Equal(3, form.Controls.Count(control => control.Type == "Mqtt"));
        Assert.Contains(form.Controls, control => control.Name == "MqttBroker" && control.MqttRole == "Server");
        Assert.Contains(form.Controls, control => control.Name == "MqttRpcServer" && control.MqttMessageReceivedHandler == "处理RPC请求");

        Assert.Contains("new MqttComponent { Role = \"Server\", Host = \"127.0.0.1\", Port = 18883", generated);
        Assert.Contains("Epl_GetMqtt(\"MqttClient\").RequestRpc", generated);
        Assert.Contains("Epl_GetMqtt(\"MqttRpcServer\").ReplyRpc", generated);
        Assert.Contains("Epl_GetMqtt(\"MqttClient\").PublishFile", generated);
        Assert.Contains("EplMqttComponents", generated);
        Assert.Contains("mqtt.Dispose();", generated);
    }

    private static MqttComponent NewComponent(string role, int port, string clientId) => new()
    {
        Role = role,
        Host = "127.0.0.1",
        Port = port,
        TimeoutMs = 3000,
        ClientId = clientId,
    };

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
