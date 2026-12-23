using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using MBHMS.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MBHMS.Infrastructure.Services;

public class SupabaseStorageService : IStorageService
{
    private static readonly HttpClient SharedHttpClient = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    private readonly IConfiguration _configuration;
    private readonly ILogger<SupabaseStorageService> _logger;
    private readonly HttpClient _httpClient;

    public SupabaseStorageService(
        IConfiguration configuration,
        ILogger<SupabaseStorageService> logger,
        HttpClient? httpClient = null)
    {
        _configuration = configuration;
        _logger = logger;
        _httpClient = httpClient ?? SharedHttpClient;
    }

    public async Task<string> UploadPublicFileAsync(
        string bucketName,
        string fileName,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = NormalizeObjectKey(fileName);
        if (!TryGetSupabaseConfig(out var baseUrl, out var serviceKey))
        {
            await SaveLocalFallbackAsync(bucketName, normalizedKey, content, cancellationToken);
            return $"/uploads/{bucketName}/{normalizedKey}";
        }

        await UploadToSupabaseAsync(baseUrl, serviceKey, bucketName, normalizedKey, content, contentType, cancellationToken);
        return $"{baseUrl}/storage/v1/object/public/{bucketName}/{normalizedKey}";
    }

    public async Task<string> UploadPrivateFileAsync(
        string bucketName,
        string fileName,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = NormalizeObjectKey(fileName);
        if (!TryGetSupabaseConfig(out var baseUrl, out var serviceKey))
        {
            await SaveLocalFallbackAsync(bucketName, normalizedKey, content, cancellationToken);
            return normalizedKey;
        }

        await UploadToSupabaseAsync(baseUrl, serviceKey, bucketName, normalizedKey, content, contentType, cancellationToken);
        return normalizedKey;
    }

    public async Task<string> GetSignedUrlAsync(
        string bucketName,
        string fileName,
        int expirySeconds = 900,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = NormalizeObjectKey(fileName);
        if (!TryGetSupabaseConfig(out var baseUrl, out var serviceKey))
        {
            _logger.LogWarning(
                "Supabase Storage chưa cấu hình khóa thật. Trả về đường dẫn dev cục bộ cho {Bucket}/{Key}.",
                bucketName,
                normalizedKey);
            return $"/uploads/{bucketName}/{normalizedKey}";
        }

        var endpoint = $"{baseUrl}/storage/v1/object/sign/{bucketName}/{normalizedKey}";
        var payload = JsonSerializer.Serialize(new { expiresIn = expirySeconds });

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };
        ApplySupabaseHeaders(request, serviceKey);

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError(
                "Không thể tạo Signed URL trên Supabase ({Bucket}/{Key}). HTTP {Status}: {Body}",
                bucketName,
                normalizedKey,
                (int)response.StatusCode,
                body);
            throw new InvalidOperationException("Không thể tạo liên kết bảo mật tạm thời cho tệp tin.");
        }

        using var doc = JsonDocument.Parse(body);
        var signedPath = doc.RootElement.TryGetProperty("signedURL", out var prop)
            ? prop.GetString()
            : doc.RootElement.TryGetProperty("signedUrl", out var altProp)
                ? altProp.GetString()
                : null;

        if (string.IsNullOrWhiteSpace(signedPath))
        {
            throw new InvalidOperationException("Phản hồi Signed URL từ Supabase không hợp lệ.");
        }

        if (signedPath.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || signedPath.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return signedPath;
        }

        return signedPath.StartsWith("/storage/v1", StringComparison.OrdinalIgnoreCase)
            ? $"{baseUrl}{signedPath}"
            : $"{baseUrl}/storage/v1{signedPath}";
    }

    public async Task DeleteFileAsync(
        string bucketName,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = NormalizeObjectKey(fileName);
        if (string.IsNullOrWhiteSpace(normalizedKey))
        {
            return;
        }

        if (!TryGetSupabaseConfig(out var baseUrl, out var serviceKey))
        {
            DeleteLocalFallback(bucketName, normalizedKey);
            return;
        }

        var endpoint = $"{baseUrl}/storage/v1/object/{bucketName}/{normalizedKey}";
        using var request = new HttpRequestMessage(HttpMethod.Delete, endpoint);
        ApplySupabaseHeaders(request, serviceKey);

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.NotFound)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogWarning(
                "Xóa tệp trên Supabase Storage thất bại ({Bucket}/{Key}). HTTP {Status}: {Body}",
                bucketName,
                normalizedKey,
                (int)response.StatusCode,
                body);
        }
    }

    private async Task UploadToSupabaseAsync(
        string baseUrl,
        string serviceKey,
        string bucketName,
        string normalizedKey,
        Stream content,
        string contentType,
        CancellationToken cancellationToken)
    {
        var endpoint = $"{baseUrl}/storage/v1/object/{bucketName}/{normalizedKey}";
        using var memory = new MemoryStream();
        await content.CopyToAsync(memory, cancellationToken);

        using var byteContent = new ByteArrayContent(memory.ToArray());
        byteContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = byteContent
        };
        ApplySupabaseHeaders(request, serviceKey);
        request.Headers.Add("x-upsert", "true");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError(
                "Tải tệp lên Supabase Storage thất bại ({Bucket}/{Key}). HTTP {Status}: {Body}",
                bucketName,
                normalizedKey,
                (int)response.StatusCode,
                body);
            throw new InvalidOperationException(
                $"Không thể lưu trữ tệp lên Supabase Storage (mã lỗi {(int)response.StatusCode}).");
        }
    }

    private bool TryGetSupabaseConfig(out string baseUrl, out string serviceKey)
    {
        baseUrl = (_configuration["Supabase:Url"] ?? string.Empty).Trim().TrimEnd('/');
        serviceKey = (_configuration["Supabase:ServiceRoleKey"] ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(baseUrl)
            || string.IsNullOrWhiteSpace(serviceKey)
            || baseUrl.Contains("your-project-ref", StringComparison.OrdinalIgnoreCase)
            || serviceKey.StartsWith("YOUR_SUPABASE_", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private static void ApplySupabaseHeaders(HttpRequestMessage request, string serviceKey)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", serviceKey);
        request.Headers.Add("apikey", serviceKey);
    }

    private static string NormalizeObjectKey(string rawKey)
    {
        return rawKey.Trim().Replace('\\', '/').TrimStart('/');
    }

    private string ResolveLocalBucketRoot(string bucketName)
    {
        var configuredUploadsRoot = _configuration["Storage:LocalUploadsRoot"];
        var uploadsRoot = !string.IsNullOrWhiteSpace(configuredUploadsRoot)
            ? configuredUploadsRoot
            : Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads");
        return Path.Combine(uploadsRoot, bucketName);
    }

    private async Task SaveLocalFallbackAsync(
        string bucketName,
        string normalizedKey,
        Stream content,
        CancellationToken cancellationToken)
    {
        var rootPath = ResolveLocalBucketRoot(bucketName);
        var targetPath = Path.GetFullPath(Path.Combine(rootPath, normalizedKey.Replace('/', Path.DirectorySeparatorChar)));

        if (!targetPath.StartsWith(Path.GetFullPath(rootPath), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Đường dẫn tệp lưu trữ không hợp lệ.");
        }

        var directory = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var fileStream = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(fileStream, cancellationToken);

        _logger.LogWarning(
            "Supabase Storage chưa cấu hình khóa thật. Đã lưu tệp tạm ở chế độ dev cục bộ: {Path}",
            targetPath);
    }

    private void DeleteLocalFallback(string bucketName, string normalizedKey)
    {
        var rootPath = ResolveLocalBucketRoot(bucketName);
        var targetPath = Path.GetFullPath(Path.Combine(rootPath, normalizedKey.Replace('/', Path.DirectorySeparatorChar)));

        if (targetPath.StartsWith(Path.GetFullPath(rootPath), StringComparison.OrdinalIgnoreCase)
            && File.Exists(targetPath))
        {
            File.Delete(targetPath);
        }
    }
}
