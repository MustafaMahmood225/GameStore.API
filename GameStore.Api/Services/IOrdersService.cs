using GameStore.Api.Dtos;

namespace GameStore.Api.Services
{
    public interface IOrdersService
    {
        Task<CreateOrderResult> CreateOrderAsync(int userId, CreateOrderDTO order, Guid? idempotencyKey);
        Task<List<OrderDTO>> GetOrdersAsync(int userId);
        Task<OrderDTO?> GetOrderByIdAsync(int userId, int orderId);
        Task<CancelOrderStatus> CancelOrderAsync(int userId, int orderId);
    }
}
