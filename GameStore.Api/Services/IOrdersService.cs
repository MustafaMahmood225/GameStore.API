using GameStore.Api.Dtos;

namespace GameStore.Api.Services
{
    public interface IOrdersService
    {
        Task<CreateOrderResult> CreateOrderAsync(int userId, CreateOrderDTO order);
    }
}
