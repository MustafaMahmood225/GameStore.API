using GameStore.Api.Data;
using GameStore.Api.Dtos;
using GameStore.Api.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GameStore.Api.Services
{
    public class OrdersService(GameStoreContext dbContext, ILogger<OrdersService> logger) : IOrdersService
    {
        public async Task<CreateOrderResult> CreateOrderAsync(int userId, CreateOrderDTO newOrder, Guid? idempotencyKey)
        {
            // a retry with a known key gets the first order back
            if (idempotencyKey is not null)
            {
                var existingOrder = await FindOrderByKeyAsync(userId, idempotencyKey.Value);

                if (existingOrder is not null)
                {
                    if (!HasSameItems(newOrder, existingOrder))
                    {
                        logger.LogWarning("order failed: idempotency key {IdempotencyKey} was already used for order {OrderId}", idempotencyKey, existingOrder.Id);

                        return new CreateOrderResult(CreateOrderStatus.KeyReused, null, $"Idempotency key {idempotencyKey} was reused with different order items.");
                    }

                    logger.LogInformation("found existing order {OrderId} for user {UserId} with idempotency key {IdempotencyKey}", existingOrder.Id, userId, idempotencyKey);

                    return new CreateOrderResult(CreateOrderStatus.Success, Order: existingOrder);
                }
            }

            // keeps the stock updates and the new order together: all saved, or none
            await using var transaction = await dbContext.Database.BeginTransactionAsync();

            // Implementation for creating an order
            // every game id in the order should be checked if it exists and if there is enough stock
            var gameIds = newOrder.Items.Select(i => i.GameId).Distinct().ToList();

            // one plain read for names, prices and to check the games exist; stock is changed by the UPDATE below
            var games = await dbContext.Games
                .Where(game => gameIds.Contains(game.Id))
                .AsNoTracking()
                .ToDictionaryAsync(game => game.Id);

            // if the count of games is not equal to the count of gameIds then one or more games were not found
            if (games.Count != gameIds.Count)
            {
                var missingGameId = gameIds.First(id => !games.ContainsKey(id));

                logger.LogWarning("order failed: game with id {GameId} not found", missingGameId);

                return new CreateOrderResult(CreateOrderStatus.GameNotFound, null, $"Game with id {missingGameId} not found.");
            }

            var order = new Order { UserId = userId, IdempotencyKey = idempotencyKey };

            // only add the order lines
            foreach (var item in newOrder.Items)
            {
                var game = games[item.GameId];
                
                order.Items.Add(new OrderItem
                {
                    GameId = item.GameId,
                    Quantity = item.Quantity,
                    UnitPrice = game.Price
                });
            }

            // calculate the total price of the order
            order.Total = order.Items.Sum(item => item.Quantity * item.UnitPrice);

            // save the order first so a repeated key is caught before the stock is updated
            dbContext.Orders.Add(order);

            try
            {
                await dbContext.SaveChangesAsync();

            }
            catch (DbUpdateException ex) when (idempotencyKey is not null && ex.InnerException is PostgresException { SqlState:PostgresErrorCodes.UniqueViolation })
            {
                // this attempt is over, undo it
                await transaction.RollbackAsync();

                var existingOrder = await FindOrderByKeyAsync(userId, idempotencyKey.Value);

                if (existingOrder is null)
                {
                    throw;
                }

                if (!HasSameItems(newOrder, existingOrder))
                {
                    logger.LogWarning("order failed: idempotency key {IdempotencyKey} was already used for order {OrderId}", idempotencyKey, existingOrder.Id);

                    return new CreateOrderResult(CreateOrderStatus.KeyReused, null, $"Idempotency key {idempotencyKey} was reused with different order items.");
                }

                logger.LogInformation("Duplicate request at the same moment, returning order {OrderId} for user {UserId}", existingOrder.Id, userId);

                return new CreateOrderResult(CreateOrderStatus.Success, Order: existingOrder);
            }
            // take the stock in game id order to avoid deadlocks
            foreach (var item in order.Items.OrderBy(i => i.GameId))
            {
                var game = games[item.GameId];

                var updatedRows = await dbContext.Games
                    .Where(g => g.Id == item.GameId && g.Stock >= item.Quantity)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(g => g.Stock, g => g.Stock - item.Quantity));

                if (updatedRows == 0)
                {
                    logger.LogWarning("order failed: not enough stock for game {GameId}. Requested {Requested}", item.GameId, item.Quantity);
                    return new CreateOrderResult(CreateOrderStatus.NotEnoughStock, null, $"Not enough stock for game {game.Name}.");
                }
            }
            // commit the transaction and remove the lock
            await transaction.CommitAsync();

            logger.LogInformation("created order {OrderId} for user {UserId}", order.Id, userId);

            //map response to DTO
            var orderDto = new OrderDTO(
                order.Id,
                order.CreatedAt,
                order.Status,
                order.Total,
                order.Items.Select(i => new OrderItemDTO(i.GameId, games[i.GameId].Name, i.Quantity, i.UnitPrice)).ToList());


            return new CreateOrderResult(CreateOrderStatus.Success, Order: orderDto);

        }
        public async Task<List<OrderDTO>> GetOrdersAsync(int userId)
        {
            return await dbContext.Orders
                .Where(order => order.UserId == userId)
                .OrderByDescending(order => order.CreatedAt)
                .ThenByDescending(order => order.Id)
                .Select(order => new OrderDTO(
                    order.Id,
                    order.CreatedAt,
                    order.Status,
                    order.Total,
                    order.Items
                    .OrderBy(item => item.Id) //lines in the order they were added, not by game id
                    .Select(item => new OrderItemDTO(item.GameId, item.Game!.Name, item.Quantity, item.UnitPrice)).ToList()
                ))
                .AsNoTracking()
                .ToListAsync();
        }
        public async Task<OrderDTO?> GetOrderByIdAsync(int userId, int orderId)
        {
            return await dbContext.Orders
                .Where(order => order.UserId == userId && order.Id == orderId)
                .Select(order => new OrderDTO(
                    order.Id,
                    order.CreatedAt,
                    order.Status,
                    order.Total,
                    order.Items
                    .OrderBy(item => item.Id) //lines in the order they were added, not by game id
                    .Select(item => new OrderItemDTO(item.GameId, item.Game!.Name, item.Quantity, item.UnitPrice)).ToList()
                ))
                .AsNoTracking()
                .FirstOrDefaultAsync();
        }

        public async Task<CancelOrderStatus> CancelOrderAsync(int userId, int orderId)
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync();
            Order? order = await dbContext.Orders
                .Include(order => order.Items)
                .FirstOrDefaultAsync(order => order.UserId == userId && order.Id == orderId);

            if (order == null)
            {
                logger.LogWarning("cancel order failed: order with id {OrderId} for user {UserId} was not found", orderId, userId);
                return CancelOrderStatus.NotFound;
            }

            if (order.Status == OrderStatus.Cancelled)
            {
                logger.LogWarning("cancel order failed: order with id {OrderId} for user {UserId} is already cancelled", orderId, userId);
                return CancelOrderStatus.AlreadyCancelled;
            }

            order.Status = OrderStatus.Cancelled;

            try
            {
                await dbContext.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogWarning("cancel order failed: order with id {OrderId} for user {UserId} has been modified by another user", orderId, userId);
                return CancelOrderStatus.AlreadyCancelled;
            }

            foreach (var item in order.Items)
            {
                await dbContext.Games
                    .Where(game => game.Id == item.GameId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(game => game.Stock, game => game.Stock + item.Quantity));
            }

            await transaction.CommitAsync();

            logger.LogInformation("cancelled order {OrderId} for user {UserId}", orderId, userId);

            return CancelOrderStatus.Success;

        }

        private async Task<OrderDTO?> FindOrderByKeyAsync(int userId, Guid key)
        {
            var orderId = await dbContext.Orders
                .Where(order => order.UserId == userId && order.IdempotencyKey == key)
                .Select(order => (int?)order.Id)
                .FirstOrDefaultAsync();
            if (orderId is null)
            {
                return null;
            }
            return await GetOrderByIdAsync(userId, orderId.Value);
        }

        private static bool HasSameItems(CreateOrderDTO newOrder, OrderDTO existingOrder)
        {
            var requested = newOrder.Items.Select(i => (i.GameId, i.Quantity)).Order();
            var existing = existingOrder.Items.Select(i => (i.GameId, i.Quantity)).Order();

            return requested.SequenceEqual(existing); // this will compare the new and existing order items for equality, ignoring the order of the items in the list
        }
    }
}
