using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechStore.Data;
using TechStore.Models;

namespace TechStore.Controllers
{
    public class OrderController : Controller
    {
        private readonly AppDbContext _context;

        public OrderController(AppDbContext context)
        {
            _context = context;
        }

        // GET: /Order/Orders
        public async Task<IActionResult> Orders(
            int? customerId, int? productId, int? categoryId, string? status, int page = 1)
        {
            const int pageSize = 12;

            var query = _context.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderItems!)
                    .ThenInclude(oi => oi.Product)
                        .ThenInclude(p => p!.Category)
                .AsQueryable();

            if (customerId.HasValue && customerId.Value > 0)
                query = query.Where(o => o.CustomerId == customerId.Value);

            if (productId.HasValue && productId.Value > 0)
                query = query.Where(o => o.OrderItems != null &&
                    o.OrderItems.Any(oi => oi.ProductId == productId.Value));

            if (categoryId.HasValue && categoryId.Value > 0)
                query = query.Where(o => o.OrderItems != null &&
                    o.OrderItems.Any(oi => oi.Product != null &&
                        (oi.Product.CategoryId == categoryId.Value ||
                         oi.Product.Category!.ParentCategoryId == categoryId.Value)));

            if (!string.IsNullOrEmpty(status))
                query = query.Where(o => o.Status == status);

            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            page = Math.Max(1, Math.Min(page, Math.Max(1, totalPages)));

            var orders = await query
                .OrderByDescending(o => o.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Customers  = await _context.Customers.ToListAsync();

            var productsList = await _context.Products
                .Select(p => new {
                    id    = p.ProductId,
                    name  = p.ProductName,
                    sku   = p.SKU ?? "",
                    price = p.SalePrice
                })
                .ToListAsync();

            ViewBag.ProductsJson = System.Text.Json.JsonSerializer.Serialize(productsList);

            ViewBag.Categories = await _context.Categories
                .OrderBy(c => c.CategoryName)
                .Select(c => new { c.CategoryId, c.CategoryName })
                .ToListAsync();

            ViewBag.SelectedCustomerId = customerId ?? 0;
            ViewBag.SelectedProductId  = productId  ?? 0;
            ViewBag.SelectedCategoryId = categoryId ?? 0;
            ViewBag.SelectedStatus     = status ?? "";
            ViewBag.CurrentPage        = page;
            ViewBag.TotalPages         = totalPages;
            ViewBag.TotalCount         = totalCount;

            return View(orders);
        }

        // POST: /Order/Create
        [HttpPost]
        public async Task<IActionResult> Create(int customerId, decimal totalPrice)
        {
            var customer = await _context.Customers.FindAsync(customerId);
            if (customer == null) return BadRequest("Invalid customer");

            var order = new Order
            {
                CustomerId = customerId,
                TotalPrice = totalPrice,
                Status     = "Pending",
                CreatedAt  = DateTime.Now,
                OrderItems = new List<OrderItem>()
            };

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            return Ok(new { orderId = order.OrderId });
        }

        // POST: /Order/AddItem
        [HttpPost]
        public async Task<IActionResult> AddItem(int orderId, int productId, int quantity)
        {
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.OrderId == orderId);

            var product = await _context.Products.FindAsync(productId);

            if (order == null || product == null)
                return BadRequest($"Invalid order or product - Order: {order != null}, Product: {product != null}");

            if (quantity > product.StockQuantity)
                return BadRequest($"Insufficient stock for \"{product.ProductName}\". Current stock: {product.StockQuantity}, requested: {quantity}.");

            var orderItem = new OrderItem
            {
                OrderId   = orderId,
                ProductId = productId,
                Quantity  = quantity,
                UnitPrice = product.SalePrice
            };

            _context.OrderItems.Add(orderItem);
            order.TotalPrice += product.SalePrice * quantity;

            await _context.SaveChangesAsync();
            return Ok();
        }

        // POST: /Order/UpdateStatus/{id}
        [HttpPost]
        public async Task<IActionResult> UpdateStatus(int id, string status)
        {
            var allowedStatuses = new[] { "Pending", "Completed", "Cancelled" };
            if (!allowedStatuses.Contains(status))
                return BadRequest("Invalid status value.");

            var order = await _context.Orders
                .Include(o => o.OrderItems!)
                    .ThenInclude(oi => oi.Product)
                .FirstOrDefaultAsync(o => o.OrderId == id);

            if (order == null) return NotFound();

            if (order.Status == "Completed" || order.Status == "Cancelled")
                return BadRequest("Cannot change status of a completed or cancelled order.");

            if (status == "Completed" && order.OrderItems != null)
            {
                // Önce tüm ürünlerin stoğu yeterli mi kontrol et
                foreach (var item in order.OrderItems)
                {
                    if (item.Product == null) continue;
                    if (item.Quantity > item.Product.StockQuantity)
                        return BadRequest($"Insufficient stock for \"{item.Product.ProductName}\". Current stock: {item.Product.StockQuantity}, required: {item.Quantity}.");
                }

                foreach (var item in order.OrderItems)
                {
                    if (item.Product == null) continue;
                    item.Product.StockQuantity -= item.Quantity;

                    _context.StockMovements.Add(new StockMovement
                    {
                        ProductId = item.ProductId,
                        Quantity  = item.Quantity,
                        Type      = "OUT",
                        Reason    = $"Order #{order.OrderId} Completed"
                    });
                }
            }

            order.Status = status;
            await _context.SaveChangesAsync();
            return RedirectToAction("Orders");
        }

        // GET: /Order/Delete/{id}
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var order = await _context.Orders.FindAsync(id);
            if (order == null) return NotFound();

            _context.Orders.Remove(order);
            await _context.SaveChangesAsync();
            return RedirectToAction("Orders");
        }

        // POST: /Order/CreateCustomer — CustomerController.Create'e yönlendirir
        [HttpPost]
        public async Task<IActionResult> CreateCustomer([FromBody] TechStore.Controllers.CreateCustomerRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.FullName))
                return BadRequest("Full name is required");

            var customer = new Customer
            {
                FullName  = req.FullName.Trim(),
                Email     = string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim(),
                Phone     = string.IsNullOrWhiteSpace(req.Phone) ? null : req.Phone.Trim(),
                CreatedAt = DateTime.Now
            };

            _context.Customers.Add(customer);
            await _context.SaveChangesAsync();

            return Ok(new { id = customer.CustomerId, fullName = customer.FullName });
        }

        // GET: /Order/ExportExcel?range=today|7days|30days|year&status=&customerId=&productId=
        [HttpGet]
        public async Task<IActionResult> ExportExcel(
            string range = "today", string? status = null,
            int? customerId = null, int? productId = null)
        {
            var now   = DateTime.Now;
            DateTime startDate = range switch
            {
                "7days"  => now.Date.AddDays(-6),
                "30days" => now.Date.AddDays(-29),
                "year"   => new DateTime(now.Year, 1, 1),
                _        => now.Date
            };

            var query = _context.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderItems!)
                    .ThenInclude(oi => oi.Product)
                        .ThenInclude(p => p!.Category)
                .Where(o => o.CreatedAt >= startDate && o.CreatedAt <= now)
                .AsQueryable();

            if (!string.IsNullOrEmpty(status))
                query = query.Where(o => o.Status == status);

            if (customerId.HasValue && customerId.Value > 0)
                query = query.Where(o => o.CustomerId == customerId.Value);

            if (productId.HasValue && productId.Value > 0)
                query = query.Where(o => o.OrderItems != null &&
                    o.OrderItems.Any(oi => oi.ProductId == productId.Value));

            var orders = await query.OrderByDescending(o => o.CreatedAt).ToListAsync();

            // ── Excel oluştur ──────────────────────────────────────────────
            using var wb = new ClosedXML.Excel.XLWorkbook();

            // ── Sheet 1: Orders Summary ───────────────────────────────────
            var ws = wb.Worksheets.Add("Orders");

            // Başlık
            string rangeLabel = range switch
            {
                "7days"  => "Last 7 Days",
                "30days" => "Last 30 Days",
                "year"   => $"Year {now.Year}",
                _        => $"Today ({now:dd/MM/yyyy})"
            };

            ws.Cell(1, 1).Value = "TechStore — Order Export";
            ws.Cell(1, 1).Style.Font.Bold = true;
            ws.Cell(1, 1).Style.Font.FontSize = 16;
            ws.Cell(1, 1).Style.Font.FontColor = ClosedXML.Excel.XLColor.FromHtml("#1e3a8a");
            ws.Range(1, 1, 1, 9).Merge();

            ws.Cell(2, 1).Value = $"Period: {rangeLabel}   |   Generated: {now:dd/MM/yyyy HH:mm}   |   Total Orders: {orders.Count}";
            ws.Cell(2, 1).Style.Font.Italic = true;
            ws.Cell(2, 1).Style.Font.FontColor = ClosedXML.Excel.XLColor.FromHtml("#6b7280");
            ws.Range(2, 1, 2, 9).Merge();

            ws.Row(3).Height = 6;

            // Kolon başlıkları
            var headers = new[] { "Order ID", "Date", "Customer", "Email", "Phone", "Status", "Items", "Total Price", "SKU List" };
            for (int i = 0; i < headers.Length; i++)
            {
                var cell = ws.Cell(4, i + 1);
                cell.Value = headers[i];
                cell.Style.Font.Bold = true;
                cell.Style.Font.FontColor = ClosedXML.Excel.XLColor.White;
                cell.Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#1e3a8a");
                cell.Style.Alignment.Horizontal = ClosedXML.Excel.XLAlignmentHorizontalValues.Center;
                cell.Style.Border.OutsideBorder = ClosedXML.Excel.XLBorderStyleValues.Thin;
                cell.Style.Border.OutsideBorderColor = ClosedXML.Excel.XLColor.FromHtml("#374151");
            }

            // Veri satırları
            int row = 5;
            foreach (var o in orders)
            {
                bool isEven = (row % 2 == 0);
                var bgColor = isEven
                    ? ClosedXML.Excel.XLColor.FromHtml("#f8fafc")
                    : ClosedXML.Excel.XLColor.White;

                var statusColor = o.Status switch
                {
                    "Completed" => ClosedXML.Excel.XLColor.FromHtml("#065f46"),
                    "Cancelled" => ClosedXML.Excel.XLColor.FromHtml("#7f1d1d"),
                    _           => ClosedXML.Excel.XLColor.FromHtml("#78350f")
                };

                string itemsSummary = o.OrderItems != null
                    ? string.Join(", ", o.OrderItems.Select(i => $"{i.Product?.ProductName} x{i.Quantity}"))
                    : "";

                string skuList = o.OrderItems != null
                    ? string.Join(", ", o.OrderItems
                        .Where(i => i.Product?.SKU != null)
                        .Select(i => i.Product!.SKU!))
                    : "";

                var values = new object[]
                {
                    $"#{o.OrderId}",
                    o.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                    o.Customer?.FullName ?? "—",
                    o.Customer?.Email    ?? "—",
                    o.Customer?.Phone    ?? "—",
                    o.Status,
                    itemsSummary,
                    o.TotalPrice,
                    skuList
                };

                for (int col = 1; col <= values.Length; col++)
                {
                    var cell = ws.Cell(row, col);
                    cell.Value = ClosedXML.Excel.XLCellValue.FromObject(values[col - 1]);
                    cell.Style.Fill.BackgroundColor = bgColor;
                    cell.Style.Border.OutsideBorder = ClosedXML.Excel.XLBorderStyleValues.Hair;
                    cell.Style.Border.OutsideBorderColor = ClosedXML.Excel.XLColor.FromHtml("#e5e7eb");
                    cell.Style.Font.FontName = "Arial";
                    cell.Style.Font.FontSize = 10;

                    if (col == 6) // Status sütunu
                    {
                        cell.Style.Font.Bold = true;
                        cell.Style.Font.FontColor = statusColor;
                        cell.Style.Alignment.Horizontal = ClosedXML.Excel.XLAlignmentHorizontalValues.Center;
                    }

                    if (col == 8) // Total Price
                    {
                        cell.Style.NumberFormat.Format = "$#,##0.00";
                        cell.Style.Alignment.Horizontal = ClosedXML.Excel.XLAlignmentHorizontalValues.Right;
                        cell.Style.Font.Bold = true;
                        cell.Style.Font.FontColor = ClosedXML.Excel.XLColor.FromHtml("#065f46");
                    }
                }

                row++;
            }

            // Toplam satırı
            row++;
            ws.Cell(row, 7).Value = "TOTAL";
            ws.Cell(row, 7).Style.Font.Bold = true;
            ws.Cell(row, 7).Style.Alignment.Horizontal = ClosedXML.Excel.XLAlignmentHorizontalValues.Right;

            int dataStart = 5;
            int dataEnd   = row - 2;
            ws.Cell(row, 8).FormulaA1 = dataEnd >= dataStart
                ? $"=SUM(H{dataStart}:H{dataEnd})"
                : "=0";
            ws.Cell(row, 8).Style.Font.Bold = true;
            ws.Cell(row, 8).Style.NumberFormat.Format = "$#,##0.00";
            ws.Cell(row, 8).Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#1e3a8a");
            ws.Cell(row, 8).Style.Font.FontColor = ClosedXML.Excel.XLColor.White;
            ws.Range(row, 1, row, 7).Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#f1f5f9");

            // Kolon genişlikleri
            ws.Column(1).Width = 10;
            ws.Column(2).Width = 18;
            ws.Column(3).Width = 22;
            ws.Column(4).Width = 26;
            ws.Column(5).Width = 16;
            ws.Column(6).Width = 13;
            ws.Column(7).Width = 45;
            ws.Column(8).Width = 14;
            ws.Column(9).Width = 35;

            // Freeze panes
            ws.SheetView.FreezeRows(4);

            // ── Sheet 2: Özet İstatistikler ────────────────────────────────
            var ws2 = wb.Worksheets.Add("Summary");

            ws2.Cell(1, 1).Value = "Summary Statistics";
            ws2.Cell(1, 1).Style.Font.Bold = true;
            ws2.Cell(1, 1).Style.Font.FontSize = 14;
            ws2.Cell(1, 1).Style.Font.FontColor = ClosedXML.Excel.XLColor.FromHtml("#1e3a8a");

            ws2.Cell(2, 1).Value = $"Period: {rangeLabel}";
            ws2.Cell(2, 1).Style.Font.Italic = true;

            ws2.Row(3).Height = 8;

            var summaryHeaders = new[] { "Metric", "Value" };
            for (int i = 0; i < summaryHeaders.Length; i++)
            {
                var c = ws2.Cell(4, i + 1);
                c.Value = summaryHeaders[i];
                c.Style.Font.Bold = true;
                c.Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#1e3a8a");
                c.Style.Font.FontColor = ClosedXML.Excel.XLColor.White;
                c.Style.Alignment.Horizontal = ClosedXML.Excel.XLAlignmentHorizontalValues.Center;
            }

            var completedOrders = orders.Where(o => o.Status == "Completed").ToList();
            var pendingOrders   = orders.Where(o => o.Status == "Pending").ToList();
            var cancelledOrders = orders.Where(o => o.Status == "Cancelled").ToList();

            var summaryRows = new (string Metric, object Value)[]
            {
                ("Total Orders",            orders.Count),
                ("Completed Orders",        completedOrders.Count),
                ("Pending Orders",          pendingOrders.Count),
                ("Cancelled Orders",        cancelledOrders.Count),
                ("Total Revenue",           completedOrders.Sum(o => o.TotalPrice)),
                ("Average Order Value",     completedOrders.Any() ? completedOrders.Average(o => o.TotalPrice) : 0),
                ("Highest Order",           completedOrders.Any() ? completedOrders.Max(o => o.TotalPrice) : 0),
                ("Total Items Sold",        completedOrders.SelectMany(o => o.OrderItems ?? new List<OrderItem>()).Sum(i => i.Quantity)),
                ("Unique Customers",        orders.Select(o => o.CustomerId).Distinct().Count()),
                ("Completion Rate",         orders.Any() ? (double)completedOrders.Count / orders.Count : 0),
            };

            int sRow = 5;
            foreach (var (metric, value) in summaryRows)
            {
                ws2.Cell(sRow, 1).Value = metric;
                ws2.Cell(sRow, 1).Style.Font.FontName = "Arial";

                var valCell = ws2.Cell(sRow, 2);
                valCell.Value = ClosedXML.Excel.XLCellValue.FromObject(value);
                valCell.Style.Font.FontName = "Arial";
                valCell.Style.Font.Bold = true;

                if (metric.Contains("Revenue") || metric.Contains("Order Value") || metric.Contains("Order"))
                {
                    if (value is decimal || value is double || value is float)
                    {
                        valCell.Style.NumberFormat.Format = "$#,##0.00";
                        valCell.Style.Font.FontColor = ClosedXML.Excel.XLColor.FromHtml("#065f46");
                    }
                }

                if (metric.Contains("Rate"))
                {
                    valCell.Style.NumberFormat.Format = "0.0%";
                }

                bool isEven2 = (sRow % 2 == 0);
                ws2.Cell(sRow, 1).Style.Fill.BackgroundColor = isEven2 ? ClosedXML.Excel.XLColor.FromHtml("#f8fafc") : ClosedXML.Excel.XLColor.White;
                ws2.Cell(sRow, 2).Style.Fill.BackgroundColor = isEven2 ? ClosedXML.Excel.XLColor.FromHtml("#f8fafc") : ClosedXML.Excel.XLColor.White;

                ws2.Cell(sRow, 1).Style.Border.OutsideBorder = ClosedXML.Excel.XLBorderStyleValues.Hair;
                ws2.Cell(sRow, 2).Style.Border.OutsideBorder = ClosedXML.Excel.XLBorderStyleValues.Hair;

                sRow++;
            }

            ws2.Column(1).Width = 28;
            ws2.Column(2).Width = 20;

            // ── Sheet 3: Ürün Bazlı Satışlar ──────────────────────────────
            var ws3 = wb.Worksheets.Add("Product Sales");

            ws3.Cell(1, 1).Value = "Product Sales Breakdown";
            ws3.Cell(1, 1).Style.Font.Bold = true;
            ws3.Cell(1, 1).Style.Font.FontSize = 14;
            ws3.Cell(1, 1).Style.Font.FontColor = ClosedXML.Excel.XLColor.FromHtml("#1e3a8a");

            var productHeaders = new[] { "SKU", "Product Name", "Category", "Brand", "Qty Sold", "Unit Price", "Total Revenue" };
            for (int i = 0; i < productHeaders.Length; i++)
            {
                var c = ws3.Cell(3, i + 1);
                c.Value = productHeaders[i];
                c.Style.Font.Bold = true;
                c.Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#1e3a8a");
                c.Style.Font.FontColor = ClosedXML.Excel.XLColor.White;
                c.Style.Alignment.Horizontal = ClosedXML.Excel.XLAlignmentHorizontalValues.Center;
            }

            var productSales = completedOrders
                .SelectMany(o => o.OrderItems ?? new List<OrderItem>())
                .GroupBy(i => new {
                    i.ProductId,
                    Name     = i.Product?.ProductName ?? "Unknown",
                    SKU      = i.Product?.SKU ?? "-",
                    Category = i.Product?.Category?.CategoryName ?? "-",
                    Brand    = i.Product?.Brand ?? "-",
                    i.UnitPrice
                })
                .Select(g => new {
                    g.Key.SKU,
                    g.Key.Name,
                    g.Key.Category,
                    g.Key.Brand,
                    Qty     = g.Sum(i => i.Quantity),
                    Price   = g.Key.UnitPrice,
                    Revenue = g.Sum(i => i.Quantity * i.UnitPrice)
                })
                .OrderByDescending(p => p.Revenue)
                .ToList();

            int pRow = 4;
            foreach (var p in productSales)
            {
                bool isEven3 = (pRow % 2 == 0);
                var bgColor3 = isEven3 ? ClosedXML.Excel.XLColor.FromHtml("#f8fafc") : ClosedXML.Excel.XLColor.White;

                ws3.Cell(pRow, 1).Value = p.SKU;
                ws3.Cell(pRow, 2).Value = p.Name;
                ws3.Cell(pRow, 3).Value = p.Category;
                ws3.Cell(pRow, 4).Value = p.Brand;
                ws3.Cell(pRow, 5).Value = p.Qty;
                ws3.Cell(pRow, 6).Value = p.Price;
                ws3.Cell(pRow, 7).Value = p.Revenue;

                ws3.Cell(pRow, 6).Style.NumberFormat.Format = "$#,##0.00";
                ws3.Cell(pRow, 7).Style.NumberFormat.Format = "$#,##0.00";
                ws3.Cell(pRow, 7).Style.Font.Bold = true;
                ws3.Cell(pRow, 7).Style.Font.FontColor = ClosedXML.Excel.XLColor.FromHtml("#065f46");

                for (int col = 1; col <= 7; col++)
                {
                    ws3.Cell(pRow, col).Style.Fill.BackgroundColor = bgColor3;
                    ws3.Cell(pRow, col).Style.Border.OutsideBorder = ClosedXML.Excel.XLBorderStyleValues.Hair;
                    ws3.Cell(pRow, col).Style.Font.FontName = "Arial";
                    ws3.Cell(pRow, col).Style.Font.FontSize = 10;
                }

                pRow++;
            }

            // Ürün sayfası toplam
            if (productSales.Any())
            {
                ws3.Cell(pRow, 4).Value = "TOTAL";
                ws3.Cell(pRow, 4).Style.Font.Bold = true;
                ws3.Cell(pRow, 5).FormulaA1 = $"=SUM(E4:E{pRow - 1})";
                ws3.Cell(pRow, 7).FormulaA1 = $"=SUM(G4:G{pRow - 1})";
                ws3.Cell(pRow, 7).Style.NumberFormat.Format = "$#,##0.00";
                ws3.Cell(pRow, 7).Style.Font.Bold = true;
                ws3.Cell(pRow, 5).Style.Font.Bold = true;
                ws3.Range(pRow, 1, pRow, 7).Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#f1f5f9");
            }

            ws3.Column(1).Width = 22;
            ws3.Column(2).Width = 35;
            ws3.Column(3).Width = 20;
            ws3.Column(4).Width = 15;
            ws3.Column(5).Width = 12;
            ws3.Column(6).Width = 14;
            ws3.Column(7).Width = 16;
            ws3.SheetView.FreezeRows(3);

            // ── Dosya adı ve response ──────────────────────────────────────
            string fileName = $"TechStore_Orders_{rangeLabel.Replace(" ", "_")}_{now:yyyyMMdd}.xlsx";

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            stream.Position = 0;

            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName
            );
        }
    }
}
