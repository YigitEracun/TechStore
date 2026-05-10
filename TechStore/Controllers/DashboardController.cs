using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechStore.Data;
using TechStore.Services;
using TechStore.ViewModels;

namespace TechStore.Controllers
{
    public class DashboardController : Controller
    {
        private readonly AppDbContext        _context;
        private readonly MlAnalyticsService  _ml;

        public DashboardController(AppDbContext context, MlAnalyticsService ml)
        {
            _context = context;
            _ml      = ml;
        }

        public async Task<IActionResult> Index()
        {
            var now          = DateTime.Now;
            var todayStart   = now.Date;
            var sevenDaysAgo = todayStart.AddDays(-6);

            var products = await _context.Products
                .Include(p => p.Category)
                    .ThenInclude(c => c!.ParentCategory)
                        .ThenInclude(pc => pc!.ParentCategory)
                .ToListAsync();

            var vm = new DashboardViewModel
            {
                TotalProducts       = products.Count,
                LowStockCount       = products.Count(p => p.StockQuantity > 0 && p.StockQuantity <= p.MinStockLevel),
                OutOfStockCount     = products.Count(p => p.StockQuantity == 0),
                TotalInventoryValue = products.Sum(p => p.CostPrice * p.StockQuantity), // CostPrice bazlı
                TodayMovementsCount = await _context.StockMovements.CountAsync(m => m.CreatedAt >= todayStart)
            };

            // ── Alerts ─────────────────────────────────────────────
            vm.LowStockProducts = products
                .Where(p => p.StockQuantity > 0 && p.StockQuantity <= p.MinStockLevel)
                .OrderBy(p => p.StockQuantity).Take(10)
                .Select(p => new AlertItem { Id = p.ProductId, Name = p.ProductName, Category = p.Category?.CategoryName ?? "-", StockQuantity = p.StockQuantity, MinStockLevel = p.MinStockLevel })
                .ToList();

            vm.OutOfStockProducts = products
                .Where(p => p.StockQuantity == 0).Take(10)
                .Select(p => new AlertItem { Id = p.ProductId, Name = p.ProductName, Category = p.Category?.CategoryName ?? "-", StockQuantity = p.StockQuantity, MinStockLevel = p.MinStockLevel })
                .ToList();

            vm.OverstockProducts = products
                .Where(p => p.MinStockLevel > 0 && p.StockQuantity > p.MinStockLevel * 5)
                .OrderByDescending(p => p.StockQuantity).Take(10)
                .Select(p => new AlertItem { Id = p.ProductId, Name = p.ProductName, Category = p.Category?.CategoryName ?? "-", StockQuantity = p.StockQuantity, MinStockLevel = p.MinStockLevel })
                .ToList();

            // ── Son 7 gün IN/OUT ───────────────────────────────────
            var recentMovements = await _context.StockMovements
                .Where(m => m.CreatedAt >= sevenDaysAgo).ToListAsync();

            vm.Last7Days = Enumerable.Range(0, 7).Select(i =>
            {
                var date = sevenDaysAgo.AddDays(i);
                var day  = recentMovements.Where(m => m.CreatedAt.Date == date).ToList();
                return new DailyMovement
                {
                    Day      = date.ToString("ddd"),
                    Date     = date.ToString("dd/MM"),
                    StockIn  = day.Where(m => m.Type == "IN").Sum(m => m.Quantity),
                    StockOut = day.Where(m => m.Type == "OUT").Sum(m => m.Quantity)
                };
            }).ToList();

            // ── Top 5 ─────────────────────────────────────────────
            var allMovements = await _context.StockMovements
                .Include(m => m.Product).ThenInclude(p => p!.Category)
                .ToListAsync();

            vm.TopStockIn = allMovements.Where(m => m.Type == "IN")
                .GroupBy(m => new { m.ProductId, m.Product!.ProductName, Cat = m.Product.Category?.CategoryName ?? "-" })
                .Select(g => new TopProduct { Name = g.Key.ProductName, Category = g.Key.Cat, Total = g.Sum(m => m.Quantity) })
                .OrderByDescending(x => x.Total).Take(5).ToList();

            vm.TopStockOut = allMovements.Where(m => m.Type == "OUT")
                .GroupBy(m => new { m.ProductId, m.Product!.ProductName, Cat = m.Product.Category?.CategoryName ?? "-" })
                .Select(g => new TopProduct { Name = g.Key.ProductName, Category = g.Key.Cat, Total = g.Sum(m => m.Quantity) })
                .OrderByDescending(x => x.Total).Take(5).ToList();

            // ── Activity Feed ──────────────────────────────────────
            var recentAll = await _context.StockMovements
                .Include(m => m.Product)
                .OrderByDescending(m => m.CreatedAt).Take(15).ToListAsync();

            vm.RecentActivities = recentAll.Select(m => new ActivityItem
            {
                Icon    = m.Type == "IN" ? "📥" : "📤",
                Title   = m.Type == "IN" ? "Stock In" : "Stock Out",
                Detail  = $"{m.Product?.ProductName ?? "Unknown"} — {m.Quantity} units" +
                          (string.IsNullOrEmpty(m.Reason) ? "" : $" ({m.Reason})"),
                TimeAgo = TimeAgo(m.CreatedAt),
                Type    = m.Type == "IN" ? "in" : "out"
            }).ToList();

            // ── Kategori dağılımı — 2. seviye kategorilere göre grupla ──
            vm.CategoryStats = products
                .Where(p => p.Category != null)
                .GroupBy(p =>
                {
                    // Kategori ağacında en anlamlı seviyeyi bul:
                    // 4. seviye (Intel) → grandparent (Computer Parts)
                    // 3. seviye (DDR4)  → parent (RAM)
                    // 2. seviye (Laptops/Gaming) → kendisi
                    var cat = p.Category!;
                    if (cat.ParentCategory?.ParentCategory?.ParentCategoryId != null)
                        return cat.ParentCategory.ParentCategory.CategoryName;  // 4. seviye → büyükbaba
                    if (cat.ParentCategory?.ParentCategory != null)
                        return cat.ParentCategory.CategoryName;                 // 4. seviye → ebeveyn
                    if (cat.ParentCategory != null)
                        return cat.ParentCategory.CategoryName;                 // 3. seviye → ebeveyn
                    return cat.CategoryName;                                    // 2. seviye → kendisi
                })
                .Select(g => new CategoryStat
                {
                    Category     = g.Key,
                    ProductCount = g.Count(),
                    TotalStock   = g.Sum(p => p.StockQuantity),
                    TotalValue   = g.Sum(p => p.CostPrice * p.StockQuantity)
                })
                .OrderByDescending(c => c.TotalStock)
                .Take(8)
                .ToList();

            // ── Aylık satış ────────────────────────────────────────
            var completedOrders = await _context.Orders
                .Where(o => o.Status == "Completed")
                .Include(o => o.OrderItems!).ThenInclude(oi => oi.Product).ThenInclude(p => p!.Category)
                .ToListAsync();

            vm.ThisMonth = BuildMonthlySales(completedOrders, now.Year, now.Month);
            var last = now.AddMonths(-1);
            vm.LastMonth = BuildMonthlySales(completedOrders, last.Year, last.Month);

            // ── Kar Marjı KPI'ları ─────────────────────────────────
            vm.TotalInventoryValueAtCost = products.Sum(p => p.CostPrice * p.StockQuantity);
            vm.TotalInventoryValueAtSale = products.Sum(p => p.SalePrice * p.StockQuantity);
            vm.TotalPotentialProfit      = vm.TotalInventoryValueAtSale - vm.TotalInventoryValueAtCost;
            vm.OverallMarginPct          = vm.TotalInventoryValueAtSale > 0
                ? Math.Round((vm.TotalPotentialProfit / vm.TotalInventoryValueAtSale) * 100, 1)
                : 0;

            // Bu ay gerçek satılan ürünlerin brüt karı
            vm.ActualGrossProfit = completedOrders
                .Where(o => o.CreatedAt.Year == now.Year && o.CreatedAt.Month == now.Month)
                .SelectMany(o => o.OrderItems ?? new List<TechStore.Models.OrderItem>())
                .Sum(i => (i.UnitPrice - (i.Product?.CostPrice ?? 0)) * i.Quantity);

            vm.ActualGrossProfitLastMonth = completedOrders
                .Where(o => o.CreatedAt.Year == last.Year && o.CreatedAt.Month == last.Month)
                .SelectMany(o => o.OrderItems ?? new List<TechStore.Models.OrderItem>())
                .Sum(i => (i.UnitPrice - (i.Product?.CostPrice ?? 0)) * i.Quantity);

            // En yüksek / en düşük marjlı ürünler
            vm.TopMarginProducts = products
                .Where(p => p.SalePrice > 0 && p.CostPrice > 0)
                .Select(p => new MarginProduct
                {
                    Name      = p.ProductName,
                    CostPrice = p.CostPrice,
                    SalePrice = p.SalePrice,
                    MarginPct = Math.Round((p.SalePrice - p.CostPrice) / p.SalePrice * 100, 1)
                })
                .OrderByDescending(m => m.MarginPct).Take(5).ToList();

            vm.LowMarginProducts = products
                .Where(p => p.SalePrice > 0 && p.CostPrice > 0)
                .Select(p => new MarginProduct
                {
                    Name      = p.ProductName,
                    CostPrice = p.CostPrice,
                    SalePrice = p.SalePrice,
                    MarginPct = Math.Round((p.SalePrice - p.CostPrice) / p.SalePrice * 100, 1)
                })
                .OrderBy(m => m.MarginPct).Take(5).ToList();

            // ── Satış İçgörüsü ─────────────────────────────────────
            var weekStart     = todayStart.AddDays(-6);
            var lastWeekStart = weekStart.AddDays(-7);
            var monthStart    = new DateTime(now.Year, now.Month, 1);
            var lastMonthStart= monthStart.AddMonths(-1);
            var lastMonthEnd  = monthStart.AddSeconds(-1);

            var thisWeekRev  = completedOrders.Where(o => o.CreatedAt.Date >= weekStart).Sum(o => o.TotalPrice);
            var lastWeekRev  = completedOrders.Where(o => o.CreatedAt.Date >= lastWeekStart && o.CreatedAt.Date < weekStart).Sum(o => o.TotalPrice);
            var thisMonthRev = completedOrders.Where(o => o.CreatedAt >= monthStart).Sum(o => o.TotalPrice);
            var lastMonthRev = completedOrders.Where(o => o.CreatedAt >= lastMonthStart && o.CreatedAt <= lastMonthEnd).Sum(o => o.TotalPrice);

            var totalCompleted = completedOrders.Count;
            var avgOrderVal    = totalCompleted > 0 ? completedOrders.Sum(o => o.TotalPrice) / totalCompleted : 0;

            // Bu ayki en çok satan kategori
            var topCat = completedOrders
                .SelectMany(o => o.OrderItems ?? new List<TechStore.Models.OrderItem>())
                .GroupBy(i => i.Product?.Category?.CategoryName ?? "—")
                .OrderByDescending(g => g.Sum(i => i.Quantity * i.UnitPrice))
                .Select(g => g.Key).FirstOrDefault() ?? "—";

            decimal wGrowth = lastWeekRev > 0  ? Math.Round((thisWeekRev  - lastWeekRev)  / lastWeekRev  * 100, 1) : 0;
            decimal mGrowth = lastMonthRev > 0 ? Math.Round((thisMonthRev - lastMonthRev) / lastMonthRev * 100, 1) : 0;
            string trendDir = mGrowth > 5 ? "up" : mGrowth < -5 ? "down" : "stable";

            vm.SalesInsight = new SalesInsight
            {
                ThisWeekRevenue  = thisWeekRev,
                ThisMonthRevenue = thisMonthRev,
                AvgOrderValue    = avgOrderVal,
                TopCategory      = topCat,
                WeeklyGrowthPct  = wGrowth,
                MonthlyGrowthPct = mGrowth,
                TrendDirection   = trendDir
            };

            // ── ML.NET: Stok Tavsiyeleri ───────────────────────────
            vm.StockRecommendations = _ml.BuildRecommendations(products, allMovements);

            // ── ML.NET: Stok Tükenme Uyarıları ────────────────────
            vm.StockDepletionWarnings = _ml.BuildDepletionWarnings(products, allMovements, now);

            // ── ML.NET: Müşteri Segmentasyonu (K-Means + RFM) ─────
            vm.CustomerSegments = _ml.SegmentCustomers(completedOrders, now);

            // ── ML.NET: Satış Tahmini (SSA) ────────────────────────
            vm.SalesForecast = _ml.ForecastSales(completedOrders, now);

            return View("Dashboard", vm);
        }

        private static MonthlySalesStat BuildMonthlySales(
            List<TechStore.Models.Order> orders, int year, int month)
        {
            var monthOrders = orders
                .Where(o => o.CreatedAt.Year == year && o.CreatedAt.Month == month).ToList();

            var allItems = monthOrders
                .Where(o => o.OrderItems != null).SelectMany(o => o.OrderItems!).ToList();

            var top = allItems
                .GroupBy(i => new { i.ProductId, Name = i.Product?.ProductName ?? "Unknown", Category = i.Product?.Category?.CategoryName ?? "-" })
                .Select(g => new TopSalesProduct
                {
                    Name      = g.Key.Name,
                    Category  = g.Key.Category,
                    UnitsSold = g.Sum(i => i.Quantity),
                    Revenue   = g.Sum(i => i.Quantity * i.UnitPrice)
                })
                .OrderByDescending(t => t.UnitsSold).Take(3).ToList();

            return new MonthlySalesStat
            {
                MonthLabel     = new DateTime(year, month, 1).ToString("MMMM yyyy"),
                Year           = year,
                Month          = month,
                TopProducts    = top,
                TotalRevenue   = monthOrders.Sum(o => o.TotalPrice),
                TotalUnitsSold = allItems.Sum(i => i.Quantity)
            };
        }

        private static string TimeAgo(DateTime dt)
        {
            var diff = DateTime.Now - dt;
            if (diff.TotalMinutes < 1)  return "just now";
            if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes}m ago";
            if (diff.TotalHours   < 24) return $"{(int)diff.TotalHours}h ago";
            if (diff.TotalDays    < 7)  return $"{(int)diff.TotalDays}d ago";
            return dt.ToString("dd/MM/yyyy");
        }
    }
}
