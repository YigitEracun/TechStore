namespace TechStore.Models
{
    public class StockMovement
    {
        public int MovementId { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        public int Quantity { get; set; }

        /// <summary>IN / OUT</summary>
        public string Type { get; set; } = null!;

        public string? Reason { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
