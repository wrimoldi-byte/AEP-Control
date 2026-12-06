using System.Globalization;
using System.Text.RegularExpressions;

namespace AEPControl;

public static class PassengerDocumentParser
{
    private static readonly Regex DocumentRegex = new(
        @"(?<![A-Z0-9])(?<type>[IP])\s*/\s*(?<issuer>[A-Z]{2,3})\s*/\s*(?<number>[A-Z0-9]{4,20})\s*/\s*(?<nationality>[A-Z]{2,3})\s*/\s*(?<birth>\d{2}[A-Z]{3}\d{4})\s*/\s*(?<sex>[FMXU]I?)\s*/\s*(?<expiration>\d{2}[A-Z]{3}\d{4})\s*/\s*(?<surname>[^/\r\n]+?)\s*/\s*(?<names>[^\r\n]+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    // DOCS/OB: Nbr, Apellido, Nombre, Grp, Dest, C, Asiento.
    // Require the destination next to the visible booking class, not a country in DOCS.
    private static readonly Regex Header = new(
        @"^\s*(?<row>\d{1,4})\s+.+?\b(?<dest>[A-Z]{3})\s+[A-Z]\s*-\s*[A-Z]\b",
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
        foreach (var line in Normalize(ocrText).Split('\n'))
        {
            var header = Header.Match(line);
            if (RowStart.IsMatch(line))
            {
                row = RowStart.Match(line).Groups["row"].Value;
                destination = header.Success ? header.Groups["dest"].Value : "";
            }
            foreach (Match match in DocumentRegex.Matches(line))
            {
                if (!TryParseDate(match.Groups["birth"].Value, out var birthDate) ||
                    !TryParseDate(match.Groups["expiration"].Value, out var expirationDate)) continue;
                var names = Regex.Replace(match.Groups["names"].Value, @"/S\d+\s*$", "");
                var document = new PassengerDocument
                {
                    DocumentType = match.Groups["type"].Value,
                    IssuingCountry = match.Groups["issuer"].Value,
                    DocumentNumber = match.Groups["number"].Value,
                    Nationality = match.Groups["nationality"].Value,
                    BirthDate = birthDate,
                    Sex = match.Groups["sex"].Value,
                    ExpirationDate = expirationDate,
                    Surname = CleanName(match.Groups["surname"].Value),
                    GivenNames = CleanName(names.Replace('/', ' ')),
                    Destination = destination,
                    PassengerRow = row
                };
                if (!documents.Any(existing => existing.Key == document.Key && existing.Destination == document.Destination))
                    documents.Add(document);
            }
        }
        return documents;
    }

    private static bool TryParseDate(string value, out DateTime date) =>
        DateTime.TryParseExact(value, "ddMMMyyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    private static string CleanName(string value) => Regex.Replace(value.Trim(), @"\s+", " ");
    private static string Normalize(string value) => Regex.Replace(value.ToUpperInvariant()
        .Replace('\r', '\n').Replace('—', '-').Replace('–', '-'), @"[ \t]+", " ");
}
