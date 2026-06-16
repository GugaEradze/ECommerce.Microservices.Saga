using MassTransit;
using Payment.API;

Environment.SetEnvironmentVariable("ASPNETCORE_URLS", "http://localhost:5003");

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<ProcessPaymentConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host("localhost", "/", h =>
        {
            h.Username("guest");
            h.Password("guest");
        });

        cfg.ReceiveEndpoint("payment-processing-queue", e =>
        {
            e.ConfigureConsumer<ProcessPaymentConsumer>(context);
        });
    });
});

var app = builder.Build();

app.MapGet("/", () => "Payment API მუშაობს!");

app.Run();