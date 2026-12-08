using System.ComponentModel.DataAnnotations;

namespace GameStore.Api.Dtos
{
    public record CreateOrderItemDTO
    (
        [Range(1, int.MaxValue)] int GameId,
        [Range(1, 10)] int Quantity
    );
}
