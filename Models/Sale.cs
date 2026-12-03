using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SmartStock.Models
{
    public class Sale
    {
        public int Id { get; set; }

        [Required, StringLength(40)]
        public string InvoiceNumber { get; set; } = string.Empty;

        public DateTime SoldAt { get; set; } = DateTime.UtcNow;

        /// <summary>Sum of the line totals before discount and tax.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal Subtotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal AmountTendered { get; set; }

        [NotMapped]
        public decimal ChangeDue => Math.Max(0m, AmountTendered - TotalAmount);

        [StringLength(20)]
        public string PaymentMethod { get; set; } = "Cash";

        [StringLength(100)]
        public string? CustomerName { get; set; }

        [StringLength(30)]
        public string? CustomerPhone { get; set; }

        /// <summary>Identity user id of the cashier who recorded the sale.</summary>
        [StringLength(450)]
        public string? CashierId { get; set; }

        [StringLength(120)]
        public string? CashierName { get; set; }

        public List<SaleItem> Items { get; set; } = new();
    }
}
