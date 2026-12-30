namespace GameStore.Api.Services
{
    public enum CreateOrderStatus
    {
        Success,
        GameNotFound,
        NotEnoughStock,
        KeyReused
    }
}
