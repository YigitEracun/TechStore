using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechStore.Data;
using TechStore.Models;

namespace TechStore.Controllers
{
    public class ProductController : Controller
    {
        private readonly AppDbContext _context;

        public ProductController(AppDbContext context)
        {
            _context = context;
        }

        // GET: /Product/Products
        public async Task<IActionResult> Products(
            int page = 1, string? search = null, string? categoryId = null,
            string? brand = null, string? stockStatus = null,
            string sortBy = "newest", string sortDir = "desc")
        {
            ViewBag.Categories = await GetCategoryTreeAsync();
            ViewBag.Brands     = await _context.Products
                .Where(p => p.Brand != null)
                .Select(p => p.Brand!).Distinct().OrderBy(b => b).ToListAsync();

            var (products, totalCount, totalPages, currentPage) =
                await GetPagedProducts(page, search, categoryId, brand, stockStatus, sortBy, sortDir);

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

        // GET: /Product/ProductsPartial — AJAX
        [HttpGet]
        public async Task<IActionResult> ProductsPartial(
            int page = 1, string? search = null, string? categoryId = null,
            string? brand = null, string? stockStatus = null,
            string sortBy = "newest", string sortDir = "desc")
        {
            var (products, totalCount, totalPages, currentPage) =
                await GetPagedProducts(page, search, categoryId, brand, stockStatus, sortBy, sortDir);

            ViewBag.CurrentPage = currentPage;
            ViewBag.TotalPages  = totalPages;
            ViewBag.TotalCount  = totalCount;
            ViewBag.Search      = search ?? "";
            ViewBag.CategoryId  = categoryId ?? "";
            ViewBag.Brand       = brand ?? "";
            ViewBag.StockStatus = stockStatus ?? "";
            ViewBag.SortBy      = sortBy;
            ViewBag.SortDir     = sortDir;

            return PartialView("_ProductsTable", products);
        }

        // ── Ortak sorgu yardımcısı ────────────────────────────────────────
        private async Task<(List<Product>, int, int, int)> GetPagedProducts(
            int page, string? search, string? categoryId, string? brand,
            string? stockStatus, string sortBy, string sortDir)
        {
            const int pageSize = 12;

            var query = _context.Products
                .Include(p => p.Category)
                    .ThenInclude(c => c!.ParentCategory)
                .AsQueryable();

            // Arama
            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(p =>
                    p.ProductName.Contains(search) ||
                    (p.SKU != null && p.SKU.Contains(search)) ||
                    (p.Brand != null && p.Brand.Contains(search)));

            // Kategori filtresi
            if (!string.IsNullOrEmpty(categoryId) && int.TryParse(categoryId, out int catId))
                query = query.Where(p => p.CategoryId == catId ||
                    (p.Category != null && p.Category.ParentCategoryId == catId));

            // Marka filtresi
            if (!string.IsNullOrEmpty(brand))
                query = query.Where(p => p.Brand == brand);

            // Stok durum filtresi
            query = stockStatus switch
            {
                "ok"       => query.Where(p => p.StockQuantity > p.MinStockLevel),
                "low"      => query.Where(p => p.StockQuantity > 0 && p.StockQuantity <= p.MinStockLevel),
                "out"      => query.Where(p => p.StockQuantity == 0),
                "overstock"=> query.Where(p => p.StockQuantity > p.MinStockLevel * 5),
                _          => query
            };

            // Sıralama
            bool asc = sortDir == "asc";
            query = sortBy switch
            {
                "name"     => asc ? query.OrderBy(p => p.ProductName)       : query.OrderByDescending(p => p.ProductName),
                "brand"    => asc ? query.OrderBy(p => p.Brand)             : query.OrderByDescending(p => p.Brand),
                "category" => asc ? query.OrderBy(p => p.Category!.CategoryName) : query.OrderByDescending(p => p.Category!.CategoryName),
                "costprice"=> asc ? query.OrderBy(p => p.CostPrice)         : query.OrderByDescending(p => p.CostPrice),
                "saleprice"=> asc ? query.OrderBy(p => p.SalePrice)         : query.OrderByDescending(p => p.SalePrice),
                "stock"    => asc ? query.OrderBy(p => p.StockQuantity)     : query.OrderByDescending(p => p.StockQuantity),
                "added"    => asc ? query.OrderBy(p => p.CreatedAt)         : query.OrderByDescending(p => p.CreatedAt),
                _          => query.OrderByDescending(p => p.CreatedAt)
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

        // GET: /Product/GetAttributes?categoryId=14
        [HttpGet]
        public async Task<IActionResult> GetAttributes(int categoryId)
        {
            // Hem kendi kategorisinin hem parent'ının attribute'larını getir
            var category = await _context.Categories.FindAsync(categoryId);
            if (category == null) return Json(new List<object>());

            var categoryIds = new List<int> { categoryId };
            if (category.ParentCategoryId.HasValue)
                categoryIds.Add(category.ParentCategoryId.Value);

            var attributes = await _context.Attributes
                .Where(a => categoryIds.Contains(a.CategoryId))
                .Select(a => new
                {
                    a.AttributeId,
                    a.AttributeName,
                    a.DataType
                })
                .ToListAsync();

            return Json(attributes);
        }

        // POST: /Product/Create
        [HttpPost]
        public async Task<IActionResult> Create([FromForm] ProductCreateRequest req)
        {
            // SKU otomatik üret: TS-{CategoryId}-{yyyyMMddHHmmss}-{random3}
            var sku = GenerateSKU(req.CategoryId);

            var product = new Product
            {
                ProductName   = req.ProductName,
                SKU           = sku,
                Brand         = req.Brand,
                CostPrice     = req.CostPrice,
                SalePrice     = req.SalePrice,
                StockQuantity = req.StockQuantity,
                MinStockLevel = req.MinStockLevel,
                CategoryId    = req.CategoryId,
                CreatedAt     = DateTime.Now
            };

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            // Attribute değerlerini kaydet
            if (req.AttributeIds != null && req.AttributeValues != null)
            {
                for (int i = 0; i < req.AttributeIds.Count; i++)
                {
                    if (i >= req.AttributeValues.Count) break;
                    var val = req.AttributeValues[i];
                    if (string.IsNullOrWhiteSpace(val)) continue;

                    _context.ProductAttributeValues.Add(new ProductAttributeValue
                    {
                        ProductId      = product.ProductId,
                        AttributeId    = req.AttributeIds[i],
                        AttributeValue = val.Trim()
                    });
                }
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("Products");
        }

        // GET: /Product/GetProductAttributes?productId=5
        [HttpGet]
        public async Task<IActionResult> GetProductAttributes(int productId)
        {
            var values = await _context.ProductAttributeValues
                .Include(v => v.Attribute)
                .Where(v => v.ProductId == productId)
                .Select(v => new
                {
                    v.ValueId,
                    v.AttributeId,
                    AttributeName  = v.Attribute!.AttributeName,
                    DataType       = v.Attribute.DataType,
                    v.AttributeValue
                })
                .ToListAsync();

            return Json(values);
        }

        // POST: /Product/Edit
        [HttpPost]
        public async Task<IActionResult> Edit([FromForm] ProductEditRequest req)
        {
            var product = await _context.Products.FindAsync(req.ProductId);
            if (product == null) return NotFound();

            product.ProductName   = req.ProductName;
            product.Brand         = req.Brand;
            product.CostPrice     = req.CostPrice;
            product.SalePrice     = req.SalePrice;
            product.StockQuantity = req.StockQuantity;
            product.MinStockLevel = req.MinStockLevel;
            product.CategoryId    = req.CategoryId;

            // Attribute değerlerini güncelle — önce sil, sonra yeniden kaydet
            var existing = _context.ProductAttributeValues
                .Where(v => v.ProductId == req.ProductId);
            _context.ProductAttributeValues.RemoveRange(existing);

            if (req.AttributeIds != null && req.AttributeValues != null)
            {
                for (int i = 0; i < req.AttributeIds.Count; i++)
                {
                    if (i >= req.AttributeValues.Count) break;
                    var val = req.AttributeValues[i];
                    if (string.IsNullOrWhiteSpace(val)) continue;

                    _context.ProductAttributeValues.Add(new ProductAttributeValue
                    {
                        ProductId      = req.ProductId,
                        AttributeId    = req.AttributeIds[i],
                        AttributeValue = val.Trim()
                    });
                }
            }

            await _context.SaveChangesAsync();
            return RedirectToAction("Products");
        }

        // GET: /Product/Delete/5
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null) return NotFound();

            _context.Products.Remove(product);
            await _context.SaveChangesAsync();
            return RedirectToAction("Products");
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private static string GenerateSKU(int categoryId)
        {
            var timestamp = DateTime.Now.ToString("yyMMddHHmm");
            var rand      = new Random().Next(100, 999);
            return $"TS-{categoryId}-{timestamp}-{rand}";
        }

        /// <summary>
        /// Kategori ağacını düz liste olarak döner:
        /// "Electronics > Computers > Laptops" formatında DisplayName ile
        /// </summary>
        private async Task<List<CategoryFlatItem>> GetCategoryTreeAsync()
        {
            var all = await _context.Categories
                .Include(c => c.ParentCategory)
                    .ThenInclude(p => p!.ParentCategory)
                .OrderBy(c => c.CategoryId)
                .ToListAsync();

            return all.Select(c => new CategoryFlatItem
            {
                CategoryId  = c.CategoryId,
                DisplayName = BuildDisplayName(c)
            })
            .OrderBy(c => c.DisplayName)
            .ToList();
        }

        private static string BuildDisplayName(Category c)
        {
            var parts = new List<string> { c.CategoryName };
            var parent = c.ParentCategory;
            while (parent != null)
            {
                parts.Insert(0, parent.CategoryName);
                parent = parent.ParentCategory;
            }
            return string.Join(" > ", parts);
        }
    }

    // ── Request DTOs ──────────────────────────────────────────────────────────

    public class ProductCreateRequest
    {
        public string ProductName   { get; set; } = null!;
        public string? Brand        { get; set; }
        public decimal CostPrice    { get; set; }
        public decimal SalePrice    { get; set; }
        public int StockQuantity    { get; set; }
        public int MinStockLevel    { get; set; } = 5;
        public int CategoryId       { get; set; }
        public List<int>?    AttributeIds    { get; set; }
        public List<string>? AttributeValues { get; set; }
    }

    public class ProductEditRequest : ProductCreateRequest
    {
        public int ProductId { get; set; }
    }

    public class CategoryFlatItem
    {
        public int    CategoryId  { get; set; }
        public string DisplayName { get; set; } = "";
    }
}
