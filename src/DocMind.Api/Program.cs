using System.Threading.RateLimiting;
using DocMind.Api;
using DocMind.Core;
using DocMind.Infrastructure;
using DocMind.Infrastructure.Postgres;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDocMindCore();
builder.Services.AddDocMindInfrastructure(builder.Configuration);
builder.Services.AddHostedService<SampleCorpusSeeder>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("ai", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

if (app.Services.GetService<IDbContextFactory<DocMindDbContext>>() is { } factory)
{
    await using var db = await factory.CreateDbContextAsync();
    await db.Database.EnsureCreatedAsync(); // creates the pgvector extension, tables and HNSW index
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.MapOpenApi();
app.MapScalarApiReference(o => o.WithTitle("DocMind API"));
app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Redirect("/scalar")).ExcludeFromDescription();
app.MapDocMindEndpoints();

app.Run();

public partial class Program;
