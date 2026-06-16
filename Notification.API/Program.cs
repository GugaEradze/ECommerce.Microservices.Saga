using MassTransit;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;
using System.Text.Json;
using Notification.API.Consumers;

Environment.SetEnvironmentVariable("ASPNETCORE_URLS", "http://localhost:5004");

BsonSerializer.RegisterSerializer(new GuidSerializer(GuidRepresentation.Standard));

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});

// ✅ Security გამოსწორება: პაროლები მოდის appsettings-დან
var mongoConnStr = builder.Configuration.GetConnectionString("MongoDb")
    ?? throw new InvalidOperationException("MongoDB კონექშენ სტრინგი არ მოიძებნა!");

var rabbitHost = builder.Configuration["RabbitMq:Host"] ?? "localhost";
var rabbitUser = builder.Configuration["RabbitMq:Username"] ?? "guest";
var rabbitPass = builder.Configuration["RabbitMq:Password"] ?? "guest";

// ✅ DIP გამოსწორება: MongoClient იქმნება მხოლოდ ერთხელ (Singleton) და ნაწილდება
builder.Services.AddSingleton<IMongoClient>(new MongoClient(mongoConnStr));
builder.Services.AddScoped(sp =>
{
    var client = sp.GetRequiredService<IMongoClient>();
    return client.GetDatabase("NotificationDB");
});

builder.Services.AddMassTransit(x =>
{
    // ✅ SRP გამოსწორება: 1 კლასის ნაცვლად ვარეგისტრირებთ 4 დამოუკიდებელ Consumer-ს
    x.AddConsumer<OrderCreatedConsumer>();
    x.AddConsumer<InventoryReservedConsumer>();
    x.AddConsumer<PaymentSuccessConsumer>();
    x.AddConsumer<PaymentFailedConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(rabbitHost, "/", h =>
        {
            h.Username(rabbitUser);
            h.Password(rabbitPass);
        });

        cfg.ReceiveEndpoint("notification-logs-queue", e =>
        {
            e.ConfigureConsumer<OrderCreatedConsumer>(context);
            e.ConfigureConsumer<InventoryReservedConsumer>(context);
            e.ConfigureConsumer<PaymentSuccessConsumer>(context);
            e.ConfigureConsumer<PaymentFailedConsumer>(context);
        });
    });
});

var app = builder.Build();

// ✅ DIP გამოსწორება: IMongoDatabase პირდაპირ შემოდის პარამეტრად (აღარ იქმნება ყოველ მოთხოვნაზე)
app.MapGet("/api/notifications/{orderId}", async (string orderId, IMongoDatabase database) =>
{
    var collection = database.GetCollection<NotificationLog>("Logs");

    if (Guid.TryParse(orderId, out Guid guid))
    {
        var logs = await collection.Find(x => x.OrderId == guid).ToListAsync();
        return Results.Ok(logs);
    }

    return Results.BadRequest("არასწორი Order ID ფორმატი");
});

app.Run();

namespace Notification.API.Consumers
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

    // საბაზისო კლასი, რომ კოდი არ გავაორმაგოთ (DRY პრინციპი)
    public abstract class BaseNotificationConsumer
    {
        protected readonly IMongoCollection<NotificationLog> _collection;

        protected BaseNotificationConsumer(IMongoDatabase database)
        {
            _collection = database.GetCollection<NotificationLog>("Logs");
        }

        protected async Task SaveLog(Guid orderId, string message)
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

    // 1. მხოლოდ შეკვეთის შექმნაზე პასუხისმგებელი კლასი
    public class OrderCreatedConsumer : BaseNotificationConsumer, IConsumer<ECommerce.Shared.OrderCreatedEvent>
    {
        public OrderCreatedConsumer(IMongoDatabase db) : base(db) { }
        public async Task Consume(ConsumeContext<ECommerce.Shared.OrderCreatedEvent> context) =>
            await SaveLog(context.Message.OrderId, $"შეკვეთა დარეგისტრირდა სისტემაში. პროდუქტი: {context.Message.ProductId}, რაოდენობა: {context.Message.Quantity}");
    }

    // 2. მხოლოდ ინვენტარის დარეზერვებაზე პასუხისმგებელი კლასი
    public class InventoryReservedConsumer : BaseNotificationConsumer, IConsumer<ECommerce.Shared.InventoryReservedEvent>
    {
        public InventoryReservedConsumer(IMongoDatabase db) : base(db) { }
        public async Task Consume(ConsumeContext<ECommerce.Shared.InventoryReservedEvent> context) =>
            await SaveLog(context.Message.OrderId, "საწყობში პროდუქტი წარმატებით დარეზერვდა.");
    }

    // 3. წარმატებულ გადახდაზე პასუხისმგებელი კლასი
    public class PaymentSuccessConsumer : BaseNotificationConsumer, IConsumer<ECommerce.Shared.PaymentSuccessEvent>
    {
        public PaymentSuccessConsumer(IMongoDatabase db) : base(db) { }
        public async Task Consume(ConsumeContext<ECommerce.Shared.PaymentSuccessEvent> context) =>
            await SaveLog(context.Message.OrderId, "გადახდა წარმატებით შესრულდა. შეკვეთა დასრულებულია!");
    }

    // 4. ჩავარდნილ გადახდაზე პასუხისმგებელი კლასი
    public class PaymentFailedConsumer : BaseNotificationConsumer, IConsumer<ECommerce.Shared.PaymentFailedEvent>
    {
        public PaymentFailedConsumer(IMongoDatabase db) : base(db) { }
        public async Task Consume(ConsumeContext<ECommerce.Shared.PaymentFailedEvent> context) =>
            await SaveLog(context.Message.OrderId, $"გადახდა ჩავარდა! მიზეზი: {context.Message.Reason}");
    }
}