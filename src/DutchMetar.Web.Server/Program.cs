using DutchMetar.Core.Features.Web.AirportPerDayHistory;
using DutchMetar.Core.Features.Web.AirportSummary;
using DutchMetar.Core.Features.Web.MetarHistory;
using DutchMetar.Core.Features.Web.TafHistory;
using DutchMetar.Core.Infrastructure;
using DutchMetar.Core.Infrastructure.Data;
using DutchMetar.Web.Server.Constants;
using DutchMetar.Web.Server.ExceptionHandlers;

const string sentryDsnConnectionString = "SentryDsn";

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseSentry(o =>
{
    o.Dsn = builder.Configuration.GetConnectionString(sentryDsnConnectionString);
    // Set TracesSampleRate to 1.0 to capture 100%
    // of transactions for tracing.
    // We recommend adjusting this value in production
    o.TracesSampleRate = 1.0;
    // Enable logs to be sent to Sentry
    o.EnableLogs = true;
});

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks()
    .AddDbContextCheck<DutchMetarContext>();
builder.Services.AddDutchMetarDatabaseContext(builder.Configuration);
builder.Services.AddDistributedCache(builder.Configuration, builder.Environment);
builder.Services.AddAirportSummaryFeature(builder.Configuration);
builder.Services.AddAirportDayHistoryFeature();
builder.Services.AddMetarHistoryFeature();
builder.Services.AddTafHistoryFeature();

// Exception handling
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandlers>();
builder.Services.AddExceptionHandler<DefaultExceptionHandler>();

var app = builder.Build();

app.UseDefaultFiles();
app.MapStaticAssets();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks(EndpointConstants.HealthEndpoint);
app.MapFallbackToFile("/index.html");
app.UseExceptionHandler();

app.Run();
