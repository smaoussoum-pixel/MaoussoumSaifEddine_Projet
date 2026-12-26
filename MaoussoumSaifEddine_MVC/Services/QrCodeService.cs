using MaoussoumSaifEddine_MVC.Models;
using Microsoft.Extensions.Options;
using QRCoder;

namespace MaoussoumSaifEddine_MVC.Services;

public interface IQrCodeService
{
    /// <summary>Génère un QR Code PNG côté serveur (QRCoder).</summary>
    byte[] GeneratePng(string content, int pixelsPerModule = 10);

    /// <summary>QR Code encodé en data URI (affichage direct dans une balise img).</summary>
    string GenerateDataUri(string content, int pixelsPerModule = 10);

    /// <summary>Enregistre le QR Code du salon dans wwwroot/qrcodes et renvoie son chemin web.</summary>
    Task<string> SaveSalonQrAsync(string content, CancellationToken ct = default);

    /// <summary>Construit l'URL absolue encodée dans le QR (PublicBaseUrl ou URL de la requête).</summary>
    string BuildAbsoluteUrl(string? requestBaseUrl, string relativePath);
}

public class QrCodeService : IQrCodeService
{
    private const int MaxContentLength = 1000;
    private const string QrFolder = "qrcodes";
    private const string SalonQrFileName = "salon-qr.png";

    private readonly IWebHostEnvironment _environment;
    private readonly SalonOptions _salon;

    public QrCodeService(IWebHostEnvironment environment, IOptions<SalonOptions> salon)
    {
        _environment = environment;
        _salon = salon.Value;
    }

    public byte[] GeneratePng(string content, int pixelsPerModule = 10)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new ArgumentException("Le contenu du QR Code est obligatoire.", nameof(content));
        }

        if (content.Length > MaxContentLength)
        {
            throw new ArgumentException($"Le contenu du QR Code dépasse {MaxContentLength} caractères.", nameof(content));
        }

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data);
        return png.GetGraphic(Math.Clamp(pixelsPerModule, 2, 40));
    }

    public string GenerateDataUri(string content, int pixelsPerModule = 10) =>
        $"data:image/png;base64,{Convert.ToBase64String(GeneratePng(content, pixelsPerModule))}";

    public async Task<string> SaveSalonQrAsync(string content, CancellationToken ct = default)
    {
        var folder = Path.Combine(_environment.WebRootPath, QrFolder);
        Directory.CreateDirectory(folder);

        var bytes = GeneratePng(content, 12);
        await File.WriteAllBytesAsync(Path.Combine(folder, SalonQrFileName), bytes, ct);

        return $"/{QrFolder}/{SalonQrFileName}";
    }

    public string BuildAbsoluteUrl(string? requestBaseUrl, string relativePath)
    {
        var baseUrl = !string.IsNullOrWhiteSpace(_salon.PublicBaseUrl) ? _salon.PublicBaseUrl : requestBaseUrl;
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new InvalidOperationException("Impossible de déterminer l'URL publique du salon (Salon:PublicBaseUrl).");
        }

        var path = string.IsNullOrWhiteSpace(relativePath) ? "/" : relativePath;
        return $"{baseUrl.TrimEnd('/')}/{path.TrimStart('/')}";
    }
}
