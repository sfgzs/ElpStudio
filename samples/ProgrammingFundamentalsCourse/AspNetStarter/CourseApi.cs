#nullable enable annotations
using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection;

public static class CourseApi
{
    public static WebApplication Create(string[] args, string address = "http://127.0.0.1:5080")
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out Uri? endpoint) || endpoint.Scheme != Uri.UriSchemeHttp ||
            endpoint.Host != "127.0.0.1" || endpoint.AbsolutePath != "/" || endpoint.UserInfo.Length > 0 ||
            endpoint.Query.Length > 0 || endpoint.Fragment.Length > 0 || endpoint.Port is < 0 or > 65_535)
            throw new ArgumentException("教学 API 只能绑定 IPv4 loopback 地址。", nameof(address));

        var builder = WebApplication.CreateBuilder(args);
        builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 16_384);
        builder.Services.Configure<JsonOptions>(options => options.SerializerOptions.PropertyNameCaseInsensitive = true);

        var app = builder.Build();
        app.Urls.Clear();
        app.Urls.Add(address);
        var workOrders = new ConcurrentDictionary<Guid, WorkOrder>();

        app.MapGet("/", () => Results.Content(
            "<!doctype html><html lang=\"zh-CN\"><meta charset=\"utf-8\"><title>编程基础课程</title>" +
            "<h1>ASP.NET Core 本地 REST API</h1>" +
            "<p><a href=\"/api/course\">课程信息</a> | <a href=\"/api/work-orders\">工单列表</a></p>" +
            "<p>POST /api/work-orders 接收 JSON：{ deviceId, description }。</p></html>",
            "text/html; charset=utf-8"));

        app.MapGet("/api/course", () => Results.Ok(new
        {
            title = "编程基础与应用",
            topics = new[] { "变量与流程", "集合与 LINQ", "异步与文件", "本地 REST API" },
            localOnly = true
        }));

        app.MapGet("/api/work-orders", () => Results.Ok(workOrders.Values
            .OrderBy(order => order.CreatedAtUtc)
            .ToArray()));

        app.MapGet("/api/work-orders/{id:guid}", (Guid id) =>
            workOrders.TryGetValue(id, out WorkOrder? order)
                ? Results.Ok(order)
                : Results.NotFound(new ApiError("not_found", "找不到指定工单。")));

        app.MapPost("/api/work-orders", async (HttpRequest request, CancellationToken cancellationToken) =>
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
            if (string.IsNullOrWhiteSpace(input.DeviceId))
                errors[nameof(input.DeviceId)] = ["设备编号不能为空。"];
            else if (input.DeviceId.Trim().Length > 32)
                errors[nameof(input.DeviceId)] = ["设备编号不能超过 32 个字符。"];

            if (string.IsNullOrWhiteSpace(input.Description))
                errors[nameof(input.Description)] = ["工单描述不能为空。"];
            else if (input.Description.Trim().Length > 200)
                errors[nameof(input.Description)] = ["工单描述不能超过 200 个字符。"];

            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            var order = new WorkOrder(
                Guid.NewGuid(), input.DeviceId!.Trim(), input.Description!.Trim(), DateTimeOffset.UtcNow);
            workOrders[order.Id] = order;
            return Results.Created($"/api/work-orders/{order.Id}", order);
        });

        return app;
    }

    private sealed record CreateWorkOrderRequest(string? DeviceId, string? Description);
    private sealed record WorkOrder(Guid Id, string DeviceId, string Description, DateTimeOffset CreatedAtUtc);
    private sealed record ApiError(string Error, string Message);
}
