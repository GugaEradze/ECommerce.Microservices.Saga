using MassTransit;
using Grpc.Core;
using Inventory.API;
using Inventory.API.Protos;

Environment.SetEnvironmentVariable("ASPNETCORE_URLS", "http://localhost:5002");

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpc();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<ReserveInventoryConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host("localhost", "/", h =>
        {
            h.Username("guest");
            h.Password("guest");
        });

        cfg.ReceiveEndpoint("inventory-reservation-queue", e =>
        {
            e.ConfigureConsumer<ReserveInventoryConsumer>(context);
        });
    });
});

var app = builder.Build();

app.MapGet("/api/inventory/check", (string productId, int quantity) =>
{
    if (productId == "bad_product")
        return Results.Ok(new { isAvailable = false });

    return Results.Ok(new { isAvailable = true });
});

app.MapGrpcService<InventoryGrpcService>();

app.Run();

public class InventoryGrpcService : InventoryGrpc.InventoryGrpcBase
{
    public override Task<StockResponse> CheckStock(StockRequest request, ServerCallContext context)
    {
        bool isAvailable = request.ProductId != "bad_product";
        return Task.FromResult(new StockResponse { IsAvailable = isAvailable });
    }
}