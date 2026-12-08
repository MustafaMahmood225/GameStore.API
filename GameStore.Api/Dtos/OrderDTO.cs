namespace GameStore.Api.Dtos
{
    public record OrderDTO
    (
        int Id,
        DateTime CreatedAt,
        decimal Total,
        List<OrderItemDTO> Items
    );  

}
