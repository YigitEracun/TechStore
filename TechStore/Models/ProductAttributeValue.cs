namespace TechStore.Models
{
    public class ProductAttributeValue
    {
        public int ValueId { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        public int AttributeId { get; set; }
        public Attribute? Attribute { get; set; }

        public string? AttributeValue { get; set; }
    }
}
