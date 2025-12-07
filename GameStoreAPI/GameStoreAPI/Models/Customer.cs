using System.ComponentModel.DataAnnotations.Schema;

namespace GameStoreAPI.Models
{
    [Table("customer")]
    public class Customer
    {
        [Column("id")]
        public int Id { get; set; }

        [Column("nick_name")]
        public string NickName { get; set; }

        [Column("email")]
        public string Email { get; set; }

        public virtual ICollection<Sale> Sales { get; set; }
    }
}
