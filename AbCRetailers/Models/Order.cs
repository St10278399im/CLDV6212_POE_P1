using Azure;
using Azure.Data.Tables;
using System.ComponentModel.DataAnnotations;

namespace AbCRetailers.Models
{
    public class Order : ITableEntity
    {
        // Use "Orders" as partition key to match table name
        public string PartitionKey { get; set; } = "Orders";
        public string RowKey { get; set; } = Guid.NewGuid().ToString();
        public DateTimeOffset? Timestamp { get; set; }
        public ETag ETag { get; set; }

        [Display(Name = "Customer ID")]
        [Required(ErrorMessage = "Customer is required")]
        public string CustomerId { get; set; }

        [Display(Name = "Customer Username")]
        public string Username { get; set; } = string.Empty; // Will be populated from selected customer

        [Display(Name = "Product ID")]
        [Required(ErrorMessage = "Product is required")]
        public string ProductId { get; set; }

        [Display(Name = "Product Name")]
        public string ProductName { get; set; } = string.Empty; // Will be populated from selected product

        [Display(Name = "Order Date")]
        [DataType(DataType.Date)]
        public DateTime OrderDate { get; set; } = DateTime.Now;

        [Display(Name = "Quantity")]
        [Required(ErrorMessage = "Quantity is required")]
        [Range(1, 1000, ErrorMessage = "Quantity must be at least 1")]
        public int Quantity { get; set; }

        [Display(Name = "Unit Price")]
        [Range(0.01, double.MaxValue, ErrorMessage = "Unit price must be greater than 0")]
        public double UnitPrice { get; set; } // Will be populated from selected product

        [Display(Name = "Total Price")]
        public double TotalPrice { get; set; } // Will be calculated

        [Display(Name = "Status")]
        [StringLength(30)]
        public string Status { get; set; } = "Pending";
    }
}