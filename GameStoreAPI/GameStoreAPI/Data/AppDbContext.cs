using Microsoft.EntityFrameworkCore;
using GameStoreAPI.Models;

namespace GameStoreAPI.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<Customer> Customers { get; set; }
        public DbSet<Game> Games { get; set; }
        public DbSet<Sale> Sales { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            
            modelBuilder.Entity<Customer>().ToTable("customer");
            modelBuilder.Entity<Game>().ToTable("game");
            modelBuilder.Entity<Sale>().ToTable("sale");

            
            modelBuilder.Entity<Sale>()
                .HasOne(s => s.Customer)    
                .WithMany(c => c.Sales)
                .HasForeignKey(s => s.CustomerId);

            modelBuilder.Entity<Sale>()
                .HasOne(s => s.Game)        
                .WithMany(g => g.Sales)
                .HasForeignKey(s => s.GameId);

            
            modelBuilder.Entity<Customer>()
                .HasIndex(c => c.Email)
                .IsUnique();

            
            modelBuilder.Entity<Game>()
                .Property(g => g.Price)
                .HasPrecision(10, 2);
        }
    }
}