using ShopDemo.Analytics.Api;
using ShopDemo.Messaging;
using ShopDemo.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<AnalyticsEventStore>();
builder.Services.AddShopDemoMessaging(builder.Configuration);
builder.Services.AddIntegrationEventHandler<AnalyticsIntegrationEventHandler>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

var group = app.MapGroup("/api/analytics").WithTags("Analytics");

/// <summary>Listado de eventos registrados (Hito 6: GET /api/analytics/events).</summary>
group.MapGet("/events", (string? eventType, string? source, int? limit, AnalyticsEventStore store)
    => TypedResults.Ok(store.Query(eventType, source, limit ?? 100)));

group.MapGet("/summary", (AnalyticsEventStore store)
    => TypedResults.Ok(store.GetSummary()));

/// <summary>Ingesta HTTP de eventos para modo local/Docker sin Event Hubs.</summary>
group.MapPost("/events", (IntegrationEventEnvelope envelope, AnalyticsEventStore store) =>
{
    store.Record(envelope);
    return TypedResults.Accepted($"/api/analytics/events/{envelope.EventId}");
});

app.MapDefaultEndpoints();

app.Run();

public partial class Program;
