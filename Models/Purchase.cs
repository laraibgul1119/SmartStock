using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SmartStock.Models
{
    /// <summary>
    /// Stock received from a supplier. Recording a purchase increases the
    /// on-hand quantity of every line and keeps a permanent paper trail.
    /// </summary>
    public class Purchase
    {
        public int Id { get; set; }

        [Required, StringLength(40)]
        public string PurchaseNumber { get; set; } = string.Empty;

        public DateTime PurchasedAt { get; set; } = DateTime.Now;

        public int? SupplierId { get; set; }
        public Supplier? Supplier { get; set; }

        /// <summary>Supplier name captured at the time of purchase.</summary>
        [StringLength(120)]
        public string SupplierName { get; set; } = string.Empty;

        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalAmount { get; set; }

        [StringLength(450)]
        public string? RecordedById { get; set; }

        [StringLength(120)]
        public string? RecordedByName { get; set; }

        [StringLength(300)]
        public string? Notes { get; set; }

        public List<PurchaseItem> Items { get; set; } = new();
    }
}
