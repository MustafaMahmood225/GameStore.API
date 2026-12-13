using GameStore.Api.Dtos;
using GameStore.Api.Services;
using System.Security.Claims;
using GameStore.Api.Auth;

namespace GameStore.Api.Endpoints
{
    public static class OrdersEndpoints
    {
        public static void MapOrdersEndpoints(this WebApplication app)
        {
            // every endpoint in this group needs a logged-in user (any role)
            var group = app.MapGroup("/orders").RequireAuthorization();

            // POST /orders
            group.MapPost("/", async (CreateOrderDTO order, ClaimsPrincipal user, IOrdersService ordersService) => // claims principal is the user that is logged in
            {
                var userId = user.GetUserId();
                if (userId is null)
                {
                    return Results.Unauthorized();
                }

                var result = await ordersService.CreateOrderAsync(userId.Value, order);

                return result.Status switch
                {
                    CreateOrderStatus.Success => Results.Created($"/orders/{result.Order!.Id}", result.Order),
                    CreateOrderStatus.GameNotFound => Results.BadRequest(result.ErrorMessage),
                    CreateOrderStatus.NotEnoughStock => Results.Conflict(result.ErrorMessage),
                    _ => Results.Problem("An unexpected error occurred.")
                };
            });

        }
    }
}
