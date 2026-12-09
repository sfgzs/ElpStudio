#nullable enable annotations
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace ModbusTcpLoopback;

/// <summary>只在 127.0.0.1 监听的教学服务端：固定寄存器值，可注入“不响应”失败场景。</summary>
public sealed class ModbusLoopbackServer : IDisposable
{
    public static readonly ushort[] Registers = [101, 202, 303, 404, 505, 606, 707, 808];

    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _lifetime = new();
    private Task? _serverTask;

    public ModbusLoopbackServer(int port = 0)
    {
        _listener = new TcpListener(IPAddress.Loopback, port);
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public bool DropNextResponse { get; set; }

    public void Start()
    {
        _listener.Start();
        _serverTask = ServeAsync(_lifetime.Token);
    }

    public async Task StopAsync()
    {
        _lifetime.Cancel();
        _listener.Stop();
        if (_serverTask is not null)
            await _serverTask;
        _lifetime.Dispose();
    }

    private async Task ServeAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            using (client)
            {
                await using NetworkStream stream = client.GetStream();
            try
            {
                byte[] header = await ModbusStreamIO.ReadExactAsync(stream, 7, cancellationToken);
                ushort length = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4, 2));
                if (length < 2 || length > 254)
                    continue;
                byte[] rest = await ModbusStreamIO.ReadExactAsync(stream, length - 1, cancellationToken);
                byte[] adu = header.Concat(rest).ToArray();

                if (DropNextResponse)
                {
                    DropNextResponse = false;
                    await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
                    continue;
                }

                ModbusRequest request = ModbusProtocolRules.ParseRequest(adu);
                byte error = ModbusProtocolRules.ValidateRead(request);
                byte[] response = error != 0
                    ? ModbusProtocolRules.BuildExceptionResponse(
                        request.TransactionId, request.UnitId, request.Function, error)
                    : ModbusProtocolRules.BuildReadResponse(
                        request.TransactionId, request.UnitId,
                        Registers.Skip(request.StartAddress).Take(request.Quantity).ToArray());
                await stream.WriteAsync(response, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (InvalidDataException)
            {
            }
            catch (IOException)
            {
            }
            }
        }
    }

    public void Dispose()
    {
        _listener.Stop();
        _lifetime.Dispose();
    }
}
