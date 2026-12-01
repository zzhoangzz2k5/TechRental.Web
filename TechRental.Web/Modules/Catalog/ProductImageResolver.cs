using TechRental.Web.Domain.Entities;

namespace TechRental.Web.Modules.Catalog;

public static class ProductImageResolver
{
    private static readonly IReadOnlyDictionary<string, string> SeedImages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["ILCE-7M3"] = "/images/products/sony-alpha-a7-iii.jpg",
        ["EOS R6"] = "/images/products/canon-eos-r6.jpg",
        ["SEL2470GM"] = "/images/products/sony-fe-24-70mm-gm.jpg",
        ["AIR3"] = "/images/products/dji-air-3.jpg",
        ["M3 Pro"] = "/images/products/macbook-pro-14-m3-pro.jpg",
        ["RS3"] = "/images/products/dji-rs-3.jpg",
        ["EB-FH52"] = "/images/products/epson-eb-fh52.jpg"
    };

    public static string Resolve(Product product)
    {
        var imageUrl = product.ImageUrl?.Trim();
        if ((string.IsNullOrWhiteSpace(imageUrl) || imageUrl.Contains("images.unsplash.com", StringComparison.OrdinalIgnoreCase))
            && SeedImages.TryGetValue(product.Model, out var seededImage))
            return seededImage;

        if (Uri.TryCreate(imageUrl, UriKind.Absolute, out var imageUri) && imageUri.Scheme is "http" or "https")
            return imageUri.ToString();

        if (!string.IsNullOrWhiteSpace(imageUrl) && !imageUrl.Contains("..", StringComparison.Ordinal))
        {
            var localPath = imageUrl.Replace('\\', '/');
            if (localPath.StartsWith("wwwroot/", StringComparison.OrdinalIgnoreCase))
                localPath = localPath["wwwroot/".Length..];
            localPath = "/" + localPath.TrimStart('~', '/');
            if (localPath.Length > 1 && !localPath.Contains(':'))
                return localPath;
        }

        var categoryName = product.Category?.Name ?? string.Empty;
        return categoryName switch
        {
            "Máy ảnh" => "/images/products/sony-alpha-a7-iii.jpg",
            "Ống kính" => "/images/products/sony-fe-24-70mm-gm.jpg",
            "Flycam" => "/images/products/dji-air-3.jpg",
            "Laptop" => "/images/products/macbook-pro-14-m3-pro.jpg",
            "Gimbal" => "/images/products/dji-rs-3.jpg",
            "Máy chiếu" => "/images/products/epson-eb-fh52.jpg",
            _ => product.Name.Contains("iPhone", StringComparison.OrdinalIgnoreCase)
                || product.Model.Contains("iPhone", StringComparison.OrdinalIgnoreCase)
                ? "/images/iphone18pro-1280x720.png"
                : "/images/gear-placeholder.svg"
        };
    }
}
