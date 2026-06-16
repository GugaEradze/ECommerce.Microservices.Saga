using MassTransit;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

Environment.SetEnvironmentVariable("ASPNETCORE_URLS", "http://localhost:5004");

BsonSerializer.RegisterSerializer(new GuidSerializer(GuidRepresentation.Standard));

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
});

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<Notification.API.NotificationConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host("localhost", "/", h =>
        {
            h.Username("guest");
            h.Password("guest");
        });

        cfg.ReceiveEndpoint("notification-logs-queue", e =>
        {
            e.ConfigureConsumer<Notification.API.NotificationConsumer>(context);
        });
    });
});

var app = builder.Build();

app.MapGet("/api/notifications/{orderId}", async (string orderId) =>
{
    var client = new MongoClient("mongodb://mongo_user:mongo_password@localhost:27017");
    var database = client.GetDatabase("NotificationDB");
    var collection = database.GetCollection<Notification.API.NotificationLog>("Logs");

    if (Guid.TryParse(orderId, out Guid guid))
    {
        var logs = await collection.Find(x => x.OrderId == guid).ToListAsync();
        return Results.Ok(logs);
    }

    return Results.BadRequest("არასწორი Order ID ფორმატი");
});

app.Run();

namespace Notification.API
{
    public class NotificationLog
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("orderId")]
        [BsonRepresentation(BsonType.String)]
        public Guid OrderId { get; set; }

        [BsonElement("message")]
        public string Message { get; set; } = string.Empty;

        [BsonElement("timestamp")]
        public DateTime Timestamp { get; set; }
    }

    public class NotificationConsumer :
        IConsumer<ECommerce.Shared.OrderCreatedEvent>,
        IConsumer<ECommerce.Shared.InventoryReservedEvent>,
        IConsumer<ECommerce.Shared.PaymentSuccessEvent>,
        IConsumer<ECommerce.Shared.PaymentFailedEvent>
    {
        private readonly IMongoCollection<NotificationLog> _collection;

        public NotificationConsumer()
        {
            var client = new MongoClient("mongodb://mongo_user:mongo_password@localhost:27017");
            var database = client.GetDatabase("NotificationDB");
            _collection = database.GetCollection<NotificationLog>("Logs");
        }

        public async Task Consume(ConsumeContext<ECommerce.Shared.OrderCreatedEvent> context)
        {
            await SaveLog(context.Message.OrderId, $"შეკვეთა დარეგისტრირდა სისტემაში. პროდუქტი: {context.Message.ProductId}, რაოდენობა: {context.Message.Quantity}");
        }

        public async Task Consume(ConsumeContext<ECommerce.Shared.InventoryReservedEvent> context)
        {
            await SaveLog(context.Message.OrderId, "საწყობში პროდუქტი წარმატებით დარეზერვდა.");
        }

        public async Task Consume(ConsumeContext<ECommerce.Shared.PaymentSuccessEvent> context)
        {
            await SaveLog(context.Message.OrderId, "გადახდა წარმატებით შესრულდა. შეკვეთა დასრულებულია!");
        }

        public async Task Consume(ConsumeContext<ECommerce.Shared.PaymentFailedEvent> context)
        {
            await SaveLog(context.Message.OrderId, $"გადახდა ჩავარდა! მიზეზი: {context.Message.Reason}");
        }

        private async Task SaveLog(Guid orderId, string message)
        {
            var log = new NotificationLog
            {
                OrderId = orderId,
                Message = message,
                Timestamp = DateTime.UtcNow
            };
            await _collection.InsertOneAsync(log);
        }
    }
}