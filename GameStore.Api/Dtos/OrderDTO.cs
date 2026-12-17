using GameStore.Api.Models;

namespace GameStore.Api.Dtos
{
    public record OrderDTO
    (
        int Id,
        DateTime CreatedAt,
        OrderStatus Status,
        decimal Total,
        List<OrderItemDTO> Items
    );  

}
