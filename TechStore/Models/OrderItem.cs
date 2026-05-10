namespace TechStore.Models
{
    public class OrderItem
    {
        public int OrderItemId { get; set; }

        public int OrderId { get; set; }
        public Order? Order { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        public int Quantity { get; set; }

        /// <summary>SalePrice snapshot — sipariş anındaki fiyat korunur</summary>
        public decimal UnitPrice { get; set; }
    }
}
