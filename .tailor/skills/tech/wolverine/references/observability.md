# Observability

Sources: https://wolverinefx.net/guide/logging , /guide/diagnostics (listed, not read) ,
/guide/handlers/multi-tenancy , /guide/messaging/transports/rabbitmq/performance

## OpenTelemetry
```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(t => t.AddSource("Wolverine"))
    .WithMetrics(m => m.AddMeter("Wolverine*"))   // meter is named "Wolverine:{ApplicationName}"
    .UseOtlpExporter();
```
- Activity tags: `handler.type`, `message.handler`, `http.route`, `wolverine.endpoint.address`,
  `wolverine.saga.id`, `wolverine.envelope.transport_lag_ms`, `wolverine.envelope.receive_dwell_ms`, others.
- Tracking options (default false): `opts.Tracking.HandlerExecutionDiagnosticsEnabled`,
  `DeserializationSpanEnabled`, `OutboxDiagnosticsEnabled`, `EnableMessageCausationTracking`;
  `RecordExceptionsOnSpans`; `.TelemetryEnabled(false)` per endpoint.
- Metrics counters: `wolverine-messages-sent`, `wolverine-messages-succeeded`, `wolverine-dead-letter-queue`,
  `wolverine-execution-failure`; histograms `wolverine-execution-time`, `wolverine-effective-time`; gauges
  `wolverine-inbox-count`, `wolverine-outbox-count`, `wolverine-scheduled-count`. Tags: `message.type`,
  `message.destination`, `tenant.id`, `source`, `schedule.name`; custom `Envelope.SetMetricsTag`.

## Logging
`opts.Policies.MessageExecutionLogLevel(...)`, `MessageSuccessLogLevel(...)`, `LogMessageStarting(...)`,
`opts.InvokeTracing = InvokeTracingMode.Full`, `[WolverineLogging(...)]`. Loggers are `ILogger<TMessage>`.

## Tenant id propagation
`Envelope.TenantId` is transmitted with messages; `bus.TenantId = tenantId` tags messages from that bus;
cascaded messages inherit it; `tenant.id` appears as a metrics tag. The docs do not name a span/activity
tag for the tenant id (UNVERIFIED); add your own tag in middleware (an `After`/`Before` method reading
`Envelope.TenantId`) if traces need it. `TrackConnectedTenantId` is not documented.

## Other
Wire taps (`IWireTap`, `UseWireTap()`), `opts.Policies.ForMessagesOfType<T>().Audit(x => x.Member)`,
`opts.PublishFaultEvents()`. No ServiceDefaults project: configure OpenTelemetry in each host (Api, Worker).
