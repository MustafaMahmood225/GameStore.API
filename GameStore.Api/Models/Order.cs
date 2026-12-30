namespace GameStore.Api.Models
{
    public class Order
    {
        public int Id { get; set; }

        public User? User { get; set; }

        public int UserId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public decimal Total { get; set; }

        public List<OrderItem> Items { get; set; } = [];
        // every new order will have a status of placed by default
        public OrderStatus Status { get; set; } = OrderStatus.Placed;
        public uint Version { get; set; }

        public Guid? IdempotencyKey { get; set; } // optional property (?) to store the idempotency key for the order
    }
}
