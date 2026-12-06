namespace AEPControl;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--ocr-self-test"))
        {
            try { return TesseractDocsReader.SmokeTest() ? 0 : 2; }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 3; }
        }
        ApplicationConfiguration.Initialize();
        var form = new BubbleMainForm();
        Application.Run(form);
        return 0;
    }
}
