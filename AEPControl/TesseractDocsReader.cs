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
