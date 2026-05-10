using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechStore.Data;
using TechStore.Models;

namespace TechStore.Controllers
{
    public class CustomerController : Controller
    {
        private readonly AppDbContext _context;

        public CustomerController(AppDbContext context)
        {
            _context = context;
        }

        // GET: /Customer/Customers
        public async Task<IActionResult> Customers(
            int page = 1, string? search = null, string? sortBy = "newest")
        {
            var (customers, totalCount, totalPages, currentPage) =
                await GetPagedCustomers(page, search, sortBy ?? "newest");

            ViewBag.CurrentPage = currentPage;
            ViewBag.TotalPages  = totalPages;
            ViewBag.TotalCount  = totalCount;
            ViewBag.Search      = search ?? "";
            ViewBag.SortBy      = sortBy ?? "newest";

            return View(customers);
        }

        // GET: /Customer/CustomersPartial — AJAX
        [HttpGet]
        public async Task<IActionResult> CustomersPartial(
            int page = 1, string? search = null, string? sortBy = "newest")
        {
            var (customers, totalCount, totalPages, currentPage) =
                await GetPagedCustomers(page, search, sortBy ?? "newest");

            ViewBag.CurrentPage = currentPage;
            ViewBag.TotalPages  = totalPages;
            ViewBag.TotalCount  = totalCount;
            ViewBag.SortBy      = sortBy ?? "newest";

            return PartialView("_CustomersTable", customers);
        }

        private async Task<(List<Customer>, int, int, int)> GetPagedCustomers(
            int page, string? search, string sortBy)
        {
            const int pageSize = 12;

            var query = _context.Customers
                .Include(c => c.Orders)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(c =>
                    c.FullName.Contains(search) ||
                    (c.Email != null && c.Email.Contains(search)) ||
                    (c.Phone != null && c.Phone.Contains(search)));

            query = sortBy switch
            {
                "name"      => query.OrderBy(c => c.FullName),
                "name_desc" => query.OrderByDescending(c => c.FullName),
                "spent"     => query.OrderByDescending(c =>
                                   c.Orders!.Where(o => o.Status == "Completed").Sum(o => o.TotalPrice)),
                "orders"    => query.OrderByDescending(c => c.Orders!.Count),
                "oldest"    => query.OrderBy(c => c.CreatedAt),
                _           => query.OrderByDescending(c => c.CreatedAt)
            };

            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            page = Math.Max(1, Math.Min(page, Math.Max(1, totalPages)));

            var customers = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (customers, totalCount, totalPages, page);
        }

        // GET: /Customer/Detail/5
        [HttpGet]
        public async Task<IActionResult> Detail(int id)
        {
            var customer = await _context.Customers
                .FirstOrDefaultAsync(c => c.CustomerId == id);

            if (customer == null) return NotFound();

            var totalOrders = await _context.Orders.CountAsync(o => o.CustomerId == id);
            var totalSpent  = await _context.Orders
                .Where(o => o.CustomerId == id && o.Status == "Completed")
                .SumAsync(o => o.TotalPrice);

            return Json(new
            {
                customerId  = customer.CustomerId,
                fullName    = customer.FullName,
                email       = customer.Email,
                phone       = customer.Phone,
                createdAt   = customer.CreatedAt.ToString("dd/MM/yyyy"),
                totalOrders,
                totalSpent
            });
        }

        // GET: /Customer/Orders/5?page=1&status=&sortDir=desc  — AJAX kart içi sayfalama
        [HttpGet]
        public async Task<IActionResult> Orders(
            int id, int page = 1, string? status = null, string sortDir = "desc")
        {
            const int pageSize = 5;

            var query = _context.Orders
                .Include(o => o.OrderItems!)
                    .ThenInclude(oi => oi.Product)
                .Where(o => o.CustomerId == id)
                .AsQueryable();

            if (!string.IsNullOrEmpty(status))
                query = query.Where(o => o.Status == status);

            query = sortDir == "asc"
                ? query.OrderBy(o => o.CreatedAt)
                : query.OrderByDescending(o => o.CreatedAt);

            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            page = Math.Max(1, Math.Min(page, Math.Max(1, totalPages)));

            var completedCount = await _context.Orders
                .CountAsync(o => o.CustomerId == id && o.Status == "Completed");
            var cancelledCount = await _context.Orders
                .CountAsync(o => o.CustomerId == id && o.Status == "Cancelled");

            var orders = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return Json(new
            {
                totalCount,
                totalPages,
                currentPage    = page,
                completedCount,
                cancelledCount,
                orders = orders.Select(o => new
                {
                    orderId    = o.OrderId,
                    status     = o.Status,
                    totalPrice = o.TotalPrice,
                    createdAt  = o.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                    items      = o.OrderItems?.Select(oi => new
                    {
                        productName = oi.Product?.ProductName ?? "Unknown",
                        quantity    = oi.Quantity,
                        unitPrice   = oi.UnitPrice
                    }).ToList()
                }).ToList()
            });
        }

        // POST: /Customer/Create
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateCustomerRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.FullName))
                return BadRequest("Full name is required.");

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

        // POST: /Customer/Edit
        [HttpPost]
        public async Task<IActionResult> Edit([FromBody] EditCustomerRequest req)
        {
            var customer = await _context.Customers.FindAsync(req.CustomerId);
            if (customer == null) return NotFound();

            customer.FullName = req.FullName.Trim();
            customer.Email    = string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim();
            customer.Phone    = string.IsNullOrWhiteSpace(req.Phone) ? null : req.Phone.Trim();

            await _context.SaveChangesAsync();
            return Ok();
        }

        // GET: /Customer/Delete/5
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var customer = await _context.Customers.FindAsync(id);
            if (customer == null) return NotFound();

            _context.Customers.Remove(customer);
            await _context.SaveChangesAsync();
            return RedirectToAction("Customers");
        }
    }

    public class CreateCustomerRequest
    {
        public string  FullName { get; set; } = null!;
        public string? Email    { get; set; }
        public string? Phone    { get; set; }
    }

    public class EditCustomerRequest
    {
        public int     CustomerId { get; set; }
        public string  FullName   { get; set; } = null!;
        public string? Email      { get; set; }
        public string? Phone      { get; set; }
    }
}

