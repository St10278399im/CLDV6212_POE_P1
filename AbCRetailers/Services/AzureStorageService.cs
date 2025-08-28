using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AbCRetailers.Models;
using Azure;
using Azure.Data.Tables;
using Azure.Storage.Blobs;
using Azure.Storage.Files.Shares;
using Azure.Storage.Queues;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AbCRetailers.Services
{
    public class AzureStorageService : IAzureStorageService
    {
        private readonly TableServiceClient _tableServiceClient;
        private readonly BlobServiceClient _blobServiceClient;
        private readonly QueueServiceClient _queueServiceClient;
        private readonly ShareServiceClient _shareServiceClient;
        private readonly ILogger<AzureStorageService> _logger;

        public AzureStorageService(IConfiguration configuration, ILogger<AzureStorageService> logger)
        {
            string connectionString = configuration.GetConnectionString("AzureStorage")
                ?? throw new InvalidOperationException("Azure Storage connection string not found");

            _tableServiceClient = new TableServiceClient(connectionString);
            _blobServiceClient = new BlobServiceClient(connectionString);
            _queueServiceClient = new QueueServiceClient(connectionString);
            _shareServiceClient = new ShareServiceClient(connectionString);
            _logger = logger;

            InitializeStorageAsync().Wait();
        }

        private async Task InitializeStorageAsync()
        {
            await _tableServiceClient.CreateTableIfNotExistsAsync("Customers");
            await _tableServiceClient.CreateTableIfNotExistsAsync("Products");
            await _tableServiceClient.CreateTableIfNotExistsAsync("Orders");
            await _blobServiceClient.GetBlobContainerClient("product-images").CreateIfNotExistsAsync();
            await _blobServiceClient.GetBlobContainerClient("payment-proofs").CreateIfNotExistsAsync();
            await _queueServiceClient.GetQueueClient("order-notifications").CreateIfNotExistsAsync();
            await _queueServiceClient.GetQueueClient("stock-updates").CreateIfNotExistsAsync();
            var shareClient = _shareServiceClient.GetShareClient("contracts");
            await shareClient.CreateIfNotExistsAsync();
            await shareClient.GetDirectoryClient("payments").CreateIfNotExistsAsync();
        }

        private static string GetTableName<T>()
        {
            return typeof(T).Name switch
            {
                nameof(Customer) => "Customers",
                nameof(Product) => "Products",
                nameof(Order) => "Orders",
                _ => typeof(T).Name + "s"
            };
        }

        // Table Storage Operations

        public async Task<List<T>> GetAllEntitiesAsync<T>() where T : class, ITableEntity, new()
        {
            var tableClient = _tableServiceClient.GetTableClient(GetTableName<T>());
            var results = new List<T>();
            await foreach (var entity in tableClient.QueryAsync<T>())
            {
                results.Add(entity);
            }
            return results;
        }

        public async Task<List<T>> GetAllEntitiesAsync<T>(string tableName) where T : class, ITableEntity, new()
        {
            var tableClient = _tableServiceClient.GetTableClient(tableName);
            var results = new List<T>();
            await foreach (var entity in tableClient.QueryAsync<T>())
            {
                results.Add(entity);
            }
            return results;
        }

        public async Task<T?> GetEntityAsync<T>(string partitionKey, string rowKey) where T : class, ITableEntity, new()
        {
            var tableClient = _tableServiceClient.GetTableClient(GetTableName<T>());
            try
            {
                var result = await tableClient.GetEntityAsync<T>(partitionKey, rowKey);
                return result.Value;
            }
            catch (RequestFailedException ex) when (ex.Status == 404)
            {
                _logger.LogWarning($"Entity not found: PartitionKey={partitionKey}, RowKey={rowKey}");
                return null;
            }
        }

        public async Task<T> AddEntityAsync<T>(T entity) where T : class, ITableEntity
        {
            var tableClient = _tableServiceClient.GetTableClient(GetTableName<T>());

            // Ensure PartitionKey and RowKey are set
            if (string.IsNullOrEmpty(entity.PartitionKey))
            {
                entity.PartitionKey = GetTableName<T>();
            }
            if (string.IsNullOrEmpty(entity.RowKey))
            {
                entity.RowKey = Guid.NewGuid().ToString();
            }

            await tableClient.AddEntityAsync(entity);
            _logger.LogInformation($"Entity added successfully: {typeof(T).Name}");
            return entity;
        }

        public async Task<T> UpdateEntityAsync<T>(T entity) where T : class, ITableEntity
        {
            var tableClient = _tableServiceClient.GetTableClient(GetTableName<T>());
            await tableClient.UpdateEntityAsync(entity, entity.ETag, TableUpdateMode.Replace);
            _logger.LogInformation($"Entity updated successfully: {typeof(T).Name}");
            return entity;
        }

        public async Task DeleteEntityAsync<T>(string partitionKey, string rowKey) where T : class, ITableEntity, new()
        {
            var tableClient = _tableServiceClient.GetTableClient(GetTableName<T>());
            await tableClient.DeleteEntityAsync(partitionKey, rowKey);
            _logger.LogInformation($"Entity deleted successfully: PartitionKey={partitionKey}, RowKey={rowKey}");
        }

        // Blob Storage Operations

        public async Task<string> UploadBlobAsync(string containerName, IFormFile file)
        {
            return await UploadBlobAsync(containerName, file, Guid.NewGuid() + Path.GetExtension(file.FileName));
        }

        public async Task<string> UploadBlobAsync(string containerName, IFormFile file, string fileName)
        {
            try
            {
                var containerClient = _blobServiceClient.GetBlobContainerClient(containerName);
                await containerClient.CreateIfNotExistsAsync();

                var blobClient = containerClient.GetBlobClient(fileName);
                using var stream = file.OpenReadStream();
                await blobClient.UploadAsync(stream, overwrite: true);

                _logger.LogInformation($"Blob uploaded successfully: {fileName} to container {containerName}");
                return blobClient.Uri.ToString();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error uploading blob to container {containerName}");
                throw;
            }
        }

        public async Task DeleteBlobAsync(string blobName, string containerName)
        {
            var containerClient = _blobServiceClient.GetBlobContainerClient(containerName);
            var blobClient = containerClient.GetBlobClient(blobName);
            await blobClient.DeleteIfExistsAsync();
            _logger.LogInformation($"Blob deleted: {blobName} from container {containerName}");
        }

        // Queue Storage Operations

        public async Task SendMessageAsync(string queueName, string message)
        {
            var queueClient = _queueServiceClient.GetQueueClient(queueName);
            await queueClient.CreateIfNotExistsAsync();
            await queueClient.SendMessageAsync(message);
            _logger.LogInformation($"Message sent to queue {queueName}");
        }

        public async Task<string?> ReceiveMessageAsync(string queueName)
        {
            var queueClient = _queueServiceClient.GetQueueClient(queueName);
            await queueClient.CreateIfNotExistsAsync();

            var response = await queueClient.ReceiveMessageAsync();
            if (response.Value != null)
            {
                await queueClient.DeleteMessageAsync(response.Value.MessageId, response.Value.PopReceipt);
                _logger.LogInformation($"Message received from queue {queueName}");
                return response.Value.MessageText;
            }

            return null;
        }

        // File Share Operations

        public async Task<string> UploadToFileShareAsync(IFormFile file, string shareName, string directoryName = "")
        {
            var shareClient = _shareServiceClient.GetShareClient(shareName);
            await shareClient.CreateIfNotExistsAsync();

            ShareDirectoryClient directoryClient = shareClient.GetRootDirectoryClient();
            if (!string.IsNullOrEmpty(directoryName))
            {
                directoryClient = shareClient.GetDirectoryClient(directoryName);
                await directoryClient.CreateIfNotExistsAsync();
            }

            var fileClient = directoryClient.GetFileClient(file.FileName);
            using var stream = file.OpenReadStream();
            await fileClient.CreateAsync(stream.Length);
            await fileClient.UploadAsync(stream);

            _logger.LogInformation($"File uploaded to share: {shareName}/{directoryName}/{file.FileName}");
            return fileClient.Uri.ToString();
        }

        public async Task<byte[]> DownloadFromFileShareAsync(string shareName, string fileName, string directoryName = "")
        {
            var shareClient = _shareServiceClient.GetShareClient(shareName);
            ShareDirectoryClient directoryClient = shareClient.GetRootDirectoryClient();

            if (!string.IsNullOrEmpty(directoryName))
            {
                directoryClient = shareClient.GetDirectoryClient(directoryName);
            }

            var fileClient = directoryClient.GetFileClient(fileName);
            var response = await fileClient.DownloadAsync();

            using var memoryStream = new MemoryStream();
            await response.Value.Content.CopyToAsync(memoryStream);

            _logger.LogInformation($"File downloaded from share: {shareName}/{directoryName}/{fileName}");
            return memoryStream.ToArray();
        }
    }
}