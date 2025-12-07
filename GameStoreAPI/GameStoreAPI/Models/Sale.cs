using System.ComponentModel.DataAnnotations.Schema;

namespace GameStoreAPI.Models
{
    [Table("sale")]
    public class Sale
    {
        [Column("id")]
        public int Id { get; set; }

        [Column("customer_id")]
        public int CustomerId { get; set; }

        public virtual Customer Customer { get; set; }

        [Column("game_id")]
        public int GameId { get; set; }

        public virtual Game Game { get; set; }

        [Column("sale_date")]
        public DateTime SaleDate { get; set; } = DateTime.UtcNow;

        [Column("quantity")]
        public int Quantity { get; set; } = 1;
    }
}
