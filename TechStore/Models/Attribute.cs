namespace TechStore.Models
{
    public class Attribute
    {
        public int AttributeId { get; set; }

        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        public string AttributeName { get; set; } = null!;

        /// <summary>Text / Number / Boolean</summary>
        public string? DataType { get; set; }

        public ICollection<ProductAttributeValue>? ProductAttributeValues { get; set; }
    }
}
