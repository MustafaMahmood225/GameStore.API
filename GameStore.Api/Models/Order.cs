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
    }
}
