using IndiaResearchAI.API.Extensions;
using IndiaResearchAI.API.Hubs;
using IndiaResearchAI.API.Middleware;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);

// ── Logging ───────────────────────────────────────────────────────────────────
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft",                   LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.Hosting.Lifetime",  LogEventLevel.Information)
    .MinimumLevel.Override("System.Net.Http.HttpClient",  LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate:
        "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

builder.Host.UseSerilog();

// ── Services ──────────────────────────────────────────────────────────────────
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.PropertyNamingPolicy        = System.Text.Json.JsonNamingPolicy.CamelCase;
        o.JsonSerializerOptions.DefaultIgnoreCondition      = System.Text.Json.Serialization.JsonIgnoreCondition.Never;
        o.JsonSerializerOptions.WriteIndented               = false;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title       = "IndiaResearchAI API",
        Version     = "v1",
        Description = "13-agent Indian stock research pipeline · NSE / BSE · Live Yahoo Finance data"
    });
    c.EnableAnnotations();
});

builder.Services.AddSignalR();

// Calibration tracker — periodically grades past report verdicts against
// actual subsequent price movement at 7/30/90-day checkpoints.
builder.Services.AddHostedService<IndiaResearchAI.API.BackgroundServices.CalibrationBackgroundService>();

// CORS — allow Angular dev server and production static web app
var allowedOrigins = builder.Configuration["AllowedOrigins"]?.Split(',')
    ?? new[] { "http://localhost:4200" };

builder.Services.AddCors(opt => opt.AddPolicy("Angular", p =>
    p.WithOrigins(allowedOrigins)
     .AllowAnyHeader()
     .AllowAnyMethod()
     .AllowCredentials()));

builder.Services.AddApplicationInsightsTelemetry();

// All DI registrations — agents, services, HttpClients
builder.Services.AddIndiaResearchAI(builder.Configuration);

var app = builder.Build();

// ── Middleware pipeline ───────────────────────────────────────────────────────
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "IndiaResearchAI v1");
        c.RoutePrefix    = "swagger";
        c.DocumentTitle  = "IndiaResearchAI API";
    });
}

app.UseMiddleware<ExceptionMiddleware>();
app.UseSerilogRequestLogging(opts =>
{
    opts.MessageTemplate = "HTTP {RequestMethod} {RequestPath} → {StatusCode} ({Elapsed:0.0}ms)";
});

app.UseCors("Angular");
app.UseAuthorization();
app.MapControllers();
app.MapHub<ResearchHub>("/hubs/research");

// Simple health endpoint (no auth needed)
app.MapGet("/health", () => Results.Ok(new
{
    status    = "healthy",
    timestamp = DateTime.UtcNow,
    note      = "For full external API diagnostics use GET /api/diagnostics/health"
})).AllowAnonymous();

Log.Information("IndiaResearchAI API starting — env: {Env}", app.Environment.EnvironmentName);
app.Run();
