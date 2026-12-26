using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MaoussoumSaifEddine_MVC.Data;
using MaoussoumSaifEddine_MVC.Entity;
using MaoussoumSaifEddine_MVC.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MaoussoumSaifEddine_MVC.Services;

public interface IHairstyleAiService
{
    IReadOnlyList<string> SupportedFaceShapes { get; }

    /// <summary>Validation stricte du portrait : présence, taille, extension, MIME et signature binaire.</summary>
    OperationResult ValidatePortrait(IFormFile? portrait);

    /// <summary>
    /// Sauvegarde le portrait, génère des propositions (Azure OpenAI si configuré, sinon fallback local
    /// déterministe) et enregistre le résultat dans HairstyleGenerations.
    /// </summary>
    Task<OperationResult<HairstyleGeneration>> GenerateAsync(string clientId, IFormFile? portrait, string? faceShape, string? requestedStyle, CancellationToken ct = default);

    Task<List<HairstyleGeneration>> GetHistoryAsync(string clientId, int take = 10, CancellationToken ct = default);
    Task<HairstyleGeneration?> GetByIdAsync(int id, string clientId, CancellationToken ct = default);
    IReadOnlyList<HairstyleSuggestion> ParseSuggestions(string? json);
}

public class HairstyleAiService : IHairstyleAiService
{
    public const string AutoFaceShape = "Auto";
    public const string ProviderAzure = "AzureOpenAI";
    public const string ProviderLocal = "LocalFallback";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static readonly Dictionary<string, string[]> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = new[] { "image/jpeg", "image/pjpeg" },
        [".jpeg"] = new[] { "image/jpeg", "image/pjpeg" },
        [".png"] = new[] { "image/png" },
        [".webp"] = new[] { "image/webp" }
    };

    private static readonly string[] FaceShapes = { "Ovale", "Ronde", "Carrée", "Rectangulaire", "Cœur", "Diamant" };

    private static readonly Dictionary<string, HairstyleSuggestion[]> Catalogue = new()
    {
        ["Ovale"] = new[]
        {
            S("Pompadour moderne", "Volume sur le dessus coiffé vers l'arrière, côtés courts.", "Les proportions équilibrées du visage ovale supportent le volume sans l'allonger.", "Élevé", "Dégradé Américain (Fade)"),
            S("Crew cut texturé", "Coupe courte et nette, dessus légèrement texturé.", "Met en valeur la symétrie naturelle du visage.", "Faible", "Coupe Classique"),
            S("Quiff + barbe de 3 jours", "Mèche avant relevée et barbe courte entretenue.", "Ajoute du caractère tout en gardant l'harmonie des traits.", "Moyen", "Forfait Coupe + Barbe"),
            S("Side part classique", "Raie sur le côté, finition gentleman.", "Style intemporel qui sublime un visage ovale.", "Moyen", "Coupe Classique")
        },
        ["Ronde"] = new[]
        {
            S("Undercut avec volume", "Côtés très courts, dessus long et relevé.", "Le volume vertical allonge visuellement un visage rond.", "Moyen", "Dégradé Américain (Fade)"),
            S("Faux hawk", "Bande centrale plus longue, côtés dégradés.", "Crée de la hauteur et des angles.", "Moyen", "Dégradé Américain (Fade)"),
            S("Barbe carrée structurée", "Barbe dense taillée avec une ligne de mâchoire nette.", "Dessine une mâchoire plus anguleuse.", "Moyen", "Taille de Barbe"),
            S("High fade + quiff", "Dégradé haut et mèche relevée.", "Affine les côtés et allonge la silhouette du visage.", "Élevé", "Forfait Coupe + Barbe")
        },
        ["Carrée"] = new[]
        {
            S("Buzz cut dégradé", "Coupe très courte uniforme avec dégradé bas.", "Souligne une mâchoire forte de façon masculine.", "Faible", "Dégradé Américain (Fade)"),
            S("Textured crop", "Frange courte texturée, côtés dégradés.", "Adoucit les angles du front.", "Faible", "Coupe Classique"),
            S("Slick back léger", "Cheveux mi-longs coiffés en arrière.", "Équilibre la largeur de la mâchoire.", "Moyen", "Coupe Classique"),
            S("Barbe courte arrondie", "Barbe courte aux contours légèrement arrondis.", "Atténue les angles marqués du bas du visage.", "Moyen", "Taille de Barbe")
        },
        ["Rectangulaire"] = new[]
        {
            S("Frange texturée", "Frange tombant sur le front, côtés mi-courts.", "Raccourcit visuellement un visage long.", "Moyen", "Coupe Classique"),
            S("Side part avec côtés fournis", "Raie latérale, côtés peu dégradés.", "Ajoute de la largeur plutôt que de la hauteur.", "Moyen", "Coupe Classique"),
            S("Barbe pleine moyenne", "Barbe fournie sur les joues.", "Élargit le bas du visage et équilibre la longueur.", "Moyen", "Taille de Barbe"),
            S("Caesar cut", "Coupe courte avec frange droite.", "Évite d'ajouter de la hauteur sur le dessus.", "Faible", "Coupe Classique")
        },
        ["Cœur"] = new[]
        {
            S("Mi-long décoiffé", "Longueurs moyennes souples, effet naturel.", "Équilibre un front large et un menton fin.", "Moyen", "Coupe Classique"),
            S("Fringe latérale", "Frange balayée sur le côté.", "Réduit visuellement la largeur du front.", "Moyen", "Coupe Classique"),
            S("Barbe fournie au menton", "Barbe concentrée sur le menton et la mâchoire.", "Ajoute du volume au bas du visage.", "Moyen", "Forfait Coupe + Barbe"),
            S("Low fade texturé", "Dégradé bas, dessus texturé.", "Garde de la matière sur les côtés pour l'équilibre.", "Faible", "Dégradé Américain (Fade)")
        },
        ["Diamant"] = new[]
        {
            S("Frange texturée longue", "Frange épaisse et texture sur le dessus.", "Élargit le front pour équilibrer les pommettes.", "Moyen", "Coupe Classique"),
            S("Taper fade + volume", "Dégradé progressif et volume modéré.", "Adoucit la largeur des pommettes.", "Moyen", "Dégradé Américain (Fade)"),
            S("Barbe pleine courte", "Barbe uniforme et courte.", "Élargit le menton pour harmoniser les traits.", "Moyen", "Taille de Barbe"),
            S("Coupe mi-longue arrière", "Longueurs coiffées vers l'arrière.", "Met en valeur les pommettes sans les accentuer.", "Élevé", "Coupe Classique")
        }
    };

    private readonly ApplicationDbContext _context;
    private readonly HttpClient _httpClient;
    private readonly IWebHostEnvironment _environment;
    private readonly UploadOptions _uploadOptions;
    private readonly AzureOpenAIOptions _aiOptions;
    private readonly ILogger<HairstyleAiService> _logger;

    public HairstyleAiService(
        ApplicationDbContext context,
        HttpClient httpClient,
        IWebHostEnvironment environment,
        IOptions<UploadOptions> uploadOptions,
        IOptions<AzureOpenAIOptions> aiOptions,
        ILogger<HairstyleAiService> logger)
    {
        _context = context;
        _httpClient = httpClient;
        _environment = environment;
        _uploadOptions = uploadOptions.Value;
        _aiOptions = aiOptions.Value;
        _logger = logger;
    }

    public IReadOnlyList<string> SupportedFaceShapes => FaceShapes;

    // ---------------------------------------------------------------- Validation

    public OperationResult ValidatePortrait(IFormFile? portrait)
    {
        if (portrait == null || portrait.Length == 0)
        {
            return OperationResult.Failure("Veuillez sélectionner une photo portrait.");
        }

        if (portrait.Length > _uploadOptions.MaxPortraitSizeBytes)
        {
            return OperationResult.Failure($"La photo dépasse la taille maximale autorisée ({_uploadOptions.MaxPortraitSizeBytes / (1024 * 1024)} Mo).");
        }

        var extension = Path.GetExtension(portrait.FileName).ToLowerInvariant();
        if (string.IsNullOrEmpty(extension) || !_uploadOptions.EffectiveExtensions.Contains(extension) || !AllowedMimeTypes.ContainsKey(extension))
        {
            return OperationResult.Failure("Format non autorisé. Formats acceptés : JPG, JPEG, PNG, WEBP.");
        }

        if (!AllowedMimeTypes[extension].Contains(portrait.ContentType, StringComparer.OrdinalIgnoreCase))
        {
            return OperationResult.Failure("Le type MIME du fichier ne correspond pas à son extension.");
        }

        var header = new byte[12];
        using (var stream = portrait.OpenReadStream())
        {
            var read = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
            if (read < header.Length || !HasValidSignature(header, extension))
            {
                return OperationResult.Failure("Le contenu du fichier n'est pas une image valide.");
            }
        }

        return OperationResult.Success();
    }

    // ---------------------------------------------------------------- Génération

    public async Task<OperationResult<HairstyleGeneration>> GenerateAsync(string clientId, IFormFile? portrait, string? faceShape, string? requestedStyle, CancellationToken ct = default)
    {
        var validation = ValidatePortrait(portrait);
        if (!validation.Succeeded)
        {
            return OperationResult<HairstyleGeneration>.Failure(validation.Message);
        }

        if (!await _context.Users.AnyAsync(u => u.Id == clientId, ct))
        {
            return OperationResult<HairstyleGeneration>.Failure("Client introuvable.");
        }

        var style = string.IsNullOrWhiteSpace(requestedStyle) ? null : requestedStyle.Trim();
        if (style is { Length: > 200 })
        {
            return OperationResult<HairstyleGeneration>.Failure("Le style demandé ne peut pas dépasser 200 caractères.");
        }

        var selectedShape = NormalizeFaceShape(faceShape);
        if (selectedShape == null)
        {
            return OperationResult<HairstyleGeneration>.Failure("Forme de visage invalide.");
        }

        byte[] imageBytes;
        await using (var memory = new MemoryStream())
        {
            await portrait!.CopyToAsync(memory, ct);
            imageBytes = memory.ToArray();
        }

        var extension = Path.GetExtension(portrait.FileName).ToLowerInvariant();
        var relativePath = await SavePortraitAsync(imageBytes, extension, ct);

        List<HairstyleSuggestion>? suggestions = null;
        var provider = ProviderLocal;
        var finalShape = selectedShape;

        if (_aiOptions.IsConfigured)
        {
            try
            {
                var aiResult = await CallAzureOpenAiAsync(imageBytes, AllowedMimeTypes[extension][0], selectedShape, style, ct);
                if (aiResult.Suggestions.Count > 0)
                {
                    suggestions = aiResult.Suggestions;
                    finalShape = aiResult.FaceShape ?? selectedShape;
                    provider = ProviderAzure;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or KeyNotFoundException)
            {
                _logger.LogWarning(ex, "Azure OpenAI indisponible : bascule sur le fallback local.");
            }
        }

        if (suggestions == null)
        {
            (finalShape, suggestions) = GenerateLocalSuggestions(imageBytes, selectedShape, style);
        }

        if (finalShape == AutoFaceShape)
        {
            finalShape = FaceShapes[0];
        }

        var generation = new HairstyleGeneration
        {
            ClientId = clientId,
            SourceImagePath = relativePath,
            FaceShape = Truncate(finalShape, 60),
            RequestedStyle = style,
            GeneratedSuggestionsJson = JsonSerializer.Serialize(suggestions, JsonOptions),
            ProviderUsed = provider,
            CreatedAt = DateTime.UtcNow
        };

        _context.HairstyleGenerations.Add(generation);
        await _context.SaveChangesAsync(ct);

        return OperationResult<HairstyleGeneration>.Success(generation,
            provider == ProviderAzure
                ? "Propositions générées par l'IA (Azure OpenAI)."
                : "Propositions générées par le moteur local (aucune clé IA configurée).");
    }

    public Task<List<HairstyleGeneration>> GetHistoryAsync(string clientId, int take = 10, CancellationToken ct = default) =>
        _context.HairstyleGenerations.AsNoTracking()
            .Where(h => h.ClientId == clientId)
            .OrderByDescending(h => h.CreatedAt)
            .Take(Math.Clamp(take, 1, 50))
            .ToListAsync(ct);

    public Task<HairstyleGeneration?> GetByIdAsync(int id, string clientId, CancellationToken ct = default) =>
        _context.HairstyleGenerations.AsNoTracking()
            .FirstOrDefaultAsync(h => h.Id == id && h.ClientId == clientId, ct);

    public IReadOnlyList<HairstyleSuggestion> ParseSuggestions(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Array.Empty<HairstyleSuggestion>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<HairstyleSuggestion>>(json, JsonOptions) ?? new List<HairstyleSuggestion>();
        }
        catch (JsonException)
        {
            return Array.Empty<HairstyleSuggestion>();
        }
    }

    // ---------------------------------------------------------------- Fallback local

    private static (string FaceShape, List<HairstyleSuggestion> Suggestions) GenerateLocalSuggestions(byte[] imageBytes, string faceShape, string? requestedStyle)
    {
        // Déterministe : même image + mêmes paramètres => mêmes propositions.
        var seedInput = Concat(imageBytes, Encoding.UTF8.GetBytes($"{faceShape}|{requestedStyle}"));
        var hash = SHA256.HashData(seedInput);

        var shape = faceShape == AutoFaceShape
            ? FaceShapes[hash[0] % FaceShapes.Length]
            : faceShape;

        var pool = Catalogue[shape];
        var offset = hash[1] % pool.Length;
        var suggestions = Enumerable.Range(0, 3)
            .Select(i => Clone(pool[(offset + i) % pool.Length]))
            .ToList();

        if (!string.IsNullOrWhiteSpace(requestedStyle))
        {
            suggestions.Insert(0, new HairstyleSuggestion
            {
                Name = $"{requestedStyle} (adapté visage {shape.ToLowerInvariant()})",
                Description = $"Votre demande « {requestedStyle} » ajustée par le barbier selon votre morphologie.",
                WhyItFits = $"Les longueurs et le dégradé seront adaptés à un visage {shape.ToLowerInvariant()} pour garder l'équilibre des proportions.",
                MaintenanceLevel = "Moyen",
                RecommendedService = "Forfait Coupe + Barbe"
            });
        }

        return (shape, suggestions);
    }

    // ---------------------------------------------------------------- Azure OpenAI

    private async Task<(string? FaceShape, List<HairstyleSuggestion> Suggestions)> CallAzureOpenAiAsync(
        byte[] imageBytes, string mimeType, string faceShape, string? requestedStyle, CancellationToken ct)
    {
        var url = $"{_aiOptions.Endpoint.TrimEnd('/')}/openai/deployments/{Uri.EscapeDataString(_aiOptions.DeploymentName)}/chat/completions?api-version={Uri.EscapeDataString(_aiOptions.ApiVersion)}";

        var prompt = new StringBuilder()
            .AppendLine("Tu es un barbier expert. Analyse ce portrait et propose 3 coupes/styles adaptés.")
            .AppendLine(faceShape == AutoFaceShape
                ? $"Détermine la forme du visage parmi : {string.Join(", ", FaceShapes)}."
                : $"Forme du visage indiquée par le client : {faceShape}.")
            .AppendLine(string.IsNullOrWhiteSpace(requestedStyle) ? "Aucun style imposé." : $"Style souhaité : {requestedStyle}.")
            .AppendLine("Réponds uniquement en JSON : {\"faceShape\":\"...\",\"suggestions\":[{\"name\":\"...\",\"description\":\"...\",\"whyItFits\":\"...\",\"maintenanceLevel\":\"Faible|Moyen|Élevé\",\"recommendedService\":\"...\"}]} en français.")
            .ToString();

        var payload = new
        {
            messages = new object[]
            {
                new { role = "system", content = "Tu conseilles des clients de barber shop. Tu réponds strictement en JSON valide." },
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "text", text = prompt },
                        new { type = "image_url", image_url = new { url = $"data:{mimeType};base64,{Convert.ToBase64String(imageBytes)}" } }
                    }
                }
            },
            temperature = 0.4,
            max_tokens = 900,
            response_format = new { type = "json_object" }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add("api-key", _aiOptions.ApiKey);
        request.Content = JsonContent.Create(payload);

        using var response = await _httpClient.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        await using var body = await response.Content.ReadAsStreamAsync(ct);
        using var document = await JsonDocument.ParseAsync(body, cancellationToken: ct);

        var content = document.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? throw new JsonException("Réponse IA vide.");

        using var resultDoc = JsonDocument.Parse(content);
        var root = resultDoc.RootElement;

        var detectedShape = root.TryGetProperty("faceShape", out var shapeElement) ? shapeElement.GetString() : null;
        var suggestions = root.TryGetProperty("suggestions", out var list)
            ? JsonSerializer.Deserialize<List<HairstyleSuggestion>>(list.GetRawText(), JsonOptions) ?? new List<HairstyleSuggestion>()
            : new List<HairstyleSuggestion>();

        suggestions = suggestions
            .Where(s => !string.IsNullOrWhiteSpace(s.Name))
            .Take(5)
            .Select(s => new HairstyleSuggestion
            {
                Name = Truncate(s.Name, 120),
                Description = Truncate(s.Description, 400),
                WhyItFits = Truncate(s.WhyItFits, 400),
                MaintenanceLevel = Truncate(s.MaintenanceLevel, 20),
                RecommendedService = Truncate(s.RecommendedService, 100)
            })
            .ToList();

        return (string.IsNullOrWhiteSpace(detectedShape) ? null : detectedShape, suggestions);
    }

    // ---------------------------------------------------------------- Helpers

    private async Task<string> SavePortraitAsync(byte[] bytes, string extension, CancellationToken ct)
    {
        var folderRelative = _uploadOptions.PortraitFolder.Trim('/', '\\').Replace('\\', '/');
        var folder = Path.Combine(_environment.WebRootPath, folderRelative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(folder);

        // Nom aléatoire : jamais le nom fourni par l'utilisateur (anti path traversal).
        var fileName = $"{Guid.NewGuid():N}{extension}";
        await File.WriteAllBytesAsync(Path.Combine(folder, fileName), bytes, ct);

        return $"/{folderRelative}/{fileName}";
    }

    private static string? NormalizeFaceShape(string? faceShape)
    {
        if (string.IsNullOrWhiteSpace(faceShape) || faceShape.Equals(AutoFaceShape, StringComparison.OrdinalIgnoreCase))
        {
            return AutoFaceShape;
        }

        return FaceShapes.FirstOrDefault(s => s.Equals(faceShape.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static bool HasValidSignature(byte[] header, string extension) => extension switch
    {
        ".jpg" or ".jpeg" => header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
        ".png" => header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                  header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
        ".webp" => header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                   header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,
        _ => false
    };

    private static HairstyleSuggestion S(string name, string description, string why, string maintenance, string service) =>
        new() { Name = name, Description = description, WhyItFits = why, MaintenanceLevel = maintenance, RecommendedService = service };

    private static HairstyleSuggestion Clone(HairstyleSuggestion s) =>
        new() { Name = s.Name, Description = s.Description, WhyItFits = s.WhyItFits, MaintenanceLevel = s.MaintenanceLevel, RecommendedService = s.RecommendedService };

    private static byte[] Concat(byte[] first, byte[] second)
    {
        var result = new byte[first.Length + second.Length];
        Buffer.BlockCopy(first, 0, result, 0, first.Length);
        Buffer.BlockCopy(second, 0, result, first.Length, second.Length);
        return result;
    }

    private static string Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) ? string.Empty : value.Length <= max ? value : value[..max];
}
