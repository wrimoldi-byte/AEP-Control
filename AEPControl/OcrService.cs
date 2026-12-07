using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace AEPControl;

public static class OcrService
{
    public static string LastDiagnosticFolder { get; private set; } = string.Empty;
    public static string LastRawText { get; private set; } = string.Empty;

    public static async Task<string> ReadAsync(Bitmap bitmap)
    {
        if (bitmap.Width < 20 || bitmap.Height < 20)
            throw new InvalidOperationException("La zona seleccionada es demasiado pequeña para leerla.");

        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "AEPControl-Diagnostico");
        Directory.CreateDirectory(folder);
        LastDiagnosticFolder = folder;

        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        var capturePath = Path.Combine(folder, $"captura-{stamp}.png");
        bitmap.Save(capturePath, ImageFormat.Png);

        var candidates = new List<(string Name, Bitmap Image, bool Dispose)>
        {
            ("original", bitmap, false),
            ("gris-2x", Enhance(bitmap, 2, 1.65f, false), true),
            ("alto-contraste-3x", Enhance(bitmap, 3, 2.05f, true), true)
        };

        var results = new List<(string Name, string Language, string Text, int Score)>();
        try
        {
            foreach (var candidate in candidates)
            {
                if (candidate.Dispose)
                    candidate.Image.Save(Path.Combine(folder, $"{candidate.Name}-{stamp}.png"), ImageFormat.Png);

                foreach (var engine in CreateEngines())
                {
                    try
                    {
                        var text = await RecognizeAsync(candidate.Image, engine.Engine);
                        results.Add((candidate.Name, engine.Language, text, Score(text)));
                    }
                    catch (Exception ex)
                    {
                        results.Add((candidate.Name, engine.Language, $"[ERROR OCR: {ex.Message}]", 0));
                    }
                }
            }
        }
        finally
        {
            foreach (var candidate in candidates.Where(c => c.Dispose))
                candidate.Image.Dispose();
        }

        var best = results.OrderByDescending(r => r.Score).FirstOrDefault();
        LastRawText = best.Text ?? string.Empty;

        var report = new List<string>
        {
            $"Fecha: {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
            $"Captura: {bitmap.Width}x{bitmap.Height}",
            $"Idiomas OCR instalados: {string.Join(", ", OcrEngine.AvailableRecognizerLanguages.Select(l => l.LanguageTag))}",
            ""
        };
        foreach (var result in results.OrderByDescending(r => r.Score))
        {
            report.Add($"=== {result.Name} | {result.Language} | puntaje {result.Score} ===");
            report.Add(result.Text);
            report.Add("");
        }
        File.WriteAllLines(Path.Combine(folder, $"ocr-{stamp}.txt"), report);

        if (string.IsNullOrWhiteSpace(LastRawText))
        {
            throw new InvalidOperationException(
                "El OCR no pudo leer ningún texto. Se guardaron la captura, las imágenes mejoradas y el informe en:\n\n" + folder);
        }

        return LastRawText;
    }

    public static async Task<DepartureOperationData> ReadDepartureOperationAsync(Bitmap bitmap)
    {
        if (bitmap.Width < 120 || bitmap.Height < 80)
            throw new InvalidOperationException("La zona seleccionada es demasiado pequeña. Marcá el cuadro ITO completo.");

        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "AEPControl-Diagnostico");
        Directory.CreateDirectory(folder);
        LastDiagnosticFolder = folder;

        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        bitmap.Save(Path.Combine(folder, $"ito-captura-{stamp}.png"), ImageFormat.Png);

        // El ITO tiene dos paneles separados por la línea vertical central.
        // No deben solaparse: si el recorte derecho toma parte del panel izquierdo,
        // "Conf. Aeronave J 8 - Y 168" puede confundirse con Pasajero 8/147.
        var splitX = Math.Clamp((int)(bitmap.Width * 0.50), 20, bitmap.Width - 20);
        var candidates = new List<(string Name, Bitmap Image, bool Dispose)>
        {
            ("ito-original", bitmap, false),
            ("ito-gris-2x", Enhance(bitmap, 2, 1.45f, false), true),
            ("ito-contraste-3x", Enhance(bitmap, 3, 1.90f, true), true),
            ("ito-datos-aeronave-3x", EnhanceCrop(bitmap, new Rectangle(0, 0, splitX, bitmap.Height), 3, 1.55f), true),
            ("ito-pasajeros-3x", EnhanceCrop(bitmap, new Rectangle(splitX, 0, bitmap.Width - splitX, bitmap.Height), 3, 1.55f), true),
            ("ito-pasajeros-4x", EnhanceCrop(bitmap, new Rectangle(splitX, 0, bitmap.Width - splitX, bitmap.Height), 4, 1.80f), true)
        };

        var engines = CreateEngines().Take(3).ToList();
        var results = new List<(string Name, string Language, string Text)>();
        try
        {
            foreach (var candidate in candidates)
            {
                if (candidate.Dispose)
                    candidate.Image.Save(Path.Combine(folder, $"{candidate.Name}-{stamp}.png"), ImageFormat.Png);

                foreach (var engine in engines)
                {
                    try
                    {
                        var text = await RecognizeAsync(candidate.Image, engine.Engine);
                        if (!string.IsNullOrWhiteSpace(text))
                            results.Add((candidate.Name, engine.Language, text));
                    }
                    catch (Exception ex)
                    {
                        results.Add((candidate.Name, engine.Language, $"[ERROR OCR: {ex.Message}]"));
                    }
                }
            }
        }
        finally
        {
            foreach (var candidate in candidates.Where(candidate => candidate.Dispose))
                candidate.Image.Dispose();
        }

        var validTexts = results
            .Select(result => result.Text)
            .Where(text => !string.IsNullOrWhiteSpace(text) && !text.StartsWith("[ERROR OCR:", StringComparison.Ordinal))
            .ToList();
        LastRawText = string.Join(Environment.NewLine, validTexts);

        if (validTexts.Count == 0)
            throw new InvalidOperationException("El OCR no pudo leer el cuadro ITO. Marcá la pantalla completa con un pequeño margen.");

        var data = DepartureOperationParser.ParseMany(validTexts);

        // Para SVCS/PAX el panel derecho es la fuente autoritativa. De esta forma,
        // una configuración J/Y del panel izquierdo nunca puede ganar por mayoría.
        var passengerTexts = results
            .Where(result => result.Name.StartsWith("ito-pasajeros-", StringComparison.Ordinal))
            .Select(result => result.Text)
            .Where(text => !string.IsNullOrWhiteSpace(text) && !text.StartsWith("[ERROR OCR:", StringComparison.Ordinal))
            .ToList();
        if (passengerTexts.Count > 0)
        {
            var passengerData = DepartureOperationParser.ParseMany(passengerTexts);
            if (!string.IsNullOrWhiteSpace(passengerData.Servicios))
                data.Servicios = passengerData.Servicios;
        }

        var report = new List<string>
        {
            $"Fecha: {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
            $"Captura ITO: {bitmap.Width}x{bitmap.Height}",
            $"Resultado: vuelo={data.Vuelo}; matrícula={data.Matricula}; configuración={data.Configuracion}; servicios={data.Servicios}",
            ""
        };
        foreach (var result in results)
        {
            report.Add($"=== {result.Name} | {result.Language} ===");
            report.Add(result.Text);
            report.Add("");
        }
        File.WriteAllLines(Path.Combine(folder, $"ito-ocr-{stamp}.txt"), report);
        return data;
    }

    public static async Task<string> ReadContinuousAsync(Bitmap bitmap)
    {
        if (bitmap.Width < 20 || bitmap.Height < 20)
            return string.Empty;

        using var enhanced = Enhance(bitmap, 2, 1.65f, false);
        var engine = CreateEngines().FirstOrDefault().Engine;
        if (engine is null)
            throw new InvalidOperationException("Windows no tiene ningún idioma OCR instalado.");

        var text = await RecognizeAsync(enhanced, engine);
        LastRawText = text;
        return text;
    }

    /// <summary>
    /// OCR local de la lista de pasajeros de Sabre. Agrupa las palabras por
    /// coordenadas de pantalla para que Nombre/Apellido y BKUP, separados por
    /// varias columnas, queden en la misma fila lógica.
    /// </summary>
    public static async Task<string> ReadCdcRowsAsync(Bitmap bitmap)
    {
        if (bitmap.Width < 20 || bitmap.Height < 20)
            return string.Empty;

        using var enhanced = Enhance(bitmap, 2, 1.65f, false);
        var engine = CreateEngines().FirstOrDefault().Engine;
        if (engine is null)
            throw new InvalidOperationException("Windows no tiene ningún idioma OCR instalado.");

        var result = await RecognizeResultAsync(enhanced, engine);
        var words = result.Lines.SelectMany(line => line.Words)
            .Select(word => new CdcOcrWord(
                word.Text, word.BoundingRect.X, word.BoundingRect.Y,
                word.BoundingRect.Width, word.BoundingRect.Height));
        var reconstructed = CdcOcrLayout.BuildRows(words);
        LastRawText = reconstructed;
        return reconstructed;
    }

    // DOCS is concentrated in the left part of Sabre. Read it enlarged,
    // without icons/edits on the right competing with the document characters.
    public static async Task<string> ReadDocsNarrowRowsAsync(Bitmap bitmap)
    {
        var engine = CreateEngines().First().Engine;
        int width = Math.Clamp((int)(bitmap.Width * 0.72), 1, bitmap.Width);
        using var crop = bitmap.Clone(new Rectangle(0, 0, width, bitmap.Height), PixelFormat.Format24bppRgb);
        int scale = Math.Max(1, Math.Min(3, (int)OcrEngine.MaxImageDimension / Math.Max(crop.Width, crop.Height)));
        using var enhanced = Enhance(crop, scale, 1.45f, false);
        var result = await RecognizeResultAsync(enhanced, engine);
        var words = result.Lines.SelectMany(line => line.Words)
            .Select(word => new CdcOcrWord(word.Text, word.BoundingRect.X, word.BoundingRect.Y,
                word.BoundingRect.Width, word.BoundingRect.Height));
        return CdcOcrLayout.BuildRows(words);
    }

    // Last resort: isolate each horizontal text band before OCR. Sabre
    // alternates a passenger header and one or more DOCS bands. Ignore solid
    // row separators and preserve top-to-bottom order. No screenshots saved.
    public static async Task<string> ReadDocsLineStripsAsync(Bitmap bitmap, CancellationToken token)
    {
        var engine = CreateEngines().First().Engine;
        int width = Math.Clamp((int)(bitmap.Width * 0.78), 1, bitmap.Width);
        var bands = new List<(int Top, int Bottom)>();
        int start = -1, last = -1;
        for (int y = 0; y < bitmap.Height; y++)
        {
            int ink = 0, samples = 0;
            for (int x = 1; x < width; x += 2)
            {
                var c = bitmap.GetPixel(x, y);
                if ((c.R * 299 + c.G * 587 + c.B * 114) / 1000 < 155) ink++;
                samples++;
            }
            bool text = ink >= 3 && ink < samples * 0.48;
            if (text)
            {
                if (start < 0) start = y;
                last = y;
            }
            else if (start >= 0 && y - last > 2)
            {
                if (last - start + 1 >= 4 && last - start + 1 <= 60) bands.Add((start, last + 1));
                start = -1;
            }
        }
        if (start >= 0 && last - start + 1 >= 4 && last - start + 1 <= 60) bands.Add((start, last + 1));
        var lines = new List<string>();
        for (int i = 0; i < bands.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var (top, bottom) = bands[i];
            top = Math.Max(i == 0 ? 0 : bands[i - 1].Bottom, top - 4);
            bottom = Math.Min(i == bands.Count - 1 ? bitmap.Height : bands[i + 1].Top, bottom + 4);
            if (bottom <= top) continue;
            using var strip = bitmap.Clone(new Rectangle(0, top, width, bottom - top), PixelFormat.Format24bppRgb);
            int scale = Math.Max(1, Math.Min(4, (int)OcrEngine.MaxImageDimension / Math.Max(strip.Width, strip.Height)));
            using var enhanced = Enhance(strip, scale, 1.5f, false);
            using var padded = new Bitmap(enhanced.Width, enhanced.Height + 24, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(padded)) { g.Clear(Color.White); g.DrawImageUnscaled(enhanced, 0, 12); }
            var result = await RecognizeResultAsync(padded, engine);
            if (!string.IsNullOrWhiteSpace(result.Text)) lines.Add(result.Text);
        }
        return string.Join("\n", lines);
    }

    // Tesseract uses a different recognizer. Preserve the full horizontal
    // layout for destination and row association; try a second left crop only
    // for recovery. The image and OCR text stay in memory on this computer.
    public static string ReadDocsTesseract(Bitmap bitmap, TesseractDocsReader reader, bool narrow)
    {
        using var crop = bitmap.Clone(new Rectangle(0, 0,
            narrow ? Math.Max(1, (int)(bitmap.Width * 0.72)) : bitmap.Width,
            bitmap.Height), PixelFormat.Format24bppRgb);
        using var enhanced = Enhance(crop, 3, 1.35f, false);
        return reader.Read(enhanced);
    }

    public static string ReadDocsTesseractFocused(Bitmap bitmap, TesseractDocsReader reader)
    {
        // The selection should contain only the left half of the Sabre table.
        // Enlarge that selection without thresholding away thin slash strokes.
        using var enhanced = Enhance(bitmap, 3, 1.15f, false);
        return reader.Read(enhanced, Tesseract.PageSegMode.SingleBlock);
    }

    // Sabre draws thin horizontal separators across the passenger table.
    // Use their physical position rather than OCR row ordering.
    public static List<Rectangle> FindDocsRowBands(Bitmap bitmap)
    {
        var boundaries = new List<(int Top, int Bottom)>();
        int x0 = Math.Max(2, bitmap.Width / 25);
        int x1 = bitmap.Width - x0;
        if (x1 - x0 < 100) return new();
        int start = -1;
        for (int y = 0; y <= bitmap.Height; y++)
        {
            int dark = 0, n = 0;
            if (y < bitmap.Height)
                for (int x = x0; x < x1; x += 3)
                {
                    var c = bitmap.GetPixel(x, y);
                    if ((c.R * 299 + c.G * 587 + c.B * 114) / 1000 < 195) dark++;
                    n++;
                }
            bool separator = n > 0 && dark >= n * 0.80;
            if (separator && start < 0) start = y;
            if (!separator && start >= 0)
            {
                boundaries.Add((start, y));
                start = -1;
            }
        }
        var bands = new List<Rectangle>();
        for (int i = 1; i < boundaries.Count; i++)
        {
            int top = boundaries[i - 1].Bottom + 1;
            int bottom = boundaries[i].Top - 1;
            int height = bottom - top;
            // Ignore header slivers and large areas without a reliable separator.
            if (height >= 22 && height <= Math.Max(100, bitmap.Height / 3))
                bands.Add(new Rectangle(0, top, bitmap.Width, height));
        }
        return bands;
    }

    private static Bitmap EnhanceDocsBand(Bitmap source, int factor = 3, bool stretch = true)
    {
        var hist = new int[256];
        int n = 0;
        for (int y = 0; y < source.Height; y += 2)
            for (int x = 0; x < source.Width; x += 2)
            {
                var c = source.GetPixel(x, y);
                hist[(c.R * 299 + c.G * 587 + c.B * 114) / 1000]++;
                n++;
            }
        int low = 0, high = 255, count = 0;
        while (low < 254 && count + hist[low] < Math.Max(1, n / 100)) count += hist[low++];
        count = 0;
        while (high > 1 && count + hist[high] < Math.Max(1, n / 100)) count += hist[high--];
        float scale = stretch && high - low >= 35 ? 255f / (high - low) : 1f;
        float offset = scale == 1f ? 0f : -low / 255f * scale;
        const int pad = 15;
        var target = new Bitmap(source.Width * factor + pad * 2, source.Height * factor + pad * 2, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(target);
        g.Clear(Color.White);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        using var attrs = new ImageAttributes();
        attrs.SetColorMatrix(new ColorMatrix(new[]
        {
            new[] { .299f * scale, .299f * scale, .299f * scale, 0f, 0f },
            new[] { .587f * scale, .587f * scale, .587f * scale, 0f, 0f },
            new[] { .114f * scale, .114f * scale, .114f * scale, 0f, 0f },
            new[] { 0f, 0f, 0f, 1f, 0f },
            new[] { offset, offset, offset, 0f, 1f }
        }));
        g.DrawImage(source, new Rectangle(pad, pad, source.Width * factor, source.Height * factor),
            0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attrs);
        return target;
    }

    public static List<Rectangle> FindDocsTextLines(Bitmap band)
    {
        // Count dark pixels in the left text area only; right-side Sabre
        // modification icons must not define where a DOCS line starts.
        var result = new List<Rectangle>();
        int left = Math.Max(3, band.Width / 100);
        int right = Math.Max(left + 1, Math.Min(band.Width - 3, band.Width / 2));
        int top = -1, last = -1;
        for (int y = 0; y < band.Height; y++)
        {
            int ink = 0;
            for (int x = left; x < right; x++)
            {
                var c = band.GetPixel(x, y);
                if ((c.R * 299 + c.G * 587 + c.B * 114) / 1000 < 165) ink++;
            }
            if (ink >= 3) { if (top < 0) top = y; last = y; }
            else if (top >= 0 && y - last > 2)
            {
                if (last - top >= 3) result.Add(new Rectangle(0, Math.Max(0, top - 3), band.Width,
                    Math.Min(band.Height, last + 4) - Math.Max(0, top - 3)));
                top = -1;
            }
        }
        if (top >= 0 && last - top >= 3) result.Add(new Rectangle(0, Math.Max(0, top - 3), band.Width,
            Math.Min(band.Height, last + 4) - Math.Max(0, top - 3)));
        return result;
    }

    public static List<string> ReadDocsTesseractBands(Bitmap bitmap, TesseractDocsReader reader, CancellationToken token, string destination)
    {
        var texts = new List<string>();
        foreach (var band in FindDocsRowBands(bitmap))
        {
            token.ThrowIfCancellationRequested();
            using var crop = bitmap.Clone(band, PixelFormat.Format24bppRgb);
            using var enhanced = EnhanceDocsBand(crop);
            var first = reader.Read(enhanced, Tesseract.PageSegMode.SingleBlock);
            if (PassengerDocumentParser.NeedsBandRetry(first, destination))
            {
                token.ThrowIfCancellationRequested();
                var lines = FindDocsTextLines(crop);
                if (lines.Count >= 2)
                {
                    using var headerCrop = crop.Clone(lines[0], PixelFormat.Format24bppRgb);
                    using var headerImage = EnhanceDocsBand(headerCrop, 4);
                    var header = reader.Read(headerImage, Tesseract.PageSegMode.SingleLine);
                    var documentLines = new List<string>();
                    foreach (var line in lines.Skip(1))
                    {
                        token.ThrowIfCancellationRequested();
                        using var docCrop = crop.Clone(line, PixelFormat.Format24bppRgb);
                        using var docImage = EnhanceDocsBand(docCrop, 4);
                        documentLines.Add(reader.Read(docImage, Tesseract.PageSegMode.SingleLine));
                    }
                    first = PassengerDocumentParser.IsolatedBandText(first, header, documentLines, destination);
                }
            }
            texts.Add(first);
        }
        return texts;
    }

    private static IEnumerable<(string Language, OcrEngine Engine)> CreateEngines()
    {
        var created = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var tag in new[] { "en-US", "es-AR", "es-ES" })
        {
            var language = OcrEngine.AvailableRecognizerLanguages
                .FirstOrDefault(l => l.LanguageTag.Equals(tag, StringComparison.OrdinalIgnoreCase));
            if (language is null || !created.Add(language.LanguageTag)) continue;
            var engine = OcrEngine.TryCreateFromLanguage(language);
            if (engine is not null) yield return (language.LanguageTag, engine);
        }

        foreach (var language in OcrEngine.AvailableRecognizerLanguages)
        {
            if (!created.Add(language.LanguageTag)) continue;
            var engine = OcrEngine.TryCreateFromLanguage(language);
            if (engine is not null) yield return (language.LanguageTag, engine);
        }

        if (created.Count == 0)
        {
            var fallback = OcrEngine.TryCreateFromUserProfileLanguages();
            if (fallback is null)
                throw new InvalidOperationException("Windows no tiene ningún idioma OCR instalado.");
            yield return ("perfil-Windows", fallback);
        }
    }

    private static async Task<string> RecognizeAsync(Bitmap bitmap, OcrEngine engine)
    {
        var result = await RecognizeResultAsync(bitmap, engine);
        return result.Text?.Trim() ?? string.Empty;
    }

    private static async Task<OcrResult> RecognizeResultAsync(Bitmap bitmap, OcrEngine engine)
    {
        using var ms = new MemoryStream();
        bitmap.Save(ms, ImageFormat.Png);
        ms.Position = 0;

        using var randomStream = new InMemoryRandomAccessStream();
        await randomStream.WriteAsync(ms.ToArray().AsBuffer());
        randomStream.Seek(0);

        var decoder = await BitmapDecoder.CreateAsync(randomStream);
        using var softwareBitmap = await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Premultiplied);
        return await engine.RecognizeAsync(softwareBitmap);
    }

    private static Bitmap Enhance(Bitmap source, int scale, float contrast, bool threshold)
    {
        var target = new Bitmap(source.Width * scale, source.Height * scale, PixelFormat.Format24bppRgb);
        target.SetResolution(144, 144);

        using (var graphics = Graphics.FromImage(target))
        {
            graphics.Clear(Color.White);
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.SmoothingMode = SmoothingMode.None;

            var offset = (1f - contrast) / 2f;
            var matrix = new ColorMatrix(new[]
            {
                new[] { 0.299f * contrast, 0.299f * contrast, 0.299f * contrast, 0f, 0f },
                new[] { 0.587f * contrast, 0.587f * contrast, 0.587f * contrast, 0f, 0f },
                new[] { 0.114f * contrast, 0.114f * contrast, 0.114f * contrast, 0f, 0f },
                new[] { 0f, 0f, 0f, 1f, 0f },
                new[] { offset, offset, offset, 0f, 1f }
            });

            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(matrix);
            graphics.DrawImage(source,
                new Rectangle(0, 0, target.Width, target.Height),
                0, 0, source.Width, source.Height,
                GraphicsUnit.Pixel,
                attributes);
        }

        if (threshold)
            ApplyThreshold(target, 185);

        return target;
    }

    private static Bitmap EnhanceCrop(Bitmap source, Rectangle area, int scale, float contrast)
    {
        using var crop = source.Clone(area, PixelFormat.Format24bppRgb);
        return Enhance(crop, scale, contrast, false);
    }

    private static void ApplyThreshold(Bitmap bitmap, byte limit)
    {
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            var pixel = bitmap.GetPixel(x, y);
            var gray = (pixel.R * 299 + pixel.G * 587 + pixel.B * 114) / 1000;
            bitmap.SetPixel(x, y, gray < limit ? Color.Black : Color.White);
        }
    }

    private static int Score(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        var lettersAndDigits = text.Count(char.IsLetterOrDigit);
        var separators = text.Count(c => c is '/' or '\\' or ':' or '*');
        var likelyFlights = System.Text.RegularExpressions.Regex.Matches(
            text,
            @"\b(?:LA\s*)?\d{3,4}\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase).Count;
        return lettersAndDigits + separators * 6 + likelyFlights * 40;
    }
}
