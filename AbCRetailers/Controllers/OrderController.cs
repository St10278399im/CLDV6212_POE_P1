using Microsoft.AspNetCore.Mvc;
using AbCRetailers.Models;
using AbCRetailers.Services;

namespace AbCRetailers.Controllers
{
    public class OrderController : Controller
    {
        private readonly IAzureStorageService _storage;

        public OrderController(IAzureStorageService storage)
        {
            _storage = storage;
        }

        // GET: /Order
        public async Task<IActionResult> Index()
        {
            try
            {
                var orders = await _storage.GetAllEntitiesAsync<Order>();
                return View(orders);
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error loading orders: {ex.Message}";
                return View(new List<Order>());
            }
        }

        // GET: /Order/Create
        public async Task<IActionResult> Create()
        {
            try
            {
                // Get customers and products for dropdowns
                var customers = await _storage.GetAllEntitiesAsync<Customer>();
                var products = await _storage.GetAllEntitiesAsync<Product>();

                ViewBag.Customers = customers;
                ViewBag.Products = products;

                return View(new Order());
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error loading data: {ex.Message}";
                return View(new Order());
            }
        }

        // POST: /Order/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Order order)
        {
            try
            {
                // Get customer and product details to populate required fields
                var customer = await _storage.GetEntityAsync<Customer>("Customers", order.CustomerId);
                var product = await _storage.GetEntityAsync<Product>("Products", order.ProductId);

                if (customer == null)
                {
                    ModelState.AddModelError("CustomerId", "Invalid customer selected.");
                }
                if (product == null)
                {
                    ModelState.AddModelError("ProductId", "Invalid product selected.");
                }

                // Populate required fields
                if (customer != null)
                {
                    order.Username = customer.Username;
                }
                if (product != null)
                {
                    order.ProductName = product.ProductName;
                    order.UnitPrice = product.Price;
                }

                // Calculate total price
                order.TotalPrice = order.Quantity * order.UnitPrice;

                if (!ModelState.IsValid)
                {
                    // Reload dropdowns for the view
                    var customers = await _storage.GetAllEntitiesAsync<Customer>();
                    var products = await _storage.GetAllEntitiesAsync<Product>();
                    ViewBag.Customers = customers;
                    ViewBag.Products = products;
                    return View(order);
                }

                // Set required properties for Azure Table Storage
                order.PartitionKey = "Orders";
                order.RowKey = Guid.NewGuid().ToString();
                order.OrderDate = DateTime.Now;
                order.Status = "Pending";

                await _storage.AddEntityAsync(order);

                TempData["SuccessMessage"] = "Order created successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error creating order: {ex.Message}";

                // Reload dropdowns for the view
                try
                {
                    var customers = await _storage.GetAllEntitiesAsync<Customer>();
                    var products = await _storage.GetAllEntitiesAsync<Product>();
                    ViewBag.Customers = customers;
                    ViewBag.Products = products;
                }
                catch
                {
                    // If we can't load dropdowns, at least return the view
                }

                return View(order);
            }
        }

        // GET: /Order/Details/{id}
        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                TempData["ErrorMessage"] = "Invalid order ID.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                var order = await _storage.GetEntityAsync<Order>("Orders", id);
                if (order == null)
                {
                    TempData["ErrorMessage"] = "Order not found.";
                    return RedirectToAction(nameof(Index));
                }
                return View(order);
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error retrieving order: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: /Order/Edit/{id}
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                TempData["ErrorMessage"] = "Invalid order ID.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                var order = await _storage.GetEntityAsync<Order>("Orders", id);
                if (order == null)
                {
                    TempData["ErrorMessage"] = "Order not found.";
                    return RedirectToAction(nameof(Index));
                }
                return View(order);
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error retrieving order: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: /Order/Edit/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, Order updatedOrder)
        {
            if (id != updatedOrder.RowKey)
            {
                TempData["ErrorMessage"] = "Order ID mismatch.";
                return RedirectToAction(nameof(Index));
            }

            if (!ModelState.IsValid)
                return View(updatedOrder);

            try
            {
                var existingOrder = await _storage.GetEntityAsync<Order>("Orders", id);
                if (existingOrder == null)
                {
                    TempData["ErrorMessage"] = "Order not found.";
                    return RedirectToAction(nameof(Index));
                }

                // Update allowed fields (typically only status for orders)
                existingOrder.Status = updatedOrder.Status;
                existingOrder.Timestamp = DateTimeOffset.Now;

                await _storage.UpdateEntityAsync(existingOrder);

                TempData["SuccessMessage"] = "Order updated successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error updating order: {ex.Message}";
                return View(updatedOrder);
            }
        }

        // GET: /Order/Delete/{id}
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                TempData["ErrorMessage"] = "Invalid order ID.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                var order = await _storage.GetEntityAsync<Order>("Orders", id);
                if (order == null)
                {
                    TempData["ErrorMessage"] = "Order not found.";
                    return RedirectToAction(nameof(Index));
                }
                return View(order);
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error retrieving order: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: /Order/Delete/{id}
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                TempData["ErrorMessage"] = "Invalid order ID.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                await _storage.DeleteEntityAsync<Order>("Orders", id);
                TempData["SuccessMessage"] = "Order deleted successfully.";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error deleting order: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}