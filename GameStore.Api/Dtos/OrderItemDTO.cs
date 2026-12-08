namespace GameStore.Api.Dtos
{
    public record OrderItemDTO
    (
        int GameId,
        string GameName,
        int Quantity,
        decimal UnitPrice
    );

}
