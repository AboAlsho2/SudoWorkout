using NotificationService.Configuration;
using NotificationService.Endpoints;
using NotificationService.Idempotency;
using NotificationService.Messaging;
using NotificationService.Notifications;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddOptions<RabbitMQOptions>()
    .Bind(builder.Configuration.GetSection(RabbitMQOptions.SectionName))
    .Validate(
        options =>
            !string.IsNullOrWhiteSpace(options.Host) &&
            options.Port > 0 &&
            options.Port <= 65535 &&
            !string.IsNullOrWhiteSpace(options.Username) &&
            !string.IsNullOrWhiteSpace(options.Password),
        "RabbitMQ configuration is invalid.")
    .Validate(
        options => options.PrefetchCount is > 0 and <= 1000,
        "RabbitMQ:PrefetchCount must be between 1 and 1000.")
    .Validate(
        options => options.MaxRetries is >= 0 and <= 20,
        "RabbitMQ:MaxRetries must be between 0 and 20.")
    .Validate(
        options => options.RetryDelayMilliseconds is >= 0 and <= 600_000,
        "RabbitMQ:RetryDelayMilliseconds must be between 0 and 600000.")
    .Validate(
        options => options.ReconnectDelayMilliseconds is >= 100 and <= 600_000,
        "RabbitMQ:ReconnectDelayMilliseconds must be between 100 and 600000.")
    .ValidateOnStart();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ConsumerHealthState>();
builder.Services.AddSingleton<IProcessedMessageStore, InMemoryProcessedMessageStore>();
builder.Services.AddSingleton<ITrainingSessionCompletedNotificationRenderer, TrainingSessionCompletedNotificationRenderer>();
builder.Services.AddSingleton<INotificationChannel, LoggingNotificationChannel>();
builder.Services.AddSingleton<TrainingSessionCompletedHandler>();

builder.Services.AddHostedService<RabbitMQConsumer>();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    Service = "NotificationService",
    Message = "Notification Service is running!"
}));

app.MapHealthEndpoints();

app.Run();
