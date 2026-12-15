using System.ComponentModel.DataAnnotations;

namespace GameStore.Api.Dtos
{
    public record CreateOrderDTO
    (
        [Required][MinLength(1)] List<CreateOrderItemDTO> Items
    );
}
