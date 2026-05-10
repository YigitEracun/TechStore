namespace TechStore.Models
{
    public class Order
    {
        public int OrderId { get; set; }

        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public decimal TotalPrice { get; set; } = 0;

        /// <summary>Pending / Completed / Cancelled</summary>
        public string Status { get; set; } = "Pending";

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public ICollection<OrderItem>? OrderItems { get; set; }
    }
}
