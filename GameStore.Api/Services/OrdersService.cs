using GameStore.Api.Data;
using GameStore.Api.Dtos;
using GameStore.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace GameStore.Api.Services
{
    public class OrdersService(GameStoreContext dbContext, ILogger<OrdersService> logger) : IOrdersService
    {
        public async Task<CreateOrderResult> CreateOrderAsync(int userId, CreateOrderDTO newOrder)
        {
            // the below will set a lock on the database until the transaction is committed,
            // so that no other transaction can change the stock of the games in this order until this transaction is finished
            await using var transaction = await dbContext.Database.BeginTransactionAsync();

            // Implementation for creating an order
            // every game id in the order should be checked if it exists and if there is enough stock
            var gameIds = newOrder.Items.Select(i => i.GameId).Distinct().ToList();

            // one query loads them all, and its tracked since stock changes
            // since LINQ does not support FOR UPDATE, we use FromSql to lock the rows for update
            var games = await dbContext.Games.
                FromSql($"SELECT * FROM \"Games\" WHERE \"Id\" = ANY({gameIds}) ORDER BY \"Id\" FOR UPDATE").
                ToDictionaryAsync(g => g.Id);

            // if the count of games is not equal to the count of gameIds then one or more games were not found
            if (games.Count != gameIds.Count)
            {
                var missingGameId = gameIds.First(id => !games.ContainsKey(id));

                logger.LogWarning("order failed: game with id {GameId} not found", missingGameId);

                return new CreateOrderResult(CreateOrderStatus.GameNotFound, null, $"Game with id {missingGameId} not found.");
            }

            var order = new Order { UserId = userId };

            // check if there is enough stock for each game in the order
            foreach (var item in newOrder.Items)
            {
                var game = games[item.GameId];
                if (game.Stock < item.Quantity)
                {
                    logger.LogWarning("order failed: not enough stock for game {GameId}. Requested {Requested}, available {Available}", game.Id, item.Quantity, game.Stock);
                    return new CreateOrderResult(CreateOrderStatus.NotEnoughStock, null, $"Not enough stock for game {game.Name}.");
                }
                // reduce the stock
                game.Stock -= item.Quantity;
                // add the order item
                order.Items.Add(new OrderItem
                {
                    GameId = item.GameId,
                    Quantity = item.Quantity,
                    UnitPrice = game.Price
                });
            }
            // calculate the total price of the order
            order.Total = order.Items.Sum(i => i.Quantity * i.UnitPrice);

            // add the order to the database
            dbContext.Orders.Add(order);
            await dbContext.SaveChangesAsync();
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
    }
}
