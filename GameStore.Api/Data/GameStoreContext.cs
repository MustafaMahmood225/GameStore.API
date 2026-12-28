using GameStore.Api.Models;
using GameStore.Api.Auth;
using Microsoft.EntityFrameworkCore;

namespace GameStore.Api.Data
    // this class will act as our DB context this will be used to query and save instances between api and database
{
    
    public class GameStoreContext(DbContextOptions<GameStoreContext> options) 
        : DbContext(options) //inherit from dbcontext and also pass its options to tell class how to connect to database
    {
        public DbSet<Game> Games => Set<Game>(); // DBset represents a table in database the will store game objects,
                                                 // games is the property that will be refered when we interact with the table
                                                 // the arrow is basically a return statement
                                                 // the set basically says find the toold nedeed to work with game objects and hand them to games

        public DbSet<Genre> Genres => Set<Genre>();

        public DbSet<User> Users => Set<User>();

        public DbSet<Order> Orders => Set<Order>();

        public DbSet<OrderItem> OrderItems => Set<OrderItem>();

        // WHY: OnModelCreating is where you describe how your C# classes map to database
        // columns. The Fluent API (the chained .Property(...).HasX() calls) is more powerful
        // than attributes and keeps database rules out of your model classes.
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // WHY: Matches the [StringLength(50)] on the DTOs, so the database model and the
            // API rules agree. Without it, the column has no declared length.
            modelBuilder.Entity<Game>()
                .Property(game => game.Name)
                .HasMaxLength(50);

            // WHY: Precision (18, 2) means up to 18 digits total, 2 after the decimal point,
            // which is the standard for money. Never store prices as float/double, because
            // they round badly (0.1 + 0.2 != 0.3).
            modelBuilder.Entity<Game>()
                .Property(game => game.Price)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Game>()
                .HasIndex(game => game.ReleaseDate);
             // WHY: Indexing ReleaseDate makes sorting by it faster, which is important for
             // the /games?sortBy=ReleaseDate endpoint.

            modelBuilder.Entity<Game>()
                .HasIndex(game => game.Name); // WHY: Indexing Name makes filtering by it faster, which is important for
                                                 // the /games?sortBy=Name endpoint.

            modelBuilder.Entity<Game>()
                .HasIndex(game => new { game.GenreId, game.ReleaseDate }); // composite index for ReleaseDate and GenreId to make filtering by both faster
                

            // WHY: Genre names should also have a limit, and a unique index stops two genres
            // with the same name from being inserted.
            modelBuilder.Entity<Genre>()
                .Property(genre => genre.Name)
                .HasMaxLength(50);

            modelBuilder.Entity<Genre>()
                .HasIndex(genre => genre.Name)
                .IsUnique();

            modelBuilder.Entity<User>()
                .Property(user => user.Username)
                .HasMaxLength(50);

            modelBuilder.Entity<User>()
                .HasIndex(user => user.Username)
                .IsUnique();

            modelBuilder.Entity<User>()
                .Property(user => user.Role)
                .HasMaxLength(20)
                .HasDefaultValue(Roles.User); // Set default role to "User"

            modelBuilder.Entity<Game>()
                .ToTable(table => table.HasCheckConstraint("CK_Games_Stock_NonNegative", "\"Stock\" >= 0")); // Add a check constraint to ensure Stock is non-negative

            modelBuilder.Entity<Order>()
                .Property(order => order.Total)
                .HasPrecision(18, 2); // Set precision for TotalPrice in Orders

            modelBuilder.Entity<OrderItem>()
                .Property(orderItem => orderItem.UnitPrice)
                .HasPrecision(18, 2); // Set precision for UnitPrice in OrderItem

            modelBuilder.Entity<OrderItem>()
                .ToTable(table => table.HasCheckConstraint("CK_OrderItems_Quantity_Positive", "\"Quantity\" > 0")); // Add a check constraint to ensure Quantity is positive

            modelBuilder.Entity<OrderItem>()
                .HasOne(orderItem => orderItem.Game)
                .WithMany()
                .HasForeignKey(orderItem => orderItem.GameId)
                .OnDelete(DeleteBehavior.Restrict); // Prevent deletion of a Game if it is referenced by an OrderItem

            modelBuilder.Entity<Order>()
                .HasOne(order => order.User)
                .WithMany()
                .HasForeignKey(order => order.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Order>()
               .HasMany(order => order.Items)
               .WithOne(item => item.Order)
               .HasForeignKey(item => item.OrderId)
               .OnDelete(DeleteBehavior.Cascade); // deleting an order deletes its lines

            modelBuilder.Entity<Order>()
                .Property(order => order.Status)
                .HasConversion<string>() // Store enum as string in the database
                .HasMaxLength(20); // Set max length for the Status column

            modelBuilder.Entity<Order>()
                .Property(order => order.Version)
                .IsRowVersion(); // Mark Version as a concurrency token for optimistic concurrency control

            modelBuilder.Entity<Order>()
                .HasIndex(order => new { order.UserId, order.IdempotencyKey }) // each user can use a key only once
                .IsUnique(); // Ensure IdempotencyKey is unique across users to prevent duplicate orders with the same key
        }
    }
}
