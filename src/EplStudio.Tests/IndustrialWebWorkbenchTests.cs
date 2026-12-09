using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EplStudio.App;
using IndustrialWebWorkbench;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EplStudio.Tests;

public sealed class IndustrialWebWorkbenchTests
{
    private static string NewDatabasePath() =>
        Path.Combine(Path.GetTempPath(), $"epl-industrial-web-test-{Guid.NewGuid():N}.sqlite");

    [Theory]
    [InlineData("http://0.0.0.0:5091")]
    [InlineData("https://127.0.0.1:5091")]
    [InlineData("http://localhost:5091")]
    [InlineData("http://127.0.0.1:5091/path")]
    public void LocalWorkbench_RejectsNonLoopbackOrUnexpectedScheme(string address)
    {
        Assert.Throws<ArgumentException>(() => IndustrialWebApi.Create([], address, NewDatabasePath()));
    }

    [Fact]
    public async Task LocalWorkbench_ServesDevicesTelemetryWorkOrdersAndAlarmAck()
    {
        string databasePath = NewDatabasePath();
        try
        {
            await using WebApplication app = IndustrialWebApi.Create([], "http://127.0.0.1:0", databasePath);
            await app.StartAsync();
            try
            {
                IServer server = app.Services.GetRequiredService<IServer>();
                IServerAddressesFeature addresses = server.Features.Get<IServerAddressesFeature>()
                    ?? throw new InvalidOperationException("无法读取本机测试服务地址。");
                using var client = new HttpClient
                {
                    BaseAddress = new Uri(addresses.Addresses.Single()),
                    Timeout = TimeSpan.FromSeconds(5)
                };

                await WaitForTelemetryAsync(client);
                using JsonDocument devices = await ReadJsonAsync(client, "/api/devices");
                Assert.Equal(3, devices.RootElement.EnumerateArray().Count());
                Assert.Contains(devices.RootElement.EnumerateArray(),
                    device => device.GetProperty("deviceId").GetString() == "P-101");

                using JsonDocument telemetry = await ReadJsonAsync(client,
                    "/api/telemetry?deviceId=P-101&take=5");
                Assert.NotEmpty(telemetry.RootElement.EnumerateArray());

                using HttpResponseMessage unsupported = await client.PostAsync("/api/work-orders",
                    new StringContent("{}", Encoding.UTF8, "text/plain"));
                Assert.Equal(HttpStatusCode.UnsupportedMediaType, unsupported.StatusCode);

                using HttpResponseMessage malformed = await client.PostAsync("/api/work-orders",
                    new StringContent("{broken", Encoding.UTF8, "application/json"));
                Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
                using JsonDocument malformedJson = await JsonDocument.ParseAsync(
                    await malformed.Content.ReadAsStreamAsync());
                Assert.Equal("invalid_json", malformedJson.RootElement.GetProperty("error").GetString());

                using HttpResponseMessage oversized = await client.PostAsync("/api/work-orders",
                    new StringContent(new string('x', 16_385), Encoding.UTF8, "application/json"));
                Assert.Equal(HttpStatusCode.RequestEntityTooLarge, oversized.StatusCode);

                using HttpResponseMessage invalid = await client.PostAsJsonAsync("/api/work-orders", new
                {
                    deviceId = "X-999",
                    description = new string('x', 121)
                });
                Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
                using JsonDocument validationJson = await JsonDocument.ParseAsync(
                    await invalid.Content.ReadAsStreamAsync());
                Assert.True(validationJson.RootElement.GetProperty("errors").TryGetProperty("DeviceId", out _));
                Assert.True(validationJson.RootElement.GetProperty("errors").TryGetProperty("Description", out _));

                using HttpResponseMessage created = await client.PostAsJsonAsync("/api/work-orders", new
                {
                    deviceId = " P-101 ",
                    description = " 更换轴承 "
                });
                Assert.Equal(HttpStatusCode.Created, created.StatusCode);
                Assert.NotNull(created.Headers.Location);
                using JsonDocument createdJson = await JsonDocument.ParseAsync(
                    await created.Content.ReadAsStreamAsync());
                Assert.Equal("P-101", createdJson.RootElement.GetProperty("deviceId").GetString());
                Assert.Equal("更换轴承", createdJson.RootElement.GetProperty("description").GetString());

                using JsonDocument orders = await ReadJsonAsync(client, "/api/work-orders");
                Assert.Single(orders.RootElement.EnumerateArray());

                IndustrialDataStore store = app.Services.GetRequiredService<IndustrialDataStore>();
                await store.RaiseAlarmIfNoneActiveAsync("P-101", "测试用仿真报警", DateTime.UtcNow);
                using JsonDocument alarms = await ReadJsonAsync(client, "/api/alarms");
                JsonElement activeAlarm = alarms.RootElement.EnumerateArray()
                    .First(alarm => alarm.GetProperty("status").GetString() == "active");
                string alarmId = activeAlarm.GetProperty("id").GetString()!;

                using HttpResponseMessage ack = await client.PostAsync($"/api/alarms/{alarmId}/ack", null);
                Assert.Equal(HttpStatusCode.OK, ack.StatusCode);
                using HttpResponseMessage duplicateAck = await client.PostAsync($"/api/alarms/{alarmId}/ack", null);
                Assert.Equal(HttpStatusCode.Conflict, duplicateAck.StatusCode);
                using HttpResponseMessage missingAlarm = await client.PostAsync(
                    $"/api/alarms/{Guid.NewGuid()}/ack", null);
                Assert.Equal(HttpStatusCode.NotFound, missingAlarm.StatusCode);

                using HttpResponseMessage unknownDevice = await client.GetAsync(
                    "/api/telemetry?deviceId=X-999");
                Assert.Equal(HttpStatusCode.NotFound, unknownDevice.StatusCode);
            }
            finally
            {
                await app.StopAsync();
            }
        }
        finally
        {
            if (File.Exists(databasePath))
                File.Delete(databasePath);
        }
    }

    [Fact]
    public async Task LocalSimulator_StopsOnCancellationAndLeavesPersistedTelemetry()
    {
        string databasePath = NewDatabasePath();
        try
        {
            var store = new IndustrialDataStore(databasePath);
            await store.InitializeAsync();
            using var cancellation = new CancellationTokenSource();
            var simulator = new IndustrialSimulator(
                store, NullLogger<IndustrialSimulator>.Instance, TimeSpan.FromMilliseconds(20));

            Task running = simulator.StartAsync(cancellation.Token);
            await Task.Delay(150);
            await cancellation.CancelAsync();
            await simulator.StopAsync(CancellationToken.None);
            await running;

            IReadOnlyList<TelemetryDto> telemetry = await store.GetTelemetryAsync("P-101", 100);
            Assert.NotEmpty(telemetry);
            int count = telemetry.Count;
            await Task.Delay(80);
            Assert.Equal(count, (await store.GetTelemetryAsync("P-101", 100)).Count);
        }
        finally
        {
            if (File.Exists(databasePath))
                File.Delete(databasePath);
        }
    }

    [Fact]
    public void IndustrialWebWorkbench_ManifestSourcesAndMenuAreConsistent()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "ProgrammingFundamentalsCourse");
        string caseDirectory = Path.Combine(sampleDirectory, "IndustrialWebWorkbench");
        EplProject project = ProjectManifestStore.Read(Path.Combine(caseDirectory, "project.json"));

        Assert.Equal("C# 工业 Web 工作台：本机 API + SQLite + 仿真设备", project.Name);
        Assert.Equal("csharp", project.Language);
        Assert.Equal("web", project.OutputType);
        Assert.Equal("net8.0", project.TargetFramework);
        Assert.Equal("Program.cs", project.EntryFile);
        Assert.Contains(project.NuGetPackages, package =>
            package.Id == "Microsoft.EntityFrameworkCore.Sqlite" && package.Version == "8.0.34");
        Assert.True(File.Exists(Path.Combine(caseDirectory, project.EntryFile)));

        string program = File.ReadAllText(Path.Combine(caseDirectory, "Program.cs"));
        Assert.Contains("Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);", program);
        Assert.Contains("--self-test", program);
        Assert.Contains("IndustrialWebApi.Create(args).RunAsync()", program);

        string apiCode = File.ReadAllText(Path.Combine(caseDirectory, "IndustrialWebApi.cs"));
        Assert.Contains("MapGet(\"/api/devices\"", apiCode);
        Assert.Contains("MapPost(\"/api/work-orders\"", apiCode);
        Assert.Contains("MapPost(\"/api/alarms/{id:guid}/ack\"", apiCode);
        Assert.Contains("MaxRequestBodySize = 16_384", apiCode);
        Assert.Contains("endpoint.Host != \"127.0.0.1\"", apiCode);
        string storeCode = File.ReadAllText(Path.Combine(caseDirectory, "IndustrialDataStore.cs"));
        Assert.Contains("EnsureCreatedAsync", storeCode);
        Assert.Contains("SemaphoreSlim", storeCode);
        Assert.Contains("already_acknowledged", storeCode);
        string simulatorCode = File.ReadAllText(Path.Combine(caseDirectory, "IndustrialSimulator.cs"));
        Assert.Contains("BackgroundService", simulatorCode);
        Assert.Contains("CancellationToken", simulatorCode);

        string readme = File.ReadAllText(Path.Combine(caseDirectory, "README.md"));
        Assert.Contains("--self-test", readme);
        Assert.Contains("不连接真实 PLC", readme);
        Assert.Contains("IndustrialWebWorkbench/README.md", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")));

        string menu = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "src", "EplStudio.App", "MainWindow.xaml"));
        Assert.Contains("IndustrialWebWorkbench\\project.json", menu);
    }

    private static async Task WaitForTelemetryAsync(HttpClient client)
    {
        for (int attempt = 0; attempt < 30; attempt++)
        {
            using JsonDocument telemetry = await ReadJsonAsync(client, "/api/telemetry?deviceId=P-101");
            if (telemetry.RootElement.EnumerateArray().Any())
                return;
            await Task.Delay(100);
        }
        throw new InvalidOperationException("仿真设备未在预期时间内产生遥测数据。");
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpClient client, string path)
    {
        using HttpResponseMessage response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
    }
}
