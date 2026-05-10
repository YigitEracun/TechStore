namespace TechStore.Models
{
    public class CompatibilityRule
    {
        public int RuleId { get; set; }

        public string? RuleName { get; set; }

        public int? SourceCategoryId { get; set; }
        public Category? SourceCategory { get; set; }

        public int? TargetCategoryId { get; set; }
        public Category? TargetCategory { get; set; }

        public int? SourceAttributeId { get; set; }
        public int? TargetAttributeId { get; set; }

        /// <summary>EQUALS / LESS_THAN / GREATER_THAN</summary>
        public string? RuleType { get; set; }
    }
}
