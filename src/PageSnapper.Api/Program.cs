using Microsoft.OpenApi.Models;
using PageSnapper.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "PageSnapper API",
        Version = "v1",
        Description = "Standalone website screenshot API built with ASP.NET Core and Playwright."
    });
});

builder.Services.Configure<ScreenshotSecurityOptions>(
builder.Configuration.GetSection("ScreenshotSecurity"));
builder.Services.AddSingleton<IScreenshotUrlValidator, ScreenshotUrlValidator>();
builder.Services.AddSingleton<IScreenshotService, ScreenshotService>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "PageSnapper API v1");
    options.RoutePrefix = "swagger";
});

app.UseHttpsRedirection();
app.UseMiddleware<ScreenshotSecurityMiddleware>();
app.MapControllers();

app.MapGet("/", () => Results.Redirect("/swagger"));
app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    service = "PageSnapper.Api",
    utc = DateTime.UtcNow
}))
.WithName("Health")
.WithOpenApi();

app.Run();
