using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EplStudio.Tests;

public sealed class AspNetStarterApiTests
{
    [Theory]
    [InlineData("http://0.0.0.0:5080")]
    [InlineData("https://127.0.0.1:5080")]
    [InlineData("http://127.0.0.1:5080/path")]
    public void LocalApi_RejectsNonLoopbackOrUnexpectedScheme(string address)
    {
        Assert.Throws<ArgumentException>(() => CourseApi.Create([], address));
    }

    [Fact]
    public async Task LocalApi_ValidatesJsonPersistsWorkOrdersAndReturnsExpectedStatuses()
    {
        await using WebApplication app = CourseApi.Create([], "http://127.0.0.1:0");
        await app.StartAsync();
        try
        {
            IServer server = app.Services.GetRequiredService<IServer>();
            IServerAddressesFeature addresses = server.Features.Get<IServerAddressesFeature>()
                ?? throw new InvalidOperationException("Cannot read the local test server address.");
            using var client = new HttpClient
            {
                BaseAddress = new Uri(addresses.Addresses.Single()),
                Timeout = TimeSpan.FromSeconds(5)
            };

            using HttpResponseMessage course = await client.GetAsync("/api/course");
            Assert.Equal(HttpStatusCode.OK, course.StatusCode);
            using JsonDocument courseJson = await JsonDocument.ParseAsync(await course.Content.ReadAsStreamAsync());
            Assert.Equal("编程基础与应用", courseJson.RootElement.GetProperty("title").GetString());
            Assert.True(courseJson.RootElement.GetProperty("localOnly").GetBoolean());

            using HttpResponseMessage unsupported = await client.PostAsync("/api/work-orders",
                new StringContent("{}", System.Text.Encoding.UTF8, "text/plain"));
            Assert.Equal(HttpStatusCode.UnsupportedMediaType, unsupported.StatusCode);

            using HttpResponseMessage malformed = await client.PostAsync("/api/work-orders",
                new StringContent("{broken", System.Text.Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
            using JsonDocument malformedJson = await JsonDocument.ParseAsync(await malformed.Content.ReadAsStreamAsync());
            Assert.Equal("invalid_json", malformedJson.RootElement.GetProperty("error").GetString());

            using HttpResponseMessage oversized = await client.PostAsync("/api/work-orders",
                new StringContent(new string('x', 16_385), System.Text.Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, oversized.StatusCode);

            using HttpResponseMessage invalid = await client.PostAsJsonAsync("/api/work-orders", new
            {
                deviceId = " ",
                description = new string('x', 201)
            });
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            using JsonDocument validationJson = await JsonDocument.ParseAsync(await invalid.Content.ReadAsStreamAsync());
            JsonElement errors = validationJson.RootElement.GetProperty("errors");
            Assert.True(errors.TryGetProperty("DeviceId", out _));
            Assert.True(errors.TryGetProperty("Description", out _));

            using HttpResponseMessage created = await client.PostAsJsonAsync("/api/work-orders", new
            {
                deviceId = " P-101 ",
                description = " Replace bearing "
            });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            Assert.NotNull(created.Headers.Location);
            using JsonDocument createdJson = await JsonDocument.ParseAsync(await created.Content.ReadAsStreamAsync());
            string id = createdJson.RootElement.GetProperty("id").GetString()!;
            Assert.Equal("P-101", createdJson.RootElement.GetProperty("deviceId").GetString());
            Assert.Equal("Replace bearing", createdJson.RootElement.GetProperty("description").GetString());

            using HttpResponseMessage found = await client.GetAsync($"/api/work-orders/{id}");
            Assert.Equal(HttpStatusCode.OK, found.StatusCode);
            using JsonDocument foundJson = await JsonDocument.ParseAsync(await found.Content.ReadAsStreamAsync());
            Assert.Equal(id, foundJson.RootElement.GetProperty("id").GetString());

            using HttpResponseMessage listed = await client.GetAsync("/api/work-orders");
            Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
            using JsonDocument listJson = await JsonDocument.ParseAsync(await listed.Content.ReadAsStreamAsync());
            Assert.Single(listJson.RootElement.EnumerateArray());

            using HttpResponseMessage missing = await client.GetAsync($"/api/work-orders/{Guid.NewGuid()}");
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            using HttpResponseMessage absentRoute = await client.GetAsync("/unknown");
            Assert.Equal(HttpStatusCode.NotFound, absentRoute.StatusCode);
        }
        finally
        {
            await app.StopAsync();
        }
    }
}
