using MassTransit;
using ECommerce.Shared;

namespace Inventory.API;

public class ReserveInventoryConsumer : IConsumer<ReserveInventoryCommand>
{
    public async Task Consume(ConsumeContext<ReserveInventoryCommand> context)
    {
        var msg = context.Message;

        if (msg.ProductId == "bad_product")
        {
            await context.Publish(new InventoryReservationFailedEvent
            {
                OrderId = msg.OrderId,
                Reason = "პროდუქტი საწყობში არ არის!"
            });
        }
        else
        {
            await context.Publish(new InventoryReservedEvent { OrderId = msg.OrderId });
        }
    }
}