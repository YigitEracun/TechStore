namespace TechStore.ViewModels
{
    public class DashboardViewModel
    {
        // ── KPI ────────────────────────────────────────────────────
        public int     TotalProducts       { get; set; }
        public int     LowStockCount       { get; set; }
        public int     OutOfStockCount     { get; set; }
        public int     TodayMovementsCount { get; set; }
        /// <summary>CostPrice * StockQuantity toplamı</summary>
        public decimal TotalInventoryValue { get; set; }

        // ── Alerts ─────────────────────────────────────────────────
        public List<AlertItem> LowStockProducts  { get; set; } = new();
        public List<AlertItem> OutOfStockProducts { get; set; } = new();
        public List<AlertItem> OverstockProducts  { get; set; } = new();

        // ── Chart ──────────────────────────────────────────────────
        public List<DailyMovement> Last7Days { get; set; } = new();

        // ── Top 5 ──────────────────────────────────────────────────
        public List<TopProduct> TopStockIn  { get; set; } = new();
        public List<TopProduct> TopStockOut { get; set; } = new();

        // ── Activity ───────────────────────────────────────────────
        public List<ActivityItem> RecentActivities { get; set; } = new();

        // ── Kategori ───────────────────────────────────────────────
        public List<CategoryStat> CategoryStats { get; set; } = new();

        // ── Aylık Satış ────────────────────────────────────────────
        public MonthlySalesStat ThisMonth { get; set; } = new();
        public MonthlySalesStat LastMonth { get; set; } = new();
    }

    public class AlertItem
    {
        public int    Id            { get; set; }
        public string Name          { get; set; } = "";
        public string Category      { get; set; } = "";
        public int    StockQuantity { get; set; }
        public int    MinStockLevel { get; set; }
    }

    public class DailyMovement
    {
        public string Day      { get; set; } = "";
        public string Date     { get; set; } = "";
        public int    StockIn  { get; set; }
        public int    StockOut { get; set; }
    }

    public class TopProduct
    {
        public string Name     { get; set; } = "";
        public string Category { get; set; } = "";
        public int    Total    { get; set; }
    }

    public class ActivityItem
    {
        public string Icon    { get; set; } = "";
        public string Title   { get; set; } = "";
        public string Detail  { get; set; } = "";
        public string TimeAgo { get; set; } = "";
        public string Type    { get; set; } = "";
    }

    public class CategoryStat
    {
        public string  Category     { get; set; } = "";
        public int     ProductCount { get; set; }
        public int     TotalStock   { get; set; }
        public decimal TotalValue   { get; set; }
    }

    public class MonthlySalesStat
    {
        public string MonthLabel     { get; set; } = "";
        public int    Year           { get; set; }
        public int    Month          { get; set; }
        public List<TopSalesProduct> TopProducts    { get; set; } = new();
        public decimal TotalRevenue  { get; set; }
        public int     TotalUnitsSold { get; set; }
    }

    public class TopSalesProduct
    {
        public string  Name      { get; set; } = "";
        public string  Category  { get; set; } = "";
        public int     UnitsSold { get; set; }
        public decimal Revenue   { get; set; }
    }
}
