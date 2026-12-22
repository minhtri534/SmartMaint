using SmartMaint.Api.Common.Configuration;
using SmartMaint.Api.Common.Extensions;
using SmartMaint.Api.Common.Realtime;
using SmartMaint.Api.Data.Seed;
using SmartMaint.Api.Modules;

DotEnvLoader.Load();

var builder = WebApplication.CreateBuilder(args);

// Railway injects PORT; locally the port comes from launchSettings.json.
if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port)
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Services
    .AddModules(builder.Configuration)
    .AddDatabase(builder.Configuration)
    .AddFileStorage(builder.Configuration)
    .AddAiGateway(builder.Configuration)
    .AddApi(builder.Configuration);

var app = builder.Build();

app.UseForwardedHeaders(); // behind Railway's proxy: the caller's own address (see RateLimitExtensions)
app.UseExceptionHandler();
app.UseStatusCodePages();

// Step 5 after Review 2 (security): the API description and Swagger UI list every route, so they are only served in
// Development, or where OpenApi__Enabled=true is set on purpose (e.g. for a demo). Production does not serve them.
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("OpenApi:Enabled"))
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "SmartMaint API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseCors(ApiServiceCollectionExtensions.CorsPolicy);
app.UseLocalFileStorage();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter(); // after sign-in is known: the AI limit is per account

app.MapControllers();
app.MapRealtime();
app.MapHealthChecks("/health").AllowAnonymous();

await DatabaseInitializer.InitializeAsync(app.Services);

app.Run();
