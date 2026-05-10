using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechStore.Data;
using TechStore.Models;

namespace TechStore.Controllers
{
    public class StockController : Controller
    {
        private readonly AppDbContext _context;
        private readonly ILogger<StockController> _logger;

        public StockController(AppDbContext context, ILogger<StockController> logger)
        {
            _context = context;
            _logger  = logger;
        }

        // GET: /Stock/Stock
        public async Task<IActionResult> Stock(
            int page = 1, string? search = null, string? categoryId = null,
            string? brand = null, string? stockStatus = null,
            string sortBy = "name", string sortDir = "asc")
        {
            ViewBag.Categories = await _context.Categories
                .OrderBy(c => c.CategoryName)
                .Select(c => new { c.CategoryId, c.CategoryName })
                .ToListAsync();

            ViewBag.Brands = await _context.Products
                .Where(p => p.Brand != null)
                .Select(p => p.Brand!).Distinct().OrderBy(b => b).ToListAsync();

            // Global sayaçlar (filtreden bağımsız tüm ürünler)
            var allProducts = await _context.Products.ToListAsync();
            ViewBag.TotalOkAll  = allProducts.Count(p => p.StockQuantity > p.MinStockLevel);
            ViewBag.TotalLowAll = allProducts.Count(p => p.StockQuantity > 0 && p.StockQuantity <= p.MinStockLevel);
            ViewBag.TotalOutAll = allProducts.Count(p => p.StockQuantity == 0);

            var (products, totalCount, totalPages, currentPage) =
                await GetPagedStock(page, search, categoryId, brand, stockStatus, sortBy, sortDir);

            ViewBag.CurrentPage  = currentPage;
            ViewBag.TotalPages   = totalPages;
            ViewBag.TotalCount   = totalCount;
            ViewBag.Search       = search ?? "";
            ViewBag.CategoryId   = categoryId ?? "";
            ViewBag.Brand        = brand ?? "";
            ViewBag.StockStatus  = stockStatus ?? "";
            ViewBag.SortBy       = sortBy;
            ViewBag.SortDir      = sortDir;

            return View(products);
        }

        // GET: /Stock/StockPartial — AJAX
        [HttpGet]
        public async Task<IActionResult> StockPartial(
            int page = 1, string? search = null, string? categoryId = null,
            string? brand = null, string? stockStatus = null,
            string sortBy = "name", string sortDir = "asc")
        {
            var (products, totalCount, totalPages, currentPage) =
                await GetPagedStock(page, search, categoryId, brand, stockStatus, sortBy, sortDir);

            ViewBag.CurrentPage = currentPage;
            ViewBag.TotalPages  = totalPages;
            ViewBag.TotalCount  = totalCount;
            ViewBag.SortBy      = sortBy;
            ViewBag.SortDir     = sortDir;

            return PartialView("_StockTable", products);
        }

        // ── Ortak sorgu yardımcısı ────────────────────────────────────────
        private async Task<(List<Product>, int, int, int)> GetPagedStock(
            int page, string? search, string? categoryId, string? brand,
            string? stockStatus, string sortBy, string sortDir)
        {
            const int pageSize = 12;

            var query = _context.Products
                .Include(p => p.Category)
                    .ThenInclude(c => c!.ParentCategory)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(p =>
                    p.ProductName.Contains(search) ||
                    (p.SKU != null && p.SKU.Contains(search)) ||
                    (p.Brand != null && p.Brand.Contains(search)));

            if (!string.IsNullOrEmpty(categoryId) && int.TryParse(categoryId, out int catId))
                query = query.Where(p => p.CategoryId == catId ||
                    (p.Category != null && p.Category.ParentCategoryId == catId));

            if (!string.IsNullOrEmpty(brand))
                query = query.Where(p => p.Brand == brand);

            query = stockStatus switch
            {
                "ok"        => query.Where(p => p.StockQuantity > p.MinStockLevel),
                "low"       => query.Where(p => p.StockQuantity > 0 && p.StockQuantity <= p.MinStockLevel),
                "out"       => query.Where(p => p.StockQuantity == 0),
                "overstock" => query.Where(p => p.StockQuantity > p.MinStockLevel * 5),
                _           => query
            };

            bool asc = sortDir == "asc";
            query = sortBy switch
            {
                "name"      => asc ? query.OrderBy(p => p.ProductName)            : query.OrderByDescending(p => p.ProductName),
                "brand"     => asc ? query.OrderBy(p => p.Brand)                  : query.OrderByDescending(p => p.Brand),
                "category"  => asc ? query.OrderBy(p => p.Category!.CategoryName) : query.OrderByDescending(p => p.Category!.CategoryName),
                "costprice" => asc ? query.OrderBy(p => p.CostPrice)              : query.OrderByDescending(p => p.CostPrice),
                "saleprice" => asc ? query.OrderBy(p => p.SalePrice)              : query.OrderByDescending(p => p.SalePrice),
                "stock"     => asc ? query.OrderBy(p => p.StockQuantity)          : query.OrderByDescending(p => p.StockQuantity),
                _           => query.OrderBy(p => p.ProductName)
            };

            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            page = Math.Max(1, Math.Min(page, Math.Max(1, totalPages)));

            var products = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (products, totalCount, totalPages, page);
        }

        // POST: /Stock/AddStock
        [HttpPost]
        public async Task<IActionResult> AddStock(
            int productId, int quantity, string type = "IN", string reason = "")
        {
            var product = await _context.Products.FindAsync(productId);
            if (product == null) return NotFound();

            if (type == "OUT" && quantity > product.StockQuantity)
                return BadRequest($"Insufficient stock. Current stock: {product.StockQuantity}, requested: {quantity}.");

            if (type == "IN")
                product.StockQuantity += quantity;
            else
                product.StockQuantity -= quantity;

            _context.StockMovements.Add(new StockMovement
            {
                ProductId = productId,
                Quantity  = quantity,
                Type      = type,
                Reason    = reason,
                CreatedAt = DateTime.Now
            });

            await _context.SaveChangesAsync();
            return RedirectToAction("Stock");
        }

        // POST: /Stock/RemoveStock
        [HttpPost]
        public async Task<IActionResult> RemoveStock(int productId, int quantity)
        {
            var product = await _context.Products.FindAsync(productId);
            if (product == null) return NotFound();

            if (quantity > product.StockQuantity)
                return BadRequest($"Insufficient stock. Current stock: {product.StockQuantity}, requested: {quantity}.");

            product.StockQuantity -= quantity;

            _context.StockMovements.Add(new StockMovement
            {
                ProductId = productId,
                Quantity  = quantity,
                Type      = "OUT",
                Reason    = "Manual Remove",
                CreatedAt = DateTime.Now
            });

            await _context.SaveChangesAsync();
            return RedirectToAction("Stock");
        }

        // GET: /Stock/Movements?productId=5
        public async Task<IActionResult> Movements(int? productId, string? type)
        {
            var query = _context.StockMovements
                .Include(m => m.Product)
                    .ThenInclude(p => p!.Category)
                .AsQueryable();

            if (productId.HasValue && productId.Value > 0)
                query = query.Where(m => m.ProductId == productId.Value);

            if (!string.IsNullOrEmpty(type))
                query = query.Where(m => m.Type == type);

            var movements = await query
                .OrderByDescending(m => m.CreatedAt)
                .Take(200)
                .ToListAsync();

            ViewBag.Products = await _context.Products
                .Select(p => new { p.ProductId, p.ProductName, p.SKU })
                .ToListAsync();

            return View(movements);
        }
    }
}
