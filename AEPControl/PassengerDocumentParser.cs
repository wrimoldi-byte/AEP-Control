using System.Globalization;
using System.Text.RegularExpressions;

namespace AEPControl;

public static class PassengerDocumentParser
{
    private static readonly Regex Prefix = new(
        @"^\s*(?:SSR\s+DOCS\s+)?(?<type>[IP])\s*/\s*(?<issuer>[A-Z](?:\s*[A-Z]){1,2})\s*/\s*(?<number>[A-Z0-9][A-Z0-9 ]{2,24})\s*/\s*(?<nat>[A-Z](?:\s*[A-Z]){1,2})\s*(?:/|$)",
        RegexOptions.Compiled);
    private static readonly Regex Header = new(
        @"^\s*(?<row>\d{1,4})\s+.+?\b(?<dest>[A-Z]{3})\s+[A-Z]\s*[-–]?\s*[A-Z]\s+(?:\d{1,3}\s*[A-Z]|\*|NB|\d+\b)",
        RegexOptions.Compiled);
    private static readonly Regex RowStart = new(@"^\s*(?<row>\d{1,4})\s+[A-Z]", RegexOptions.Compiled);

    public static HashSet<string> VisibleRows(string text) => Normalize(text).Split('\n')
        .Select(line => RowStart.Match(line)).Where(m => m.Success)
        .Select(m => m.Groups["row"].Value).ToHashSet(StringComparer.Ordinal);

    public static List<PassengerDocument> Parse(string ocrText)
    {
        var documents = new List<PassengerDocument>();
        var destination = "";
        var row = "";
        var lines = Normalize(ocrText).Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (RowStart.IsMatch(line))
            {
                row = RowStart.Match(line).Groups["row"].Value;
                var header = Header.Match(line);
                destination = header.Success ? header.Groups["dest"].Value : "";
                continue;
            }
            // OCR may split DOCS across lines. Join only an explicit slash continuation.
            while (i + 1 < lines.Length && !RowStart.IsMatch(lines[i + 1]) &&
                (line.TrimEnd().EndsWith('/') || lines[i + 1].TrimStart().StartsWith('/')))
            {
                line += " " + lines[++i].Trim();
            }
            var match = Prefix.Match(line);
            if (!match.Success) continue;
            var number = Compact(match.Groups["number"].Value);
            if (number.Length < 4 || number.Length > 20) continue;
            var remainder = line[match.Length..].Split('/');
            string At(int n) => n < remainder.Length ? remainder[n].Trim() : "";
            var birth = ParseDate(At(0), true);
            var expiry = ParseDate(At(2), false);
            var names = Regex.Replace(string.Join("/", remainder.Skip(4)), @"/S\d+\s*$", "");
            var sex = Compact(At(1));
            if (!Regex.IsMatch(sex, @"^[FMXU]I?$")) sex = "";
            var document = new PassengerDocument
            {
                DocumentType = match.Groups["type"].Value,
                IssuingCountry = Compact(match.Groups["issuer"].Value),
                DocumentNumber = number,
                Nationality = Compact(match.Groups["nat"].Value),
                BirthDate = birth,
                ExpirationDate = expiry,
                Sex = sex,
                Surname = CleanName(At(3)),
                GivenNames = CleanName(names.Replace('/', ' ')),
                Destination = destination,
                PassengerRow = row
            };
            if (!documents.Any(d => d.Key == document.Key && d.Destination == document.Destination))
                documents.Add(document);
        }
        return documents;
    }

    // Do not let an ambiguous or damaged date discard a readable nationality.
    // Two-digit birth years use the latest non-future century, but if a
    // plausible centenarian would have a different age category leave unknown.
    private static DateTime ParseDate(string value, bool birth)
    {
        value = Compact(value);
        if (DateTime.TryParseExact(value, "ddMMMyyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var full))
            return birth && full.Date > DateTime.Today ? DateTime.MinValue : full;
        if (!Regex.IsMatch(value, @"^\d{2}[A-Z]{3}\d{2}$")) return DateTime.MinValue;
        var year = int.Parse(value[^2..], CultureInfo.InvariantCulture);
        var today = DateTime.Today;
        var century = today.Year / 100 * 100;
        if (birth)
        {
            year += century;
            if (year > today.Year) year -= 100;
            if (today.Year - year < 18 && today.Year - (year - 100) <= 120) return DateTime.MinValue;
        }
        else
        {
            year += century;
            if (year - today.Year > 50) year -= 100;
            else if (today.Year - year > 50) year += 100;
        }
        if (!DateTime.TryParseExact(value[..5] + year.ToString("0000", CultureInfo.InvariantCulture), "ddMMMyyyy",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return DateTime.MinValue;
        return birth && date.Date > today ? DateTime.MinValue : date;
    }

    private static string Compact(string value) => Regex.Replace(value, @"\s+", "");
    private static string CleanName(string value) => Regex.Replace(value.Trim(), @"\s+", " ");
    private static string Normalize(string value) => Regex.Replace(value.ToUpperInvariant()
        .Replace('\r', '\n').Replace('—', '-').Replace('–', '-').Replace('／', '/').Replace('∕', '/'), @"[ \t]+", " ");
}
