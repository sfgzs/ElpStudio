#nullable enable annotations
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IndustrialWebWorkbench;

public static class IndustrialWebApi
{
    public const string DefaultAddress = "http://127.0.0.1:5091";

    public static WebApplication Create(string[] args, string address = DefaultAddress, string? databasePath = null)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out Uri? endpoint) ||
            endpoint.Scheme != Uri.UriSchemeHttp ||
            endpoint.Host != "127.0.0.1" ||
            endpoint.AbsolutePath != "/" ||
            endpoint.UserInfo.Length > 0 ||
            endpoint.Query.Length > 0 ||
            endpoint.Fragment.Length > 0 ||
            endpoint.Port is < 0 or > 65_535)
        {
            throw new ArgumentException("教学 API 只能绑定 IPv4 loopback 地址。", nameof(address));
        }

        string database = databasePath ?? Path.Combine(
            Path.GetTempPath(), $"epl-industrial-web-{Guid.NewGuid():N}.sqlite");
        var store = new IndustrialDataStore(database);
        store.InitializeAsync().GetAwaiter().GetResult();

        var builder = WebApplication.CreateBuilder(args);
        builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 16_384);
        builder.Services.Configure<JsonOptions>(options =>
            options.SerializerOptions.PropertyNameCaseInsensitive = true);
        builder.Services.AddSingleton(store);
        builder.Services.AddSingleton<IndustrialSimulator>(provider =>
            new IndustrialSimulator(store, provider.GetRequiredService<ILogger<IndustrialSimulator>>()));
        builder.Services.AddHostedService<IndustrialSimulator>();

        WebApplication app = builder.Build();
        app.Urls.Clear();
        app.Urls.Add(address);

        app.MapGet("/", () => Results.Content(
            "<!doctype html><html lang=\"zh-CN\"><meta charset=\"utf-8\"><title>工业 Web 工作台</title>" +
            "<h1>C# 工业 Web 工作台</h1>" +
            "<p><a href=\"/api/devices\">设备状态</a> | <a href=\"/api/alarms\">报警</a> | " +
            "<a href=\"/api/work-orders\">工单</a></p>" +
            "<p>POST /api/work-orders 接收 JSON：{ deviceId, description }。</p></html>",
            "text/html; charset=utf-8"));

        app.MapGet("/api/health", () => Results.Ok(new { status = "ok", localOnly = true }));

        app.MapGet("/api/devices", async (IndustrialDataStore dataStore) =>
            Results.Ok(await dataStore.GetDeviceStatesAsync()));

        app.MapGet("/api/telemetry", async (HttpRequest request, IndustrialDataStore dataStore) =>
        {
            string? deviceId = request.Query["deviceId"].FirstOrDefault();
            if (!IndustrialDataStore.TryFindDevice(deviceId, out DeviceDescriptor device))
                return Results.NotFound(new ApiError("unknown_device", "设备编号不在本机仿真清单中。"));

            int take = 20;
            if (request.Query["take"].FirstOrDefault() is string raw && !int.TryParse(raw, out take))
                return Results.BadRequest(new ApiError("invalid_take", "take 必须是整数。"));
            take = Math.Clamp(take, 1, 100);
            return Results.Ok(await dataStore.GetTelemetryAsync(device.Id, take));
        });

        app.MapGet("/api/work-orders", async (IndustrialDataStore dataStore) =>
            Results.Ok(await dataStore.GetWorkOrdersAsync()));

        app.MapPost("/api/work-orders", async (
            HttpRequest request,
            IndustrialDataStore dataStore,
            CancellationToken cancellationToken) =>
        {
            if (!request.HasJsonContentType())
                return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);

            CreateWorkOrderRequest? input;
            try
            {
                input = await request.ReadFromJsonAsync<CreateWorkOrderRequest>(cancellationToken);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new ApiError("invalid_json", "请求体不是有效 JSON。"));
            }

            if (input is null)
                return Results.BadRequest(new ApiError("invalid_json", "请求体不能为空。"));

            var errors = new Dictionary<string, string[]>();
            if (!IndustrialDataStore.TryFindDevice(input.DeviceId, out DeviceDescriptor device))
                errors[nameof(input.DeviceId)] = ["设备编号必须在 P-101、C-204、A-010 中。"];
            if (string.IsNullOrWhiteSpace(input.Description))
                errors[nameof(input.Description)] = ["工单描述不能为空。"];
            else if (input.Description.Trim().Length > 120)
                errors[nameof(input.Description)] = ["工单描述不能超过 120 个字符。"];

            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            WorkOrderDto order = await dataStore.AddWorkOrderAsync(device.Id, input.Description!.Trim());
            return Results.Created($"/api/work-orders/{order.Id}", order);
        });

        app.MapGet("/api/alarms", async (IndustrialDataStore dataStore) =>
            Results.Ok(await dataStore.GetAlarmsAsync()));

        app.MapPost("/api/alarms/{id:guid}/ack", async (Guid id, IndustrialDataStore dataStore) =>
        {
            string result = await dataStore.AcknowledgeAlarmAsync(id);
            return result switch
            {
                "ok" => Results.Ok(new { status = "acknowledged" }),
                "already_acknowledged" => Results.Conflict(new ApiError(
                    "already_acknowledged", "该报警已经确认，不能重复确认。")),
                _ => Results.NotFound(new ApiError("not_found", "找不到指定报警。"))
            };
        });

        if (databasePath is null)
        {
            app.Lifetime.ApplicationStopped.Register(() =>
            {
                if (File.Exists(database))
                    File.Delete(database);
            });
        }

        return app;
    }

    private sealed record CreateWorkOrderRequest(string? DeviceId, string? Description);
}
