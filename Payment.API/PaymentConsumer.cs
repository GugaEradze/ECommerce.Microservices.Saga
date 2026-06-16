using MassTransit;
using ECommerce.Shared;

namespace Payment.API;

public class ProcessPaymentConsumer : IConsumer<ProcessPaymentCommand>
{
    public async Task Consume(ConsumeContext<ProcessPaymentCommand> context)
    {
        var msg = context.Message;

        if (msg.Amount == 999)
        {
            await context.Publish(new PaymentFailedEvent
            {
                OrderId = msg.OrderId,
                Reason = "არასაკმარისი ბალანსი ანგარიშზე!"
            });
        }
        else
        {
            await context.Publish(new PaymentSuccessEvent { OrderId = msg.OrderId });
        }
    }
}