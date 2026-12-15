using GameStore.Api.Dtos;

namespace GameStore.Api.Services
{
    public record CreateOrderResult
        (
        CreateOrderStatus Status,
        OrderDTO? Order = null,
        string? ErrorMessage = null
        );
    
}
