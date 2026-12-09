using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Hosting.Server.Features;

public static class AspNetStarterSelfTest
{
    public static async Task RunAsync()
    {
        await using WebApplication app = CourseApi.Create([], "http://127.0.0.1:0");
        await app.StartAsync();

        try
        {
            IServer server = app.Services.GetRequiredService<IServer>();
            IServerAddressesFeature addresses = server.Features.Get<IServerAddressesFeature>()
                ?? throw new InvalidOperationException("无法读取本机测试服务器地址。");
            string address = addresses.Addresses.Single();
            using var client = new HttpClient { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(5) };

            using HttpResponseMessage course = await client.GetAsync("/api/course");
            Ensure(course.StatusCode == HttpStatusCode.OK, "课程路由应返回 200");
            Console.WriteLine("[通过] GET /api/course → 200");

            using HttpResponseMessage created = await client.PostAsJsonAsync("/api/work-orders", new
            {
                deviceId = "P-101",
                description = "测试本机 REST API"
            });
            Ensure(created.StatusCode == HttpStatusCode.Created, "有效工单应返回 201");
            using JsonDocument createdJson = await JsonDocument.ParseAsync(await created.Content.ReadAsStreamAsync());
            string id = createdJson.RootElement.GetProperty("id").GetString()
                ?? throw new InvalidOperationException("创建响应缺少工单 ID。");
            Console.WriteLine("[通过] POST /api/work-orders（有效 JSON）→ 201");

            using HttpResponseMessage invalid = await client.PostAsync("/api/work-orders",
                new StringContent("{broken", System.Text.Encoding.UTF8, "application/json"));
            Ensure(invalid.StatusCode == HttpStatusCode.BadRequest, "格式错误 JSON 应返回 400");
            using JsonDocument error = await JsonDocument.ParseAsync(await invalid.Content.ReadAsStreamAsync());
            Ensure(error.RootElement.GetProperty("error").GetString() == "invalid_json", "错误响应应指出 invalid_json");
            Console.WriteLine("[通过] POST /api/work-orders（损坏 JSON）→ 400 invalid_json");

            using HttpResponseMessage missing = await client.GetAsync($"/api/work-orders/{Guid.NewGuid()}");
            Ensure(missing.StatusCode == HttpStatusCode.NotFound, "不存在的工单应返回 404");
            Console.WriteLine("[通过] GET /api/work-orders/{id}（不存在）→ 404");

            using HttpResponseMessage absentRoute = await client.GetAsync("/not-a-route");
            Ensure(absentRoute.StatusCode == HttpStatusCode.NotFound, "不存在的路由应返回 404");
            Console.WriteLine("[通过] 未知路由 → 404");
            Console.WriteLine("本机 REST API 自测完成；服务只在 127.0.0.1 的临时端口运行。");
        }
        finally
        {
            await app.StopAsync();
        }
    }

    private static void Ensure(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException($"本机 API 自测失败：{message}。");
    }
}
