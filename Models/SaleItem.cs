using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SmartStock.Models
{
    public class SaleItem
    {
        public int Id { get; set; }

        public int SaleId { get; set; }
        public Sale Sale { get; set; } = null!;

        public int ProductId { get; set; }
        public Product Product { get; set; } = null!;

        /// <summary>Product name captured at the time of sale so history never drifts.</summary>
        [StringLength(150)]
        public string ProductName { get; set; } = string.Empty;

        public int Quantity { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal UnitPrice { get; set; }

        /// <summary>Purchase cost captured at the time of sale, used for profit reports.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal UnitCost { get; set; }

        [NotMapped]
        public decimal LineTotal => Quantity * UnitPrice;

        [NotMapped]
        public decimal LineCost => Quantity * UnitCost;

        [NotMapped]
        public decimal LineProfit => LineTotal - LineCost;
    }
}
