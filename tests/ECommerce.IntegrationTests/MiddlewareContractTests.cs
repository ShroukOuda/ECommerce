using System.Text.Json;
using ECommerce.API.Middleware;
using ECommerce.Domain.Exceptions;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace ECommerce.IntegrationTests;

public class MiddlewareContractTests
{
    private static async Task<(DefaultHttpContext ctx, JsonElement body)> Run(RequestDelegate next, IConfiguration? cfg = null, int calls = 1)
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var mw = new ExceptionsMiddleware(next, new Env(), cache, cfg ?? new ConfigurationBuilder().Build());
        DefaultHttpContext ctx = null!;
        for (var i = 0; i < calls; i++)
        {
            ctx = new DefaultHttpContext();
            ctx.Request.Path = "/api/v1/products";
            ctx.Response.Body = new MemoryStream();
            await mw.InvokeAsync(ctx);
        }
        ctx.Response.Body.Position = 0;
        var text = await new StreamReader(ctx.Response.Body).ReadToEndAsync();
        return (ctx, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement);
    }

    [Fact]
    public async Task ValidationFailure_ReturnsPerFieldErrors()
    {
        var failures = new[]
        {
            new ValidationFailure("Email", "Email is invalid"),
            new ValidationFailure("Email", "Email is required"),
            new ValidationFailure("Quantity", "Quantity must be positive")
        };
        var (ctx, body) = await Run(_ => throw new ValidationException(failures));
        ctx.Response.StatusCode.Should().Be(400);
        body.GetProperty("Errors").GetProperty("Email").GetArrayLength().Should().Be(2);
        body.GetProperty("Errors").GetProperty("Quantity")[0].GetString().Should().Be("Quantity must be positive");
    }

    [Fact]
    public async Task UnauthorizedAccess_Returns401_AndForbiddenAccess_Returns403()
    {
        (await Run(_ => throw new UnauthorizedAccessException("sign in"))).ctx.Response.StatusCode.Should().Be(401);
        (await Run(_ => throw new ForbiddenAccessException("no"))).ctx.Response.StatusCode.Should().Be(403);
    }

    [Fact]
    public async Task RateLimit_Returns429WithRetryAfter()
    {
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["RateLimiting:MaxRequests"] = "1" }).Build();
        var (ctx, _) = await Run(_ => Task.CompletedTask, cfg, calls: 2);
        ctx.Response.StatusCode.Should().Be(429);
        ctx.Response.Headers["Retry-After"].ToString().Should().Be("30");
    }

    private sealed class Env : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "t";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
