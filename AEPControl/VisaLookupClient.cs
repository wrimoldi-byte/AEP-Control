using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AEPControl;

public sealed record VisaProfile(string Nationality, string Issuer, string DocumentType, string Destination, string AgeBand)
{
    public static VisaProfile FromDocument(PassengerDocument doc, DateTime date)
    {
        var age = doc.BirthDate == DateTime.MinValue ? -1 : date.Year - doc.BirthDate.Year;
        if (age >= 0 && doc.BirthDate.Date > date.Date.AddYears(-age)) age--;
        return new VisaProfile(Country(doc.Nationality), Country(doc.IssuingCountry), doc.DocumentType,
            doc.Destination, age < 0 ? "DESCONOCIDA" : age < 2 ? "INFANTE" : age < 18 ? "MENOR" : "ADULTO");
    }
    private static string Country(string code) => code switch
    {
        "AR" => "ARG", "PE" => "PER", "CO" => "COL", "US" => "USA", "BR" => "BRA",
        "CL" => "CHL", "UY" => "URY", "CN" => "CHN", "VE" => "VEN", "IT" => "ITA",
        "BO" => "BOL", "PY" => "PRY", "EC" => "ECU", "MX" => "MEX", "ES" => "ESP",
        _ => code
    };
    public bool IsValid => Regex.IsMatch(Nationality, @"^[A-Z]{2,3}$") &&
        Regex.IsMatch(Issuer, @"^[A-Z]{2,3}$") && Regex.IsMatch(Destination, @"^[A-Z]{3}$") &&
        DocumentType is "P" or "I";
}

public sealed record VisaFinding(string Status, string Detail, string Sources, DateTime CheckedAt)
{
    public static VisaFinding Review(string detail) => new("Revisar", detail, "", DateTime.Now);
}

public sealed class VisaLookupClient
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(75) };
    private readonly HttpClient _client;
    public VisaLookupClient(HttpClient? client = null) => _client = client ?? Client;

    public static string BuildPrompt(VisaProfile p, DateTime date) =>
        $"Consulta migratoria orientativa de ingreso al país del aeropuerto {p.Destination}, desde AEP Argentina, fecha {date:yyyy-MM-dd}. " +
        $"Nacionalidad {p.Nationality}; país emisor {p.Issuer}; tipo {p.DocumentType} (P pasaporte ordinario, I identidad nacional); grupo etario {p.AgeBand}. " +
        "No se conoce itinerario posterior, residencia, motivo ni visas preexistentes. Usá Google Search y fuentes gubernamentales oficiales actuales, " +
        "no tu memoria ni blogs. Verificá admisión del tipo de documento, visa, excepciones, tránsito, fecha efectiva y otras condiciones. " +
        "Si no existe evidencia oficial clara o hay condiciones no resueltas, marcá REVISAR. " +
        "Primera línea exactamente REQUIERE_VISA, SIN_VISA_EN_PRINCIPIO o REVISAR. " +
        "Luego explicación en español breve y los enlaces oficiales directos y fechas de vigencia si disponibles. No autorices embarque.";

    public async Task<VisaFinding> LookupAsync(VisaProfile profile, DateTime date, VisionSettings settings, CancellationToken token)
    {
        if (!profile.IsValid) return VisaFinding.Review("Nacionalidad, destino, tipo de documento o edad sin confirmar.");
        settings.ReserveRequest();
        var payload = new
        {
            contents = new[] { new { parts = new[] { new { text = BuildPrompt(profile, date) } } } },
            tools = new[] { new { google_search = new { } } },
            generationConfig = new { temperature = 0, maxOutputTokens = 4096 }
        };
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://generativelanguage.googleapis.com/v1beta/models/{settings.Model}:generateContent");
        request.Headers.Add("x-goog-api-key", settings.GetApiKey());
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var response = await _client.SendAsync(request, token);
        if (!response.IsSuccessStatusCode)
            return VisaFinding.Review($"Consulta web no disponible (HTTP {(int)response.StatusCode}). Revisar Timatic; comprobar modelo, cuota y acceso a Google Search.");
        return ParseResponse(await response.Content.ReadAsStringAsync(token));
    }

    public static VisaFinding ParseResponse(string json)
    {
        try
        {
            using var parsed = JsonDocument.Parse(json);
            var candidate = parsed.RootElement.GetProperty("candidates")[0];
            var answer = string.Join("\n", candidate.GetProperty("content").GetProperty("parts").EnumerateArray()
                .Where(p => p.TryGetProperty("text", out _) && !(p.TryGetProperty("thought", out var thought) && thought.ValueKind == JsonValueKind.True))
                .Select(p => p.GetProperty("text").GetString())).Trim();
            if (!candidate.TryGetProperty("groundingMetadata", out var grounding) ||
                !grounding.TryGetProperty("groundingChunks", out var chunks) ||
                !grounding.TryGetProperty("groundingSupports", out var supports) || supports.GetArrayLength() == 0)
                return VisaFinding.Review("La IA no devolvió evidencia de búsqueda verificable. No se puede inferir un requisito.");
            var sources = new List<string>();
            foreach (var chunk in chunks.EnumerateArray())
                if (chunk.TryGetProperty("web", out var web) && web.TryGetProperty("uri", out var uri) &&
                    Uri.TryCreate(uri.GetString(), UriKind.Absolute, out var link) && link.Scheme == "https")
                    sources.Add(link.AbsoluteUri);
            if (sources.Count == 0 || answer.Length == 0)
                return VisaFinding.Review("No se recibieron fuentes web utilizables.");
            var first = answer.Split('\n')[0].Trim();
            var status = first switch
            {
                "REQUIERE_VISA" => "Posible visa requerida",
                "SIN_VISA_EN_PRINCIPIO" => "Sin visa en principio",
                _ => "Revisar"
            };
            // Grounding proves retrieval, not legal accuracy or official provenance.
            // No result is a clearance. Operator must open the sources and verify in Timatic.
            return new VisaFinding(status, answer, string.Join("\n", sources.Distinct()), DateTime.Now);
        }
        catch (Exception)
        {
            return VisaFinding.Review("Respuesta de búsqueda incompleta o inválida.");
        }
    }
}
