using GameStore.Api.Dtos;
using GameStore.Api.Services;
using System.Security.Claims;
using GameStore.Api.Auth;
using Microsoft.AspNetCore.Mvc;

namespace GameStore.Api.Endpoints
{
    public static class OrdersEndpoints
    {
        public static void MapOrdersEndpoints(this WebApplication app)
        {
            // every endpoint in this group needs a logged-in user (any role)
            var group = app.MapGroup("/orders").RequireAuthorization();

            // POST /orders
            group.MapPost("/", async (CreateOrderDTO order, ClaimsPrincipal user, IOrdersService ordersService, [FromHeader(Name = "Idempotency-Key")]Guid? idempotencyKey) => // claims principal is the user that is logged in
            {
                var userId = user.GetUserId();
                if (userId is null)
                {
                    return Results.Unauthorized();
                }

                var result = await ordersService.CreateOrderAsync(userId.Value, order, idempotencyKey);

                return result.Status switch
                {
                    CreateOrderStatus.Success => Results.CreatedAtRoute("GetOrder", new { orderId = result.Order!.Id }, result.Order),
                    CreateOrderStatus.GameNotFound => Results.BadRequest(result.ErrorMessage),
                    CreateOrderStatus.NotEnoughStock => Results.Conflict(result.ErrorMessage),
                    CreateOrderStatus.KeyReused => Results.UnprocessableEntity(result.ErrorMessage),
                    _ => Results.Problem("An unexpected error occurred.")
                };
            });

            // GET /orders
            group.MapGet("/", async (ClaimsPrincipal user, IOrdersService ordersService) =>
            {
                var userId = user.GetUserId();
                if (userId is null)
                {
                    return Results.Unauthorized();
                }
                var orders = await ordersService.GetOrdersAsync(userId.Value);
                return Results.Ok(orders);
            });

            // GET /orders/{orderId}
            group.MapGet("/{orderId}", async (int orderId, ClaimsPrincipal user, IOrdersService ordersService) =>
            {
                var userId = user.GetUserId();
                if (userId is null)
                {
                    return Results.Unauthorized();
                }
                var order = await ordersService.GetOrderByIdAsync(userId.Value, orderId);
                if (order is null)
                {
                    return Results.NotFound();
                }
                return Results.Ok(order);
            }).WithName("GetOrder");

            // POST /orders/{orderId}/cancel
            group.MapPost("/{orderId}/cancel", async (int orderId, ClaimsPrincipal user, IOrdersService ordersService) =>
            {
                var userId = user.GetUserId();
                if (userId is null)
                {
                    return Results.Unauthorized();
                }

                var status = await ordersService.CancelOrderAsync(userId.Value, orderId);

                return status switch
                {
                    CancelOrderStatus.Success => Results.NoContent(),
                    CancelOrderStatus.NotFound => Results.NotFound(),
                    CancelOrderStatus.AlreadyCancelled => Results.Conflict("Order is already cancelled."),
                    _ => Results.Problem("An unexpected error occurred.")
                };
            });

        }
    }
}
