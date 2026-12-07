using System.Drawing.Imaging;
using Tesseract;

namespace AEPControl;

public sealed class TesseractDocsReader : IDisposable
{
    private readonly TesseractEngine _engine;

    public TesseractDocsReader()
    {
        var root = AppContext.BaseDirectory;
        var data = Path.Combine(root, "tessdata");
        if (!File.Exists(Path.Combine(data, "eng.traineddata")))
            throw new FileNotFoundException("No se encontró tessdata/eng.traineddata. Descomprimí el ZIP completo.");
        TesseractEnviornment.CustomSearchPath = root;
        _engine = new TesseractEngine(data, "eng", EngineMode.LstmOnly);
        _engine.SetVariable("preserve_interword_spaces", "1");
        _engine.SetVariable("user_defined_dpi", "300");
    }

    public string Read(Bitmap bitmap, PageSegMode mode = PageSegMode.SingleBlock)
    {
        using var stream = new MemoryStream();
        bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
        using var pix = Pix.LoadFromMemory(stream.ToArray());
        using var page = _engine.Process(pix, mode);
        return page.GetText() ?? "";
    }

    public sealed record Glyph(char Value, Rectangle Bounds);

    // Only local OCR. The original image and full OCR text never leave the PC.
    public List<Glyph> ReadGlyphs(Bitmap bitmap)
    {
        using var stream = new MemoryStream();
        bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
        using var pix = Pix.LoadFromMemory(stream.ToArray());
        using var page = _engine.Process(pix, PageSegMode.SingleLine);
        using var iterator = page.GetIterator();
        iterator.Begin();
        var result = new List<Glyph>();
        do
        {
            var s = iterator.GetText(PageIteratorLevel.Symbol);
            if (string.IsNullOrWhiteSpace(s)) continue;
            if (s.Length != 1 || !iterator.TryGetBoundingBox(PageIteratorLevel.Symbol, out var rect))
                return new List<Glyph>();
            var bounds = Rectangle.FromLTRB(rect.X1, rect.Y1, rect.X2, rect.Y2);
            if (bounds.Width <= 0 || bounds.Height <= 0 || !new Rectangle(0, 0, bitmap.Width, bitmap.Height).Contains(bounds))
                return new List<Glyph>();
            result.Add(new Glyph(char.ToUpperInvariant(s[0]), bounds));
        } while (iterator.Next(PageIteratorLevel.Symbol));
        return result;
    }

    public static bool SmokeTest()
    {
        using var reader = new TesseractDocsReader();
        using var bitmap = new Bitmap(2000, 180);
        using (var g = Graphics.FromImage(bitmap))
        using (var font = new Font("Arial", 30, FontStyle.Regular, GraphicsUnit.Pixel))
        {
            g.Clear(Color.White);
            g.DrawString("1 EJEMPLO ANA LIM Y-O 4A", font, Brushes.Black, 25, 15);
            g.DrawString("P/AR/TEST0001/US/01JAN1990/F/01JAN2030/EJEMPLO/ANA", font, Brushes.Black, 25, 80);
        }
        var text = reader.Read(bitmap);
        var docs = PassengerDocumentParser.Parse(text);
        return docs.Any(d => d.Nationality == "US");
    }

    public void Dispose() => _engine.Dispose();
}
