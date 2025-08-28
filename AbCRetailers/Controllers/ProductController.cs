using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc;
using AbCRetailers.Models;
using AbCRetailers.Services;

namespace AbCRetailers.Controllers
{
    public class ProductController : Controller
    {
        private const string BlobContainerName = "product-images";
        private readonly IAzureStorageService _storage;

        public ProductController(IAzureStorageService storage)
        {
            _storage = storage;
        }

        // GET: /Product
        public async Task<IActionResult> Index()
        {
            try
            {
                var products = await _storage.GetAllEntitiesAsync<Product>("Products");
                return View(products);
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error loading products: {ex.Message}";
                return View(new List<Product>());
            }
        }

        // GET: /Product/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: /Product/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Product product, IFormFile? imageFile)
        {
            if (!ModelState.IsValid)
                return View(product);

            try
            {
                // Set up the product entity
                product.PartitionKey = "Products";
                product.RowKey = Guid.NewGuid().ToString();
                product.ProductId = product.RowKey; // Use RowKey as ProductId for consistency

                // Handle optional image upload
                if (imageFile?.Length > 0)
                {
                    var url = await _storage.UploadBlobAsync(BlobContainerName, imageFile);
                    product.ImageUrl = url;
                }
                else
                {
                    product.ImageUrl = null; // Explicitly set to null if no image
                }

                await _storage.AddEntityAsync(product);
                TempData["SuccessMessage"] = "Product created successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error creating product: {ex.Message}";
                return View(product);
            }
        }

        // GET: /Product/Details/{id}
        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                TempData["ErrorMessage"] = "Invalid product ID.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                var product = await _storage.GetEntityAsync<Product>("Products", id);
                if (product == null)
                {
                    TempData["ErrorMessage"] = "Product not found.";
                    return RedirectToAction(nameof(Index));
                }

                return View(product);
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error retrieving product: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: /Product/Edit/{id}
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                TempData["ErrorMessage"] = "Invalid product ID.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                var product = await _storage.GetEntityAsync<Product>("Products", id);
                if (product == null)
                {
                    TempData["ErrorMessage"] = "Product not found.";
                    return RedirectToAction(nameof(Index));
                }

                return View(product);
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error retrieving product: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: /Product/Edit/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, Product updated, IFormFile? imageFile)
        {
            if (id != updated.RowKey)
            {
                TempData["ErrorMessage"] = "Product ID mismatch.";
                return RedirectToAction(nameof(Index));
            }

            if (!ModelState.IsValid)
                return View(updated);

            try
            {
                var original = await _storage.GetEntityAsync<Product>("Products", id);
                if (original == null)
                {
                    TempData["ErrorMessage"] = "Product not found.";
                    return RedirectToAction(nameof(Index));
                }

                // Update product properties
                original.ProductName = updated.ProductName;
                original.Price = updated.Price;
                original.Description = updated.Description;
                original.StockAvailable = updated.StockAvailable;

                // Handle optional image update
                if (imageFile?.Length > 0)
                {
                    original.ImageUrl = await _storage.UploadBlobAsync(BlobContainerName, imageFile);
                }
                // If no new image is uploaded, keep the existing ImageUrl

                await _storage.UpdateEntityAsync(original);
                TempData["SuccessMessage"] = "Product updated successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error updating product: {ex.Message}";
                return View(updated);
            }
        }

        // POST: /Product/Delete/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                TempData["ErrorMessage"] = "Invalid product ID.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                var product = await _storage.GetEntityAsync<Product>("Products", id);
                if (product == null)
                {
                    TempData["ErrorMessage"] = "Product not found.";
                    return RedirectToAction(nameof(Index));
                }

                await _storage.DeleteEntityAsync<Product>(product.PartitionKey, product.RowKey);
                TempData["SuccessMessage"] = "Product deleted successfully.";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error deleting product: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
