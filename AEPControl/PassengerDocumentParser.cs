using System.Globalization;
using System.Text.RegularExpressions;

namespace AEPControl;

public static class PassengerDocumentParser
{
    // Windows OCR may return slashes as backslash/vertical bar or separate
    // the fields with spaces. Never guess the country from the document number.
    private static readonly Regex Prefix = new(
        @"(?<![A-Z0-9])(?<type>[IP1L])\s*/\s*(?<issuer>[A-Z](?:\s*[A-Z]){1,2})\s*/\s*(?<number>[A-Z0-9][A-Z0-9 ]{2,24})\s*/\s*(?<nat>[A-Z](?:\s*[A-Z]){1,2})\s*(?:/|$)",
        RegexOptions.Compiled);
    private static readonly Regex SpacedPrefix = new(
        @"(?<![A-Z0-9])(?<type>[IP1L])(?:\s*/\s*|\s+)(?<issuer>[A-Z]{2,3})(?:\s*/\s*|\s+)(?<number>[A-Z0-9]{4,20})(?:\s*/\s*|\s+)(?<nat>[A-Z]{2,3})(?:\s*/\s*|\s+)(?=\d{2}\s*[A-Z]{3}\s*\d{2,4}\b)",
        RegexOptions.Compiled);
    private static readonly Regex Header = new(
        @"^\s*(?<row>\d{1,4})\s+.+?\b(?<dest>[A-Z]{3})\s+[JYWCF]\s*[-–]?\s*[A-Z]\b",
        RegexOptions.Compiled);
    private static readonly Regex RowStart = new(@"^\s*(?<row>\d{1,4})\s+[A-Z]", RegexOptions.Compiled);
    private static readonly Regex SpacedTail = new(
        @"^(?<birth>\d{2}\s*[A-Z]{3}\s*\d{2,4})(?:\s*/\s*|\s+)(?<sex>[FMXU]I?)(?:\s*/\s*|\s+)(?<expiry>\d{2}\s*[A-Z]{3}\s*\d{2,4})(?:\s*/\s*|\s+)?(?<names>.*)$", RegexOptions.Compiled);

    // Anchor a partial DOCS to the country immediately before an identifiable
    // birth date. This does not depend on all initial slashes surviving OCR.
    private static readonly Regex PartialCountryDate = new(
        @"(?<=[0-9/\s])(?<nat>[A-Z]{2,3})\s*[/ ]*\s*(?<birth>\d{2}\s*(?:JAN|FEB|MAR|APR|MAY|JUN|JUL|AUG|SEP|OCT|NOV|DEC)\s*\d{2,4})(?=$|[\s/]|[FMXU])",
        RegexOptions.Compiled);
    private static readonly Regex PartialStart = new(@"^\s*(?:SSR\s+DOCS\s+)?(?<type>[IP1L])", RegexOptions.Compiled);
    private static readonly HashSet<string> CountryCodes = CultureInfo.GetCultures(CultureTypes.SpecificCultures)
        .Select(c => { try { return new RegionInfo(c.Name); } catch (ArgumentException) { return null; } })
        .Where(r => r is not null).SelectMany(r => new[] { r!.TwoLetterISORegionName, r.ThreeLetterISORegionName })
        .Concat(new[] { "XK", "XKX" }).ToHashSet(StringComparer.OrdinalIgnoreCase);
    private static bool IsCountry(string code) => CountryCodes.Contains(code);

    private static PassengerDocument? RecoverPartial(string line, string row, string destination)
    {
        var start = PartialStart.Match(line);
        if (!start.Success) return null;
        var candidates = PartialCountryDate.Matches(line).Cast<Match>()
            .Where(m => IsCountry(m.Groups["nat"].Value) &&
                line[..m.Index].Count(char.IsDigit) >= 4).ToList();
        if (candidates.Count != 1) return null;
        var m = candidates[0];
        var before = line[..m.Index].TrimEnd('/', ' ');
        var prefix = Regex.Match(before, @"^\s*(?:SSR\s+DOCS\s+)?(?<type>[IP1L])\s*[/ ]*\s*(?<issuer>[A-Z]{2,3})\s*[/ ]+\s*(?<number>[A-Z0-9 ]{4,20})$");
        // Recover the issuer/type only when independently legible.
        string issuer = "", type = "";
        if (prefix.Success && IsCountry(prefix.Groups["issuer"].Value))
        {
            issuer = prefix.Groups["issuer"].Value;
            if (prefix.Groups["type"].Value is "P" or "I") type = prefix.Groups["type"].Value;
        }
        var tail = line[m.Index..];
        var rest = tail[(m.Length)..].TrimStart(' ', '/');
        var parts = rest.Split('/');
        var sex = parts.Length > 0 && Regex.IsMatch(Compact(parts[0]), @"^[FMXU]I?$") ? Compact(parts[0]) : "";
        var expiry = parts.Length > 1 ? ParseDate(parts[1], false) : DateTime.MinValue;
        var surname = parts.Length > 2 ? CleanName(parts[2]) : "";
        var names = parts.Length > 3 ? CleanName(Regex.Replace(string.Join(" ", parts.Skip(3)), @"\s+S\d+\s*$", "")) : "";
        return new PassengerDocument
        {
            PassengerRow = row, Destination = destination, Nationality = m.Groups["nat"].Value,
            IssuingCountry = issuer, DocumentType = type,
            BirthDate = ParseDate(m.Groups["birth"].Value, true), ExpirationDate = expiry,
            Sex = sex, Surname = surname, GivenNames = names,
            ReadingNote = "Nacionalidad recuperada de DOCS parcial. Verificar país, documento, nombre y fechas en Sabre."
        };
    }

    private static Match FindPrefix(string line)
    {
        var m = Prefix.Match(line);
        return m.Success ? m : SpacedPrefix.Match(line);
    }

    public static HashSet<string> VisibleRows(string text) => Normalize(text).Split('\n')
        .Where(line => !FindPrefix(line).Success && RecoverPartial(line, "", "") is null)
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
            var match = FindPrefix(line);
            if (!match.Success && RecoverPartial(line, row, destination) is null && RowStart.IsMatch(line))
            {
                row = RowStart.Match(line).Groups["row"].Value;
                var header = Header.Match(line);
                destination = header.Success ? header.Groups["dest"].Value : "";
                continue;
            }
            while (i + 1 < lines.Length && !RowStart.IsMatch(lines[i + 1]) &&
                (line.TrimEnd().EndsWith('/') || lines[i + 1].TrimStart().StartsWith('/')))
                line += " " + lines[++i].Trim();
            match = FindPrefix(line);
            if (!match.Success)
            {
                var partial = RecoverPartial(line, row, destination);
                if (partial is not null && !documents.Any(d => d.Key == partial.Key && d.Destination == partial.Destination))
                    documents.Add(partial);
                continue;
            }
            var number = Compact(match.Groups["number"].Value);
            if (number.Length < 4 || number.Length > 20) continue;
            var tail = line[(match.Index + match.Length)..].Trim();
            var remainder = tail.Split('/');
            string At(int n) => n < remainder.Length ? remainder[n].Trim() : "";
            var birth = ParseDate(At(0), true);
            var expiry = ParseDate(At(2), false);
            var names = Regex.Replace(string.Join("/", remainder.Skip(4)), @"/S\d+\s*$", "");
            var surname = At(3);
            var sex = Compact(At(1));
            if (birth == DateTime.MinValue || expiry == DateTime.MinValue)
            {
                var spaced = SpacedTail.Match(tail);
                if (spaced.Success)
                {
                    birth = ParseDate(spaced.Groups["birth"].Value, true);
                    expiry = ParseDate(spaced.Groups["expiry"].Value, false);
                    sex = spaced.Groups["sex"].Value;
                    var nameParts = spaced.Groups["names"].Value.Split('/');
                    surname = nameParts.Length > 1 ? nameParts[0] : "";
                    names = nameParts.Length > 1 ? string.Join(" ", nameParts.Skip(1)) : spaced.Groups["names"].Value;
                }
            }
            if (!Regex.IsMatch(sex, @"^[FMXU]I?$")) sex = "";
            var type = match.Groups["type"].Value;
            var document = new PassengerDocument
            {
                // 1/L may represent I but we cannot safely infer the actual document type.
                DocumentType = type is "I" or "P" ? type : "",
                IssuingCountry = Compact(match.Groups["issuer"].Value),
                DocumentNumber = number,
                Nationality = IsCountry(Compact(match.Groups["nat"].Value)) ? Compact(match.Groups["nat"].Value) : "",
                BirthDate = birth,
                ExpirationDate = expiry,
                Sex = sex,
                Surname = CleanName(surname),
                GivenNames = CleanName(names.Replace('/', ' ')),
                Destination = destination,
                PassengerRow = row
            };
            if (!documents.Any(d => d.Key == document.Key && d.Destination == document.Destination))
                documents.Add(document);
        }
        return documents;
    }

    // Operational mode: only explicit, structurally complete DOCS. A
    // header may anchor a document only when the leading surname agrees.
    private static readonly Regex StrictDoc = new(
        @"^\s*(?:SSR\s+DOCS\s+)?(?<type>[IP])\s*/\s*(?<issuer>[A-Z]{2,3})\s*/\s*(?<number>[A-Z0-9]{4,20})\s*/\s*(?<nat>[A-Z]{2,3})\s*/\s*(?<birth>\d{2}(?:JAN|FEB|MAR|APR|MAY|JUN|JUL|AUG|SEP|OCT|NOV|DEC)\d{2,4})\s*/\s*(?<sex>[FMXU]I?)\s*/\s*(?<expiry>\d{2}(?:JAN|FEB|MAR|APR|MAY|JUN|JUL|AUG|SEP|OCT|NOV|DEC)\d{2,4})\s*/\s*(?<surname>[A-Z][A-Z '\-]+)\s*/\s*(?<names>[A-Z][A-Z /'\-]*)(?:/S\d+)?\s*$",
        RegexOptions.Compiled);
    private static readonly Regex StrictHeader = new(
        @"^\s*(?<row>[1-9]\d{0,2})\s+(?<surname>[A-Z][A-Z'\-]{1,})\s+(?<body>.*?)\b(?<dest>[A-Z]{3})\s+[JYWCF]\s*[-–]?\s*[A-Z]\b",
        RegexOptions.Compiled);
    private static readonly Regex AnyHeader = new(@"^\s*[1-9]\d{0,3}\s+[A-Z]", RegexOptions.Compiled);

    public sealed record StrictPage(List<PassengerDocument> Documents, HashSet<string> Rows, int Rejected, int Unanchored);

    public static StrictPage ParseStrictPage(string text)
    {
        var docs = new List<PassengerDocument>();
        var rows = new HashSet<string>(StringComparer.Ordinal);
        string row = "", dest = "", surname = "";
        int rejected = 0, unanchored = 0;
        foreach (var line in Normalize(text).Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var header = StrictHeader.Match(line);
            if (header.Success)
            {
                row = header.Groups["row"].Value;
                dest = header.Groups["dest"].Value;
                surname = header.Groups["surname"].Value;
                rows.Add(row);
                continue;
            }
            if (AnyHeader.IsMatch(line))
            {
                row = dest = surname = "";
                continue;
            }
            // Do not normalize a lost slash into an invented field boundary.
            var m = StrictDoc.Match(line);
            if (!m.Success)
            {
                if (PartialStart.IsMatch(line) && line.Count(c => c == '/') >= 3)
                    { rejected++; row = dest = surname = ""; }
                continue;
            }
            var issuer = m.Groups["issuer"].Value;
            var nat = m.Groups["nat"].Value;
            var number = m.Groups["number"].Value;
            if (!IsCountry(issuer) || !IsCountry(nat) || !number.Any(char.IsDigit))
                { rejected++; row = dest = surname = ""; continue; }
            var birth = ParseDate(m.Groups["birth"].Value, true);
            var expiry = ParseDate(m.Groups["expiry"].Value, false);
            var docSurname = CleanName(m.Groups["surname"].Value);
            var docNames = CleanName(m.Groups["names"].Value.Replace('/', ' '));
            var sex = m.Groups["sex"].Value;
            // A different surname must never inherit the previous row or destination.
            // Infants with a different surname remain visible but unassociated.
            var attached = row.Length > 0 && docSurname.Split(' ')[0] == surname;
            if (!attached) unanchored++;
            var note = attached && birth != DateTime.MinValue && expiry != DateTime.MinValue
                ? "" : "Verificar asociación de pasajero, destino y fechas en Sabre.";
            docs.Add(new PassengerDocument
            {
                PassengerRow = attached ? row : "",
                Destination = attached ? dest : "",
                Nationality = nat, IssuingCountry = issuer, DocumentNumber = number,
                DocumentType = m.Groups["type"].Value, BirthDate = birth, ExpirationDate = expiry,
                Sex = sex, Surname = docSurname, GivenNames = docNames, ReadingNote = note
            });
            if (!attached) row = dest = surname = "";
        }
        return new StrictPage(docs, rows, rejected, unanchored);
    }

    private static readonly Regex FocusedHeader = new(
        @"^\s*(?<row>[1-9]\d{0,2})\s+(?<surname>[A-Z][A-Z'\-]{1,})(?:\s+|$)", RegexOptions.Compiled);
    private static readonly Regex FocusedDocument = new(
        @"^\s*(?<type>[IPVL1])(?<typeSep>\s*/\s*|\s*)(?<issuer>[A-Z]{2,3})\s*/\s*(?<number>[A-Z0-9 ]{4,24})\s*/\s*(?<nat>[A-Z]{2,3})\s*/\s*(?<birth>\d{2}\s*(?:JAN|FEB|MAR|APR|MAY|JUN|JUL|AUG|SEP|OCT|NOV|DEC)\s*\d{2,4})\s*/\s*(?<sex>[FMXU]I?)\s*/\s*(?<expiry>[^/]+)(?:/(?<surname>[^/]+))?(?:/(?<names>.*))?$", RegexOptions.Compiled);

    // A line physically isolated within one passenger block may contain a
    // readable nationality even when later dates or the first separator fail.
    private static readonly Regex IsolatedPrefix = new(
        @"^\s*(?<type>[IPVL1]{1,3})(?<sep>\s*/\s*|\s*)(?<issuer>[A-Z0-9]{2,3})\s*/\s*(?<number>[A-Z0-9 ]{4,24})\s*/\s*(?<nat>[A-Z]{2,3})\s*/\s*(?<tail>.*)$",
        RegexOptions.Compiled);
    private static readonly Regex IsolatedTail = new(
        @"^(?<birth>\d{2}\s*(?:JAN|FEB|MAR|APR|MAY|JUN|JUL|AUG|SEP|OCT|NOV|DEC)\s*\d{2,4})\s*/\s*(?<sex>[FMXU]I?)\s*/?\s*(?<expiry>\d{2}\s*(?:JAN|FEB|MAR|APR|MAY|JUN|JUL|AUG|SEP|OCT|NOV|DEC)\s*\d{2,4})(?:/(?<surname>[^/]+))?(?:/(?<names>.*))?$",
        RegexOptions.Compiled);

    private static PassengerDocument? ParseIsolatedLine(string line, string row, string headerSurname, string headerDestination, string flightDestination)
    {
        var m = IsolatedPrefix.Match(line);
        if (!m.Success || row.Length == 0) return null;
        var number = Compact(m.Groups["number"].Value);
        var nat = m.Groups["nat"].Value;
        if (!IsCountry(nat) || number.Length < 4 || number.Length > 20 || !number.Any(char.IsDigit)) return null;
        var issuer = m.Groups["issuer"].Value;
        var type = m.Groups["type"].Value;
        var tail = IsolatedTail.Match(m.Groups["tail"].Value);
        var surname = tail.Success ? CleanName(tail.Groups["surname"].Value) : "";
        var names = tail.Success ? CleanName(tail.Groups["names"].Value.Replace('/', ' ')) : "";
        // The physical block anchors this candidate to the row, but an
        // inconsistent surname must not be assigned to that row.
        if (surname.Length > 0 && !surname.StartsWith(headerSurname, StringComparison.Ordinal)) return null;
        var destConflict = headerDestination.Length > 0 && headerDestination != flightDestination;
        return new PassengerDocument
        {
            PassengerRow = row, Destination = destConflict ? "" : flightDestination,
            Nationality = nat, IssuingCountry = IsCountry(issuer) ? issuer : "",
            DocumentNumber = number, DocumentType = (type is "I" or "P") && m.Groups["sep"].Value.Contains('/') ? type : "",
            BirthDate = tail.Success ? ParseDate(tail.Groups["birth"].Value, true) : DateTime.MinValue,
            ExpirationDate = tail.Success ? ParseDate(tail.Groups["expiry"].Value, false) : DateTime.MinValue,
            Sex = tail.Success ? tail.Groups["sex"].Value : "", Surname = headerSurname, GivenNames = names,
            ReadingNote = "Nacionalidad candidata de línea DOCS aislada. Verificar manualmente fila, nacionalidad, emisor, tipo y fechas."
        };
    }

    public static string IsolatedBandText(string original, string header, IEnumerable<string> lines, string destination)
    {
        var headers = Normalize(original).Split('\n').Where(l => FocusedHeader.IsMatch(l) && !l.Contains('/')).ToList();
        if (headers.Count == 1) header = headers[0];
        var isolated = header.Trim() + "\n" + string.Join("\n", lines.Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => "@DOCS@ " + Regex.Replace(l.Trim(), @"\s*\r?\n\s*", " ")));
        var first = ParseFocusedPage(original, destination);
        var second = ParseFocusedPage(isolated, destination);
        if (second.Rows.Count != 1 || second.Documents.Count == 0) return original;
        if (first.Rows.Count > 0 && !first.Rows.SetEquals(second.Rows)) return original;
        if (first.Documents.Count == 0) return isolated;
        // Do not merge contradictory reads or replace an established document
        // with another number, nationality or row.
        if (first.Documents.Count != second.Documents.Count) return original;
        foreach (var d in first.Documents)
        {
            var other = second.Documents.FirstOrDefault(o => o.PassengerRow == d.PassengerRow &&
                o.DocumentNumber == d.DocumentNumber && o.Nationality == d.Nationality);
            if (other is null || (d.IssuingCountry.Length > 0 && other.IssuingCountry.Length > 0 && d.IssuingCountry != other.IssuingCountry) ||
                (d.DocumentType.Length > 0 && other.DocumentType.Length > 0 && d.DocumentType != other.DocumentType) ||
                d.Destination != other.Destination) return original;
        }
        return BandQuality(second) > BandQuality(first) ? isolated : original;
    }

    // The confirmed flight destination is the segment only, not an onward itinerary.
    // A missing/garbled passenger name is not grounds to invent a row association.
    public static StrictPage ParseFocusedPage(string text, string flightDestination)
    {
        var rows = new HashSet<string>(StringComparer.Ordinal);
        var docs = new List<PassengerDocument>();
        string row = "", headerSurname = "", headerDestination = "";
        int rejected = 0, unanchored = 0;
        foreach (var line in Normalize(text).Split('\n'))
        {
            if (line.StartsWith("@DOCS@ ", StringComparison.Ordinal))
            {
                var recovered = ParseIsolatedLine(line[7..], row, headerSurname, headerDestination, flightDestination);
                if (recovered is not null) docs.Add(recovered);
                else rejected++;
                continue;
            }
            var m = FocusedDocument.Match(line);
            if (m.Success)
            {
                var issuer = m.Groups["issuer"].Value;
                var nat = m.Groups["nat"].Value;
                var number = Compact(m.Groups["number"].Value);
                if (!IsCountry(issuer) || !IsCountry(nat) || !number.Any(char.IsDigit) || number.Length > 20)
                { rejected++; row = headerSurname = headerDestination = ""; continue; }
                var birth = ParseDate(m.Groups["birth"].Value, true);
                var expiry = ParseDate(m.Groups["expiry"].Value, false);
                var surname = CleanName(m.Groups["surname"].Value);
                var names = CleanName(Regex.Replace(m.Groups["names"].Value, @"/+\s*S\s*\d+\s*$", "").Replace('/', ' '));
                var type = m.Groups["type"].Value;
                var typeCertain = type is "I" or "P" && m.Groups["typeSep"].Value.Contains('/');
                var attached = row.Length > 0 && surname.Split(' ')[0] == headerSurname;
                var destConflict = headerDestination.Length > 0 && headerDestination != flightDestination;
                if (!attached) unanchored++;
                var note = attached && !destConflict && typeCertain && birth != DateTime.MinValue && expiry != DateTime.MinValue &&
                    Regex.IsMatch(surname, @"^[A-Z][A-Z '\-]+$") && Regex.IsMatch(names, @"^[A-Z][A-Z '\-]*$")
                    ? "" : "Lectura parcial o asociación dudosa. Verificar fila, nacionalidad y documento en Sabre antes de consultar.";
                docs.Add(new PassengerDocument
                {
                    PassengerRow = attached ? row : "", Destination = attached && !destConflict ? flightDestination : "",
                    Nationality = nat, IssuingCountry = issuer, DocumentNumber = number,
                    DocumentType = typeCertain ? type : "", BirthDate = birth, ExpirationDate = expiry,
                    Sex = m.Groups["sex"].Value, Surname = surname, GivenNames = names, ReadingNote = note
                });
                if (!attached) row = headerSurname = headerDestination = "";
                continue;
            }
            var header = FocusedHeader.Match(line);
            if (header.Success && !line.Contains('/'))
            {
                row = header.Groups["row"].Value;
                headerSurname = header.Groups["surname"].Value;
                var full = StrictHeader.Match(line);
                headerDestination = full.Success ? full.Groups["dest"].Value : "";
                rows.Add(row);
                continue;
            }
            if (AnyHeader.IsMatch(line) || (line.Count(c => c == '/') >= 3))
            {
                if (line.Count(c => c == '/') >= 3) rejected++;
                row = headerSurname = headerDestination = "";
            }
        }
        return new StrictPage(docs, rows, rejected, unanchored);
    }

    private static PassengerDocument Unassociate(PassengerDocument d, string note) => new()
    {
        DocumentType = d.DocumentType, IssuingCountry = d.IssuingCountry, DocumentNumber = d.DocumentNumber,
        Nationality = d.Nationality, BirthDate = d.BirthDate, ExpirationDate = d.ExpirationDate,
        Sex = d.Sex, Surname = d.Surname, GivenNames = d.GivenNames, ReadingNote = note
    };

    // Independent blocks cannot inherit the previous block's row or surname.
    // Two physical blocks claiming the same row are ambiguous, not two verified passengers.
    public static StrictPage ParseFocusedBands(IEnumerable<string> bands, string destination)
    {
        var pages = bands.Select(b => ParseFocusedPage(b, destination)).ToList();
        var duplicateRows = pages.SelectMany(p => p.Rows).GroupBy(r => r)
            .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        var rows = new HashSet<string>();
        var docs = new List<PassengerDocument>();
        int rejected = 0, unanchored = 0;
        int last = 0;
        foreach (var p in pages)
        {
            rows.UnionWith(p.Rows);
            rejected += p.Rejected;
            var row = p.Rows.Count == 1 ? p.Rows.First() : "";
            var valid = int.TryParse(row, out int number) && number > last && !duplicateRows.Contains(row);
            if (valid) last = number;
            foreach (var d in p.Documents)
            {
                if (!valid || d.PassengerRow != row)
                {
                    unanchored++;
                    docs.Add(Unassociate(d, "Bloque o fila OCR ambiguos. Verificar manualmente; no se asignó destino."));
                }
                else docs.Add(d);
            }
        }
        return new StrictPage(docs, rows, rejected, unanchored);
    }

    // OCR retry may improve a physical block, but must not add alternative
    // versions of the same passenger or silently erase a destination conflict.
    public static bool NeedsBandRetry(string text, string destination)
    {
        var p = ParseFocusedPage(text, destination);
        return p.Rows.Count != 1 || p.Documents.Count == 0 ||
            p.Documents.Any(d => d.DocumentType.Length == 0 || d.ReadingNote.Length > 0);
    }

    private static string BandEvidence(PassengerDocument d) =>
        $"{d.PassengerRow}|{d.IssuingCountry}|{d.DocumentNumber}|{d.Nationality}|{d.BirthDate:yyyyMMdd}|{d.Sex}";

    private static int BandQuality(StrictPage page) => page.Documents.Sum(d =>
        (d.PassengerRow.Length > 0 ? 8 : 0) + (d.DocumentType.Length > 0 ? 4 : 0) +
        (d.ReadingNote.Length == 0 ? 4 : 0) + (d.ExpirationDate != DateTime.MinValue ? 1 : 0));

    public static string SelectBandRetry(string original, string retryA, string retryB, string destination)
    {
        var first = ParseFocusedPage(original, destination);
        var a = ParseFocusedPage(retryA, destination);
        var b = ParseFocusedPage(retryB, destination);
        bool SameEvidence(StrictPage x, StrictPage y) =>
            x.Rows.Count == 1 && y.Rows.SetEquals(x.Rows) &&
            x.Documents.Count > 0 && x.Documents.Count == y.Documents.Count &&
            x.Documents.Select(BandEvidence).OrderBy(k => k).SequenceEqual(y.Documents.Select(BandEvidence).OrderBy(k => k));
        bool Compatible(StrictPage x, StrictPage y)
        {
            if (!SameEvidence(x, y)) return false;
            foreach (var d in x.Documents)
            {
                var other = y.Documents.FirstOrDefault(o => BandEvidence(o) == BandEvidence(d));
                if (other is null) return false;
                if (d.DocumentType.Length > 0 && other.DocumentType.Length > 0 && d.DocumentType != other.DocumentType) return false;
                if (d.Destination != other.Destination || d.Surname != other.Surname) return false;
                if (d.ExpirationDate != DateTime.MinValue && other.ExpirationDate != DateTime.MinValue &&
                    d.ExpirationDate != other.ExpirationDate) return false;
            }
            return true;
        }

        // If the first read contains a document, the retries may replace it
        // only when all three agree on its identity, row and nationality.
        if (first.Documents.Count > 0)
        {
            if (!Compatible(first, a) || !Compatible(first, b) || !Compatible(a, b)) return original;
            // A new type needs agreement between the two retries.
            if (!a.Documents.Select(d => BandEvidence(d) + "|" + d.DocumentType).OrderBy(k => k)
                .SequenceEqual(b.Documents.Select(d => BandEvidence(d) + "|" + d.DocumentType).OrderBy(k => k))) return original;
            var qa = BandQuality(a);
            var qb = BandQuality(b);
            return Math.Max(qa, qb) > BandQuality(first) ? (qa >= qb ? retryA : retryB) : original;
        }
        // Recover a previously missed block only if both retries agree,
        // including the actual document type. Do not invent a row.
        if (first.Rows.Count != 1 || !a.Rows.SetEquals(first.Rows) || !Compatible(a, b) ||
            a.Documents.Any(d => d.PassengerRow.Length == 0) ||
            !a.Documents.Select(d => BandEvidence(d) + "|" + d.DocumentType).OrderBy(k => k)
                .SequenceEqual(b.Documents.Select(d => BandEvidence(d) + "|" + d.DocumentType).OrderBy(k => k))) return original;
        return BandQuality(a) >= BandQuality(b) ? retryA : retryB;
    }

    public static string StrictIdentity(PassengerDocument d) =>
        $"{d.DocumentType}|{d.IssuingCountry}|{d.DocumentNumber}".ToUpperInvariant();

    // Repeated frames are not additional passengers. Conflicting OCR for
    // the same document is retained once, but is quarantined from visa queries.
    public static void AccumulateStrict(Dictionary<string, PassengerDocument> result, PassengerDocument doc, HashSet<string> conflicts)
    {
        var key = StrictIdentity(doc);
        if (!result.TryGetValue(key, out var old)) { result[key] = doc; return; }
        if (conflicts.Contains(key)) return;
        bool disagreement = old.Nationality != doc.Nationality ||
            old.Surname != doc.Surname || old.GivenNames != doc.GivenNames ||
            (old.BirthDate != DateTime.MinValue && doc.BirthDate != DateTime.MinValue && old.BirthDate != doc.BirthDate) ||
            (old.ExpirationDate != DateTime.MinValue && doc.ExpirationDate != DateTime.MinValue && old.ExpirationDate != doc.ExpirationDate) ||
            (old.PassengerRow.Length > 0 && doc.PassengerRow.Length > 0 && old.PassengerRow != doc.PassengerRow) ||
            (old.Destination.Length > 0 && doc.Destination.Length > 0 && old.Destination != doc.Destination);
        if (disagreement)
        {
            conflicts.Add(key);
            result[key] = new PassengerDocument { DocumentType = old.DocumentType, IssuingCountry = old.IssuingCountry,
                DocumentNumber = old.DocumentNumber, ReadingNote = "Lecturas contradictorias del mismo documento. Verificar manualmente en Sabre." };
        }
        else if (old.ReadingNote.Length > 0 && doc.ReadingNote.Length == 0) result[key] = doc;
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
        .Replace('\r', '\n').Replace('—', '-').Replace('–', '-').Replace('／', '/').Replace('∕', '/').Replace('\\', '/').Replace('|', '/'), @"[ \t]+", " ");
}
