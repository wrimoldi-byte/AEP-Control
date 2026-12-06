using System.ComponentModel;
using System.Reflection;

namespace AEPControl;

public sealed partial class BubbleMainForm : Form
{
    private readonly BindingList<FlightData> _arrivals = new();
    private readonly BindingList<FlightData> _departures = new();
    private readonly DataGridView _arrivalGrid = new FlightTableGrid();
    private readonly DataGridView _departureGrid = new FlightTableGrid();
    private readonly Label _title = new();
    private readonly Label _help = new();
    private readonly Label _status = new();
    private readonly Button _action = new();
    private readonly Button _readArrivals = new();
    private readonly Button _readDepartures = new();
    private readonly Button _readDepartureOperation = new();
    private readonly Button _export = new();
    private readonly Image? _backgroundImage;
    private int _stage;
    private FlightData? _activeFlight;
    private CancellationTokenSource? _cts;
    private BubbleForm? _bubble;

    public BubbleMainForm()
    {
        Text = $"AEP Control v{Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1280, 720);
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(18, 42, 70);
        _backgroundImage = LoadBackgroundImage();
        BackgroundImage = _backgroundImage;
        BackgroundImageLayout = ImageLayout.Stretch;

        _title.Dock = DockStyle.Top;
        _title.Height = 48;
        _title.Font = new Font("Segoe UI", 16, FontStyle.Bold);
        _title.Padding = new Padding(14, 10, 0, 0);
        _title.ForeColor = Color.White;
        _title.BackColor = Color.Transparent;

        _help.Dock = DockStyle.Top;
        _help.Height = 68;
        _help.Padding = new Padding(14, 8, 14, 0);
        _help.ForeColor = Color.White;
        _help.BackColor = Color.Transparent;

        _action.AutoSize = true;
        _action.Padding = new Padding(12, 7, 12, 7);
        _action.Click += async (_, _) => await ActAsync();

        _readArrivals.Text = "Leer llegadas";
        _readArrivals.AutoSize = true;
        _readArrivals.Padding = new Padding(12, 7, 12, 7);
        _readArrivals.Click += async (_, _) => await ScanFlightsAsync("Llegada");

        _readDepartures.Text = "Leer salidas";
        _readDepartures.AutoSize = true;
        _readDepartures.Padding = new Padding(12, 7, 12, 7);
        _readDepartures.Click += async (_, _) => await ScanFlightsAsync("Salida");

        _readDepartureOperation.Text = "INFO DE ITO";
        _readDepartureOperation.AutoSize = true;
        _readDepartureOperation.Padding = new Padding(12, 7, 12, 7);
        _readDepartureOperation.Enabled = false;
        _readDepartureOperation.Click += async (_, _) => await ReadDepartureOperationAsync();

        _export.Text = "Exportar Excel";
        _export.AutoSize = true;
        _export.Padding = new Padding(10, 7, 10, 7);
        _export.Enabled = false;
        _export.Click += (_, _) => ExportExcel();

        var reset = new Button { Text = "Reiniciar", AutoSize = true, Padding = new Padding(10, 7, 10, 7) };
        reset.Click += (_, _) => ResetFlow();

        var readDocuments = new Button { Text = "Leer documentación de PAX", AutoSize = true, Padding = new Padding(10, 7, 10, 7) };
        readDocuments.Click += async (_, _) => await ReadPassengerDocumentsAsync();

        var cdcBkup = new Button { Text = "CDC EE.UU. · BKUP", AutoSize = true, Padding = new Padding(10, 7, 10, 7) };
        cdcBkup.Click += async (_, _) => await ScanCdcBkupAsync();

        var configuration = new Button { Text = "Configuración", AutoSize = true, Padding = new Padding(10, 7, 10, 7) };
        configuration.Click += (_, _) => OpenConfiguration();

        _status.AutoSize = true;
        _status.Padding = new Padding(12, 11, 0, 0);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 96, Padding = new Padding(12, 8, 12, 4), AutoScroll = true, WrapContents = true, BackColor = Color.FromArgb(232, 243, 249) };
        bar.Controls.AddRange(new Control[] { _readArrivals, _readDepartures, _readDepartureOperation, _action, readDocuments, cdcBkup, _export, configuration, reset, _status });
        StyleToolbar(bar, reset);
        _readDepartureOperation.BackColor = Color.FromArgb(137, 37, 103);

        ConfigureFlightGrid(_arrivalGrid, _arrivals, "Origen", "Hora llegada", includeDepartureOperation: false);
        ConfigureFlightGrid(_departureGrid, _departures, "Destino", "Hora salida", includeDepartureOperation: true);

        _arrivalGrid.Enter += (_, _) => _departureGrid.ClearSelection();
        _departureGrid.Enter += (_, _) => _arrivalGrid.ClearSelection();
        _arrivalGrid.SelectionChanged += (_, _) => UpdateSelectedFlightStatus();
        _departureGrid.SelectionChanged += (_, _) => UpdateSelectedFlightStatus();
        foreach (var grid in new[] { _arrivalGrid, _departureGrid })
            FlightGridEditing.Attach(grid, flight =>
            {
                _export.Enabled = AllFlights().Any();
                _status.Text = $"{flight.Vuelo}: cambio guardado y protegido. Enter/Tab confirma; Esc cancela.";
            }, message => _status.Text = message);
        ConfigureVisionAndEditing(bar);

        var arrivalBox = new GroupBox { Text = "LLEGADAS", Dock = DockStyle.Fill, Padding = new Padding(8), BackColor = Color.FromArgb(239, 247, 251), ForeColor = Color.FromArgb(18, 57, 91), Font = new Font("Segoe UI", 9, FontStyle.Bold) };
        arrivalBox.Controls.Add(_arrivalGrid);
        var departureBox = new GroupBox { Text = "SALIDAS", Dock = DockStyle.Fill, Padding = new Padding(8), BackColor = Color.FromArgb(239, 247, 251), ForeColor = Color.FromArgb(18, 57, 91), Font = new Font("Segoe UI", 9, FontStyle.Bold) };
        departureBox.Controls.Add(_departureGrid);
        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterWidth = 6, BackColor = Color.FromArgb(35, 91, 126) };
        split.Panel1.Controls.Add(arrivalBox);
        split.Panel2.Controls.Add(departureBox);
        Shown += (_, _) => split.SplitterDistance = Math.Max(300, split.ClientSize.Width / 2);

        var hero = new CoverImagePanel { Dock = DockStyle.Top, Height = 150, HeroImage = _backgroundImage, VerticalFocus = 0.30f };
        hero.Controls.Add(_help);
        hero.Controls.Add(_title);

        Controls.AddRange(new Control[] { split, bar, hero });
        FormClosed += (_, _) =>
        {
            _cts?.Cancel();
            _visionCts?.Cancel();
            BackgroundImage = null;
            hero.HeroImage = null;
            _backgroundImage?.Dispose();
        };
        ResetFlow();
    }

    private static void ConfigureFlightGrid(DataGridView grid, object source, string airportTitle, string timeTitle, bool includeDepartureOperation)
    {
        grid.Dock = DockStyle.Fill;
        grid.AutoGenerateColumns = false;
        grid.DataSource = source;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.ReadOnly = true;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.EnableHeadersVisualStyles = false;
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(32, 91, 132);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        grid.DefaultCellStyle.BackColor = Color.White;
        grid.DefaultCellStyle.ForeColor = Color.FromArgb(24, 48, 71);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(137, 37, 103);
        grid.DefaultCellStyle.SelectionForeColor = Color.White;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(237, 246, 251);
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Vuelo", DataPropertyName = nameof(FlightData.Vuelo) });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = airportTitle, DataPropertyName = nameof(FlightData.Destino) });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = timeTitle, DataPropertyName = nameof(FlightData.Hora) });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Equipo", DataPropertyName = nameof(FlightData.Equipo) });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Booking", DataPropertyName = nameof(FlightData.Booking) });
        if (includeDepartureOperation)
        {
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Matrícula", DataPropertyName = nameof(FlightData.Matricula) });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Config.", DataPropertyName = nameof(FlightData.Configuracion) });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "SVCS", DataPropertyName = nameof(FlightData.Servicios) });
        }
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "EDITS", DataPropertyName = nameof(FlightData.Edits) });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Revisión", DataPropertyName = nameof(FlightData.Revision), FillWeight = 55 });
    }

    private bool FinishTableEditing()
    {
        if (FlightGridEditing.FinishEdit(_arrivalGrid) && FlightGridEditing.FinishEdit(_departureGrid)) return true;
        _status.Text = "Corregí el dato marcado en la tabla o presioná Esc para cancelar.";
        return false;
    }

    private IEnumerable<FlightData> AllFlights() => _arrivals.Concat(_departures);

    private void OpenConfiguration()
    {
        var wasTopMost = TopMost;
        try
        {
            TopMost = false;
            using var form = new ConfigurationForm();
            if (form.ShowDialog(this) == DialogResult.OK)
                _status.Text = "Configuración guardada. Los nuevos códigos se usarán en la próxima lectura de especiales.";
        }
        finally
        {
            TopMost = wasTopMost;
            BringToFront();
            Activate();
        }
    }

    private static void StyleToolbar(FlowLayoutPanel bar, Button reset)
    {
        foreach (var button in bar.Controls.OfType<Button>())
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = Color.FromArgb(31, 91, 132);
            button.ForeColor = Color.White;
            button.Cursor = Cursors.Hand;
            button.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        }

        reset.BackColor = Color.FromArgb(82, 102, 117);
    }

    private static Image? LoadBackgroundImage()
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("AEPControl.Assets.aep-ocean-latam.png");
        if (stream is null) return null;
        using var source = Image.FromStream(stream);
        return new Bitmap(source);
    }

    private void ResetFlow()
    {
        _arrivalGrid.CancelEdit();
        _departureGrid.CancelEdit();
        _visionCts?.Cancel();
        _visionSpecials.Clear();
        _cts?.Cancel();
        _bubble?.Close();
        _arrivals.Clear();
        _departures.Clear();
        _stage = 0;
        _activeFlight = null;
        _readArrivals.Visible = true;
        _readDepartures.Visible = true;
        _readDepartureOperation.Enabled = false;
        _action.Visible = false;
        _export.Enabled = false;
        _title.Text = "Paso 1 — Vuelos de llegada";
        _help.Text = "Marcá SOLO la grilla de Sabre: desde los encabezados No/Aerolínea/Vuelo hasta la última fila visible. La app leerá Vuelo, Origen o Destino, Hora y Booking por columnas mientras hacés scroll.";
        _help.Text += " Doble clic en una celda para corregir; Enter/Tab guarda y Esc cancela.";
        _status.Text = "Esperando lectura.";
        Show();
    }

    private async Task ActAsync()
    {
        await StartBubbleAsync();
    }

    private async Task ScanFlightsAsync(string movement)
    {
        if (!FinishTableEditing()) return;
        if (UseVision) { await CaptureWithVisionAsync("flights", movement); return; }
        Hide();
        await Task.Delay(250);
        using var selector = new SelectionForm();
        if (selector.ShowDialog() != DialogResult.OK) { _activeFlight = null; Show(); return; }

        var area = selector.SelectedArea;
        var unique = new Dictionary<string, FlightData>(StringComparer.OrdinalIgnoreCase);
        var airportVotes = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
        var finishRequested = false;
        _cts = new CancellationTokenSource();
        _bubble = new BubbleForm($"Vuelos de {movement.ToLowerInvariant()}", BubbleMode.FlightList);
        _bubble.FinishRequested += (_, _) => finishRequested = true;
        _bubble.Show();

        void MergeFlight(FlightData incoming)
        {
            incoming.Movimiento = movement;
            if (!unique.TryGetValue(incoming.Vuelo, out var existing))
            {
                unique[incoming.Vuelo] = incoming;
                existing = incoming;
            }

            if (!string.IsNullOrWhiteSpace(incoming.Destino))
            {
                if (!airportVotes.TryGetValue(incoming.Vuelo, out var votes))
                {
                    votes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    airportVotes[incoming.Vuelo] = votes;
                }
                votes[incoming.Destino] = votes.GetValueOrDefault(incoming.Destino) + 1;
                existing.Destino = votes.OrderByDescending(item => item.Value).Select(item => item.Key).First();
            }
            if (string.IsNullOrWhiteSpace(existing.Hora) && !string.IsNullOrWhiteSpace(incoming.Hora)) existing.Hora = incoming.Hora;
            if (string.IsNullOrWhiteSpace(existing.Equipo) && !string.IsNullOrWhiteSpace(incoming.Equipo)) existing.Equipo = incoming.Equipo;
            if (!existing.BookingKnown && incoming.BookingKnown)
            {
                existing.Premium = incoming.Premium;
                existing.Economy = incoming.Economy;
                existing.BookingKnown = true;
            }
        }

        async Task ProcessScreenAsync(Bitmap bmp)
        {
            foreach (var flight in await FlightColumnReader.ReadAsync(bmp, movement))
                MergeFlight(flight);
        }

        try
        {
            while (!_cts.IsCancellationRequested)
            {
                using var bmp = new Bitmap(area.Width, area.Height);
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(area.Location, Point.Empty, area.Size);

                await ProcessScreenAsync(bmp);
                _bubble.UpdateFlightCount(unique.Count);

                if (finishRequested)
                {
                    for (var i = 0; i < 3; i++)
                    {
                        await Task.Delay(250);
                        using var finalBmp = new Bitmap(area.Width, area.Height);
                        using (var g = Graphics.FromImage(finalBmp)) g.CopyFromScreen(area.Location, Point.Empty, area.Size);
                        await ProcessScreenAsync(finalBmp);
                        _bubble.UpdateFlightCount(unique.Count);
                    }
                    _cts.Cancel();
                    break;
                }

                await Task.Delay(900, _cts.Token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "AEP Control", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _bubble?.Close();
            _bubble = null;
            Show();
            Activate();
        }

        // No ocultar vuelos ya reconocidos porque una columna auxiliar (hora,
        // origen o booking) no haya quedado alineada en esa captura.
        var usableFlights = unique.Values.ToList();

        if (usableFlights.Count == 0)
        {
            _status.Text = movement.Equals("Llegada", StringComparison.OrdinalIgnoreCase)
                ? "No detecté números de vuelo en Llegadas. Marcá la grilla completa, incluyendo la columna Vuelo."
                : "No detecté vuelos. Marcá sólo la grilla, desde los encabezados hasta la última fila visible.";
            return;
        }

        var target = movement.Equals("Llegada", StringComparison.OrdinalIgnoreCase)
            ? _arrivals
            : _departures;
        foreach (var flight in usableFlights.OrderBy(x => x.Hora).ThenBy(x => x.Vuelo))
            MergeRecognizedFlight(target, flight);

        _export.Enabled = AllFlights().Any();
        _action.Visible = true;
        _action.Text = "Leer EDITS del vuelo seleccionado";

        if (movement.Equals("Llegada", StringComparison.OrdinalIgnoreCase))
        {
            _stage = 2;
            _title.Text = "Paso 2 — Vuelos de salida";
            _help.Text = "Llegadas guardadas. Abrí la grilla de salidas y presioná el botón fijo «Leer salidas».";
            _status.Text = $"Llegadas guardadas: {usableFlights.Count}. Los datos que el OCR no reconozca quedarán vacíos para revisión.";
            return;
        }

        _readDepartureOperation.Enabled = true;

        PrepareSpecialSelection();
    }

    private async Task ReadDepartureOperationAsync()
    {
        if (!FinishTableEditing()) return;
        if (UseVision) { await CaptureWithVisionAsync("ito", "Salida"); return; }
        if (_departures.Count == 0)
        {
            MessageBox.Show("Primero leé la lista de vuelos de salida.", "AEP Control", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var selectedDeparture = _departureGrid.CurrentRow?.DataBoundItem as FlightData;
        _status.Text = "Seleccioná el cuadro ITO completo: número de vuelo, matrícula, configuración y servicios.";
        Hide();
        await Task.Delay(250);

        using var selector = new SelectionForm();
        if (selector.ShowDialog() != DialogResult.OK)
        {
            Show(); Activate(); _status.Text = "Lectura de datos de salida cancelada."; return;
        }

        try
        {
            using var bitmap = new Bitmap(selector.SelectedArea.Width, selector.SelectedArea.Height);
            using (var graphics = Graphics.FromImage(bitmap))
                graphics.CopyFromScreen(selector.SelectedArea.Location, Point.Empty, selector.SelectedArea.Size);

            var data = await OcrService.ReadDepartureOperationAsync(bitmap);
            var target = FindDeparture(data.Vuelo);
            if (target is null)
                target = selectedDeparture;

            if (target is null)
            {
                MessageBox.Show(
                    "No pude relacionar la pantalla ITO con un vuelo. Seleccioná primero la salida correspondiente en la grilla y repetí la captura.",
                    "AEP Control",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            if (!data.HasOperationalData)
            {
                MessageBox.Show(
                    "El OCR detectó la pantalla ITO, pero no encontró matrícula, configuración ni servicios. Seleccioná el cuadro completo con un pequeño margen.",
                    "AEP Control",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            FlightCorrections.ApplyText(target, nameof(FlightData.Matricula), data.Matricula);
            FlightCorrections.ApplyText(target, nameof(FlightData.Configuracion), data.Configuracion);
            FlightCorrections.ApplyText(target, nameof(FlightData.Servicios), data.Servicios);

            _departureGrid.Refresh();
            _export.Enabled = true;
            _status.Text = $"{target.Vuelo}: matrícula {Display(target.Matricula)} · configuración {Display(target.Configuracion)} · SVCS {Display(target.Servicios)}.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"No pude leer los datos del vuelo de salida:\n\n{ex.Message}", "AEP Control", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            Show();
            Activate();
        }
    }

    private FlightData? FindDeparture(string flight)
    {
        if (string.IsNullOrWhiteSpace(flight)) return null;
        var digits = new string(flight.Where(char.IsDigit).ToArray());
        return _departures.FirstOrDefault(item =>
            new string(item.Vuelo.Where(char.IsDigit).ToArray()).Equals(digits, StringComparison.OrdinalIgnoreCase));
    }

    private static string Display(string value) => string.IsNullOrWhiteSpace(value) ? "sin dato" : value;

    private void PrepareSpecialSelection()
    {
        if (!AllFlights().Any())
        {
            _status.Text = "No hay vuelos para leer especiales.";
            return;
        }

        _stage = 2;
        _action.Visible = true;
        _title.Text = "Paso 3 — Especiales de llegadas y salidas";
        _help.Text = "En Salidas, usá INFO DE ITO para completar matrícula, configuración y SVCS. Para EDITS, elegí cualquier vuelo: se leerá exactamente el seleccionado, sin importar el orden.";
        _action.Text = "Leer EDITS del vuelo seleccionado";
        _status.Text = $"Listas completas: {_arrivals.Count} llegadas + {_departures.Count} salidas.";
    }

    private FlightData? GetSelectedFlight()
    {
        if (_arrivalGrid.ContainsFocus && _arrivalGrid.CurrentRow?.DataBoundItem is FlightData arrival)
            return arrival;
        if (_departureGrid.ContainsFocus && _departureGrid.CurrentRow?.DataBoundItem is FlightData departure)
            return departure;
        if (_arrivalGrid.SelectedRows.Count > 0)
            return _arrivalGrid.SelectedRows[0].DataBoundItem as FlightData;
        if (_departureGrid.SelectedRows.Count > 0)
            return _departureGrid.SelectedRows[0].DataBoundItem as FlightData;
        return null;
    }

    private void UpdateSelectedFlightStatus()
    {
        var selected = GetSelectedFlight();
        if (selected is not null)
            _status.Text = $"Seleccionado: {selected.Movimiento} {selected.Vuelo}.";
    }

    private async Task StartBubbleAsync()
    {
        if (!FinishTableEditing()) return;
        if (UseVision) { await CaptureWithVisionAsync("specials", ""); return; }
        var f = GetSelectedFlight();
        if (f is null)
        {
            MessageBox.Show("Seleccioná primero un vuelo de Llegadas o Salidas.", "AEP Control", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        _activeFlight = f;
        Hide();
        await Task.Delay(250);
        using var selector = new SelectionForm();
        if (selector.ShowDialog() != DialogResult.OK) { _activeFlight = null; Show(); return; }

        var area = selector.SelectedArea;
        var reader = new ContinuousSpecialReader();
        _cts = new CancellationTokenSource();
        _bubble = new BubbleForm(f.Vuelo);
        _bubble.FinishRequested += (_, _) => FinishFlight();
        _bubble.Show();

        try
        {
            while (!_cts.IsCancellationRequested)
            {
                using var bmp = new Bitmap(area.Width, area.Height);
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(area.Location, Point.Empty, area.Size);

                var text = await OcrService.ReadContinuousAsync(bmp);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    var c = reader.AddOcrText(text);
                    CopyCounts(f, c);
                    _arrivalGrid.Refresh();
                    _departureGrid.Refresh();
                }

                _bubble.UpdateCounts(f, reader.UniqueRows);
                await Task.Delay(900, _cts.Token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "AEP Control", MessageBoxButtons.OK, MessageBoxIcon.Error);
            FinishFlight();
        }
    }

    private static void CopyCounts(FlightData f, SpecialCounts c)
    {
        if (f.ManualFields.Contains(nameof(FlightData.Edits))) return;
        f.ManualEditsText = null;
        f.ManualEditsCountsKnown = true;
        f.WCHR = c.WCHR; f.WCHS = c.WCHS; f.WCHC = c.WCHC; f.AVIH = c.AVIH; f.INF = c.INF; f.ETO = c.ETO;
        f.UMNR = c.UMNR; f.PETC = c.PETC; f.DEAF = c.DEAF; f.BLND = c.BLND; f.MAAS = c.MAAS;
        f.STCR = c.STCR; f.MEDA = c.MEDA; f.WCLB = c.WCLB; f.WCMP = c.WCMP; f.SVAN = c.SVAN;
        f.ESAN = c.ESAN; f.INAD = c.INAD; f.DEPA = c.DEPA; f.DEPU = c.DEPU;

        f.ExtraSpecialCounts.Clear();
        foreach (var item in c.Extra)
            f.ExtraSpecialCounts[item.Key] = item.Value;
    }

    private void FinishFlight()
    {
        _cts?.Cancel();
        _bubble?.Close();
        _bubble = null;
        if (_activeFlight is not null)
            _activeFlight.EspecialesLeidos = true;
        _export.Enabled = AllFlights().Any();
        Show(); Activate();
        _stage = 2;
        _title.Text = "Especiales — elegí el próximo vuelo";
        _help.Text = "Podés seleccionar ahora cualquier otro vuelo de cualquiera de las dos listas, sin seguir un orden obligatorio.";
        _action.Visible = true;
        _action.Text = "Leer EDITS del vuelo seleccionado";
        _status.Text = _activeFlight is null ? "Lectura terminada." : $"{_activeFlight.Vuelo} terminado.";
        _activeFlight = null;
    }

    private void ExportExcel()
    {
        if (!FinishTableEditing()) return;
        if (!AllFlights().Any())
        {
            MessageBox.Show("Todavía no hay vuelos para exportar.", "AEP Control", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Guardar Excel de AEP Control",
            Filter = "Excel (*.xlsx)|*.xlsx",
            DefaultExt = "xlsx",
            AddExtension = true,
            FileName = $"AEP-Control-{DateTime.Now:yyyy-MM-dd}.xlsx"
        };

        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            ExcelExporter.Export(dialog.FileName, AllFlights().ToList());
            _status.Text = $"Excel guardado: {Path.GetFileName(dialog.FileName)}";
            MessageBox.Show("Excel generado correctamente. Los datos no disponibles quedaron vacíos.", "AEP Control", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"No pude generar el Excel:\n\n{ex.Message}", "AEP Control", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task ReadPassengerDocumentsAsync()
    {
        var mode = MessageBox.Show(this, "Abrí DOCS/OB desde el primer pasajero. Seleccioná desde el Nbr hasta el final de las líneas DOCS, incluyendo Dest y C.\n\nSí: scroll automático.\nNo: probar solamente una pantalla.\nCancelar: salir.\nEsc detiene la lectura.", "Leer DOCS · visa", MessageBoxButtons.YesNoCancel);
        if (mode == DialogResult.Cancel) return;
        bool onePage = mode == DialogResult.No;
        if (!onePage && (SystemInformation.MouseWheelScrollLines < 1 || SystemInformation.MouseWheelScrollLines > 3))
        {
            MessageBox.Show(this, "Configurá la rueda de Windows entre 1 y 3 líneas para evitar saltar pasajeros.", "Leer DOCS");
            return;
        }
        var unique = new Dictionary<string, PassengerDocument>(StringComparer.OrdinalIgnoreCase);
        var visible = new HashSet<string>();
        var recognized = new HashSet<string>();
        var warnings = new HashSet<string>();
        var diagnostics = new List<string>();
        var cursor = Cursor.Position;
        using var cancel = new CancellationTokenSource();
        var token = cancel.Token;
        TesseractDocsReader? tesseract = null;
        try { tesseract = new TesseractDocsReader(); }
        catch (Exception ex) { warnings.Add("Tesseract no disponible: " + ex.GetType().Name + ". Descomprimí toda la carpeta; se usará Windows OCR."); }
        using var tess = tesseract;
        Hide();
        try
        {
            await Task.Delay(250, token);
            using var selector = new SelectionForm();
            if (selector.ShowDialog() != DialogResult.OK) return;
            var area = selector.SelectedArea;
            Bitmap? previous = null;
            HashSet<string>? lastRows = null;
            var unchanged = 0;
            var moved = false;
            try
            {
                for (var page = 0; page < 150; page++)
                {
                    if ((GetAsyncKeyState((int)Keys.Escape) & 0x8000) != 0) throw new OperationCanceledException();
                    using var frame = previous is null
                        ? await CaptureStableAreaAsync(area, token)
                        : await ScrollAndCaptureAsync(area, -120, previous, token);
                    if (previous is not null && FramesAreSimilar(previous, frame))
                    {
                        if (++unchanged >= 2)
                        {
                            warnings.Add(moved ? "El scroll dejó de moverse: comprobar que Sabre llegó al último pasajero." :
                                "El scroll no respondió. Solo se leyó la primera pantalla; comprobar foco o continuar manualmente en otro recorte.");
                            break;
                        }
                        continue;
                    }
                    if (previous is not null) moved = true;
                    unchanged = 0;
                    string text = "";
                    int tessCount = 0, tessNarrowCount = 0, fullCount = 0, narrowCount = 0, stripCount = 0;
                    if (tess is not null)
                    {
                        try { text = await Task.Run(() => OcrService.ReadDocsTesseract(frame, tess, false), token); }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        { warnings.Add("Tesseract falló: " + ex.GetType().Name + ". Se intentará Windows OCR."); }
                    }
                    var docs = PassengerDocumentParser.Parse(text);
                    var rows = PassengerDocumentParser.VisibleRows(text);
                    tessCount = docs.Count;
                    void MergeCandidate(string alternative)
                    {
                        var altDocs = PassengerDocumentParser.Parse(alternative);
                        var altRows = PassengerDocumentParser.VisibleRows(alternative);
                        rows.UnionWith(altRows);
                        foreach (var candidate in altDocs)
                        {
                            var existing = docs.FindIndex(d => d.Key == candidate.Key);
                            if (existing < 0)
                            {
                                // A partial OCR and a complete OCR of the same anchored document
                                // must not appear twice. Never merge merely by nationality.
                                existing = docs.FindIndex(d => d.PassengerRow.Length > 0 && d.PassengerRow == candidate.PassengerRow &&
                                    d.Nationality == candidate.Nationality && d.BirthDate != DateTime.MinValue &&
                                    d.BirthDate == candidate.BirthDate && d.Sex == candidate.Sex &&
                                    (d.DocumentNumber.Length == 0 || candidate.DocumentNumber.Length == 0));
                                if (existing < 0) docs.Add(candidate);
                                else if (docs[existing].DocumentNumber.Length == 0 && candidate.DocumentNumber.Length > 0) docs[existing] = candidate;
                            }
                            else if (docs[existing].Destination.Length == 0 && candidate.Destination.Length > 0)
                                docs[existing] = candidate;
                        }
                    }
                    if (tess is not null && (docs.Count < rows.Count || docs.Count == 0 || rows.Count < 3))
                    {
                        try
                        {
                            var t = await Task.Run(() => OcrService.ReadDocsTesseract(frame, tess, true), token);
                            tessNarrowCount = PassengerDocumentParser.Parse(t).Count;
                            MergeCandidate(t);
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        { warnings.Add("Recorte Tesseract falló: " + ex.GetType().Name); }
                    }
                    if (docs.Count < rows.Count || docs.Count == 0 || docs.Any(d => d.Destination.Length == 0) || rows.Count < 3)
                    {
                        var win = await OcrService.ReadCdcRowsAsync(frame);
                        fullCount = PassengerDocumentParser.Parse(win).Count;
                        MergeCandidate(win);
                        if (text.Length == 0) text = win;
                    }
                    if (docs.Count < rows.Count || docs.Count == 0 || docs.Any(d => d.Destination.Length == 0))
                    {
                        var narrow = await OcrService.ReadDocsNarrowRowsAsync(frame);
                        narrowCount = PassengerDocumentParser.Parse(narrow).Count;
                        MergeCandidate(narrow);
                    }
                    if (docs.Count < rows.Count || docs.Count == 0)
                    {
                        var strips = await OcrService.ReadDocsLineStripsAsync(frame, token);
                        stripCount = PassengerDocumentParser.Parse(strips).Count;
                        MergeCandidate(strips);
                    }
                    diagnostics.Add($"Pantalla {page + 1}: filas={rows.Count}, Tesseract={tessCount}, Tesseract recorte={tessNarrowCount}, Windows={fullCount}, recorte={narrowCount}, líneas={stripCount}, documentos={docs.Count}, parciales={docs.Count(d => d.ReadingNote.Length > 0)}");
                    diagnostics.Add($"OCR pantalla: {text.Length} caracteres, {text.Count(c => c == '/')} barras, {text.Split('\n').Count(l => l.Count(char.IsDigit) >= 8)} líneas con números; no incluye texto ni datos personales.");
                    if (lastRows is not null && !lastRows.Overlaps(rows))
                        warnings.Add("Capturas sin filas comunes: posible salto o error OCR. Revisar continuidad.");
                    visible.UnionWith(rows);
                    if (rows.Count == 0) warnings.Add("Una pantalla no mostró números de pasajero reconocibles.");
                    foreach (var doc in docs)
                    {
                        if (doc.PassengerRow.Length > 0) recognized.Add(doc.PassengerRow);
                        var same = unique.Values.FirstOrDefault(d => d.Key != doc.Key && d.PassengerRow.Length > 0 && d.PassengerRow == doc.PassengerRow &&
                            d.Nationality == doc.Nationality && d.BirthDate != DateTime.MinValue && d.BirthDate == doc.BirthDate &&
                            d.Sex == doc.Sex && (d.DocumentNumber.Length == 0 || doc.DocumentNumber.Length == 0));
                        if (same is not null)
                        {
                            if (same.DocumentNumber.Length > 0 && doc.DocumentNumber.Length == 0) continue;
                            if (same.DocumentNumber.Length == 0 && doc.DocumentNumber.Length > 0) unique.Remove(same.Key);
                        }
                        if (!unique.TryGetValue(doc.Key, out var prior) ||
                            (prior.Destination.Length == 0 && doc.Destination.Length > 0) ||
                            (prior.Destination == doc.Destination && prior.BirthDate == DateTime.MinValue && doc.BirthDate != DateTime.MinValue))
                            unique[doc.Key] = doc;
                        else if (prior.Destination.Length > 0 && doc.Destination.Length > 0 && prior.Destination != doc.Destination)
                            warnings.Add("Hay registros con destinos OCR contradictorios: verificar la lista en Sabre.");
                    }
                    lastRows = rows;
                    previous?.Dispose();
                    previous = (Bitmap)frame.Clone();
                    if (onePage) { warnings.Add("Prueba de una pantalla: lectura parcial, no es la lista completa."); break; }
                    if (page == 0 && (docs.Count == 0 || (rows.Count >= 4 && docs.Count * 2 < rows.Count)))
                    { warnings.Add("Primera pantalla con cobertura OCR insuficiente. Se detuvo el scroll para evitar omitir pasajeros. Ajustar recorte o escala de Sabre y repetir."); break; }
                    if (page == 149) warnings.Add("Límite de 150 capturas alcanzado. Continuar desde esta pantalla.");
                }
            }
            finally { previous?.Dispose(); }
        }
        catch (OperationCanceledException) { warnings.Add("Captura detenida: resultados parciales."); }
        catch (Exception ex) { warnings.Add("Lectura interrumpida: " + ex.Message); }
        finally { Cursor.Position = cursor; Show(); Activate(); }
        if (visible.Except(recognized).Any())
            warnings.Add("Filas visibles sin DOCS legible: " + string.Join(", ", visible.Except(recognized).OrderBy(x => int.Parse(x))));
        if (unique.Count == 0) warnings.Add("No se reconocieron documentos. Revisar el recorte y seleccionar desde Nbr hasta el final de las líneas DOCS.");
        if (unique.Values.Any(d => d.Destination.Length == 0)) warnings.Add("Hay documentos sin destino leído; verificar fila en Sabre.");
        _status.Text = $"DOCS: {unique.Count} documentos únicos. Verificar cobertura contra Sabre.";
        var resultDocs = unique.Values.ToList();
        foreach (var rowNumber in visible.Except(recognized).OrderBy(x => int.Parse(x)))
            resultDocs.Add(new PassengerDocument { PassengerRow = rowNumber });
        resultDocs = resultDocs.OrderBy(d => int.TryParse(d.PassengerRow, out var number) ? number : int.MaxValue).ToList();
        var coverage = $"Filas detectadas: {visible.Count} | filas con documento: {recognized.Count} | documentos únicos: {unique.Count}";
        using var results = new PassengerDocumentsForm(resultDocs, coverage + "\r\n" + string.Join("\r\n", warnings), string.Join("\r\n", diagnostics));
        ShowForegroundDialog(results);
    }
}
