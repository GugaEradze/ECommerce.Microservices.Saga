using MassTransit;
using Marten;
using Order.API;
using ECommerce.Shared;
using Microsoft.AspNetCore.Mvc;

Environment.SetEnvironmentVariable("ASPNETCORE_URLS", "http://localhost:5001");

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMarten(options =>
{
    options.Connection("Host=localhost;Port=5432;Database=ECommerceDB;Username=postgres;Password=postgres_password");
    options.AutoCreateSchemaObjects = Weasel.Core.AutoCreate.All;
});

builder.Services.AddMassTransit(x =>
{
    x.AddSagaStateMachine<OrderStateMachine, OrderSagaState>()
        .InMemoryRepository(); 

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host("localhost", "/", h =>
        {
            h.Username("guest");
            h.Password("guest");
        });

        cfg.ConfigureEndpoints(context);
    });
});

var app = builder.Build();

app.MapPost("/api/orders", async (IDocumentSession session, IPublishEndpoint publishEndpoint, [FromBody] CreateOrderDto dto) =>
{
    var orderId = Guid.NewGuid();

    var orderCreatedEvent = new OrderCreatedEvent
    {
        OrderId = orderId,
        ProductId = dto.ProductId,
        Quantity = dto.Quantity,
        Price = dto.Price
    };

    session.Events.StartStream<OrderSagaState>(orderId, orderCreatedEvent);
    await session.SaveChangesAsync();

    await publishEndpoint.Publish(orderCreatedEvent);

    return Results.Accepted($"/api/orders/{orderId}", new { orderId, status = "შეკვეთის დამუშავება დაიწყო..." });
});

app.Run();

public record CreateOrderDto(string ProductId, int Quantity, decimal Price);