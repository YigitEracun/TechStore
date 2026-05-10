namespace TechStore.Models
{
    public class Product
    {
        public int ProductId { get; set; }

        public string ProductName { get; set; } = null!;

        public string? SKU { get; set; }

        public string? Brand { get; set; }

        public decimal CostPrice { get; set; }

        public decimal SalePrice { get; set; }

        public int StockQuantity { get; set; } = 0;

        public int MinStockLevel { get; set; } = 5;

        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public ICollection<ProductAttributeValue>? AttributeValues { get; set; }
        public ICollection<StockMovement>? StockMovements { get; set; }
        public ICollection<OrderItem>? OrderItems { get; set; }
    }
}
