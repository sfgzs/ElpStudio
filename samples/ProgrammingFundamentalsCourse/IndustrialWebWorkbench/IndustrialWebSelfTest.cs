#nullable enable annotations
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace IndustrialWebWorkbench;

public static class IndustrialWebSelfTest
{
    public static async Task RunAsync()
    {
        string databasePath = Path.Combine(
            Path.GetTempPath(), $"epl-industrial-web-selftest-{Guid.NewGuid():N}.sqlite");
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
                if (!devices.RootElement.EnumerateArray().Any())
                    throw new InvalidOperationException("设备列表为空。");

                using JsonDocument created = await PostJsonAsync(client, "/api/work-orders",
                    new { deviceId = " P-101 ", description = " 更换轴承 " });
                string? orderId = created.RootElement.GetProperty("id").GetString();
                if (string.IsNullOrEmpty(orderId))
                    throw new InvalidOperationException("创建工单未返回编号。");
                using JsonDocument orders = await ReadJsonAsync(client, "/api/work-orders");
                if (!orders.RootElement.EnumerateArray().Any())
                    throw new InvalidOperationException("工单未持久化。");

                using JsonDocument alarms = await ReadJsonAsync(client, "/api/alarms");
                foreach (JsonElement alarm in alarms.RootElement.EnumerateArray())
                {
                    if (alarm.GetProperty("status").GetString() != "active")
                        continue;
                    string alarmId = alarm.GetProperty("id").GetString()!;
                    using HttpResponseMessage ack = await client.PostAsync($"/api/alarms/{alarmId}/ack", null);
                    if (!ack.IsSuccessStatusCode)
                        throw new InvalidOperationException($"确认报警失败：{(int)ack.StatusCode}");
                }

                Console.WriteLine("[通过] 本机 Web API、SQLite 持久化和仿真设备流程完成。");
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

    private static async Task WaitForTelemetryAsync(HttpClient client)
    {
        for (int attempt = 0; attempt < 20; attempt++)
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

    private static async Task<JsonDocument> PostJsonAsync(HttpClient client, string path, object payload)
    {
        using HttpResponseMessage response = await client.PostAsJsonAsync(path, payload);
        response.EnsureSuccessStatusCode();
        return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
    }
}
