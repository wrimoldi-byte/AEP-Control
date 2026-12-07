namespace AEPControl;

public sealed class PassengerDocumentsForm : Form
{
    private readonly IReadOnlyList<PassengerDocument> _documents;
    private readonly DataGridView _grid = new();
    private readonly Label _progress = new() { AutoSize = true, Padding = new Padding(5, 10, 5, 0) };
    private readonly DateTimePicker _date = new() { Format = DateTimePickerFormat.Short, Width = 115 };
    private readonly CheckBox _onlyAlerts = new() { Text = "Ocultar sin visa en principio", AutoSize = true, Padding = new Padding(5, 10, 5, 0) };
    private readonly Dictionary<(VisaProfile, DateTime), VisaFinding> _cache = new();
    private readonly List<DocReview> _reviews = new();
    private readonly Button _query = new() { Text = "Consultar visa (Gemini + Google)", AutoSize = true };
    private CancellationTokenSource? _cancel;
    private sealed class DocReview
    {
        public PassengerDocument Document { get; set; }
        public VisaFinding Finding { get; set; } = VisaFinding.Review("Pendiente de consulta y validación.");
        public bool Reviewed { get; set; }
        public DocReview(PassengerDocument document) => Document = document;
    }

    public PassengerDocumentsForm(IReadOnlyList<PassengerDocument> documents, string captureWarnings = "", string diagnostic = "")
    {
        _documents = documents.Where(d => d.DocumentNumber.Length > 0 && d.ReadingNote.Length == 0 && d.PassengerRow.Length > 0).ToList();
        _reviews.AddRange(documents.Select(d => new DocReview(d)));
        Text = $"Leer DOCS · Control visa — {_documents.Count} completos / {documents.Count(d => d.HasRecognizedDocument)} reconocidos / {documents.Count} registros";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1350, 680);
        MinimumSize = new Size(950, 450);
        TopMost = true;
        var notice = new TextBox { Dock = DockStyle.Top, Height = 100, Multiline = true, ReadOnly = true,
            ScrollBars = ScrollBars.Vertical, Text = "FILTRO PREVENTIVO: no autoriza embarque. Validá Timatic y el itinerario completo, residencia y excepciones. " +
            "Dest es el tramo indicado o leído; no prueba de itinerario completo. Confirmá fecha y cobertura con Sabre. " +
            "No se envían imágenes, nombres, números ni fechas de nacimiento a Gemini.\r\n" + captureWarnings };
        var export = new Button { Text = "Exportar documentación Excel", AutoSize = true };
        export.Click += (_, _) => ExportToExcel();
        _query.Click += async (_, _) => await QueryAsync();
        var diag = new Button { Text = "Copiar diagnóstico OCR (sin datos personales)", AutoSize = true };
        diag.Click += (_, _) => { if (!string.IsNullOrWhiteSpace(diagnostic)) { Clipboard.SetText(diagnostic); MessageBox.Show(this, "Diagnóstico numérico copiado. No incluye documentos, nombres ni capturas."); } };
        var correct = new Button { Text = "Verificar / corregir DOCS", AutoSize = true };
        correct.Click += (_, _) => CorrectSelected();
        var stop = new Button { Text = "Detener consulta", AutoSize = true };
        stop.Click += (_, _) => _cancel?.Cancel();
        _onlyAlerts.CheckedChanged += (_, _) => RenderRows();
        _date.ValueChanged += (_, _) =>
        {
            foreach (var r in _reviews) { r.Finding = VisaFinding.Review("Fecha modificada. Consultar nuevamente."); r.Reviewed = false; }
            RenderRows();
        };
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 75, AutoScroll = true, Padding = new Padding(8) };
        bar.Controls.AddRange(new Control[] { new Label { Text = "Fecha de viaje:", AutoSize = true, Padding = new Padding(0, 10, 0, 0) },
            _date, _query, correct, stop, export, diag, _onlyAlerts, _progress });
        _grid.Dock = DockStyle.Fill;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.RowHeadersVisible = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Revisado", FillWeight = 48 });
        foreach (var title in new[] { "Fila", "Apellido", "Nombres", "Nac.", "Emisor", "Tipo", "Dest.", "Vence", "Alerta visa", "Consulta / detalle (doble clic)" })
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = title, ReadOnly = true,
                FillWeight = title.StartsWith("Consulta") ? 240 : title == "Alerta visa" ? 115 : 65 });
        _grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_grid.IsCurrentCellDirty) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _grid.CellValueChanged += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == 0 && _grid.Rows[e.RowIndex].Tag is DocReview r)
                r.Reviewed = _grid.Rows[e.RowIndex].Cells[0].Value is true;
        };
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex < 0 || _grid.Rows[e.RowIndex].Tag is not DocReview r) return;
            using var detail = new Form { Text = "Fuentes y revisión migratoria", Size = new Size(820, 520), StartPosition = FormStartPosition.CenterParent };
            var content = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                Text = $"Consulta: {r.Finding.CheckedAt:g}\r\n{r.Finding.Detail}\r\n\r\nFuentes recuperadas (verificar autoridad y vigencia):\r\n{r.Finding.Sources}\r\n\r\nConfirmar siempre en Timatic." };
            detail.Controls.Add(content); detail.ShowDialog(this);
        };
        Controls.Add(_grid); Controls.Add(bar); Controls.Add(notice);
        RenderRows();
        FormClosing += (_, e) => { if (_cancel is not null) { _cancel.Cancel(); e.Cancel = true; } };
    }

    private void RenderRows()
    {
        _grid.Rows.Clear();
        foreach (var r in _reviews)
        {
            if (_onlyAlerts.Checked && r.Finding.Status == "Sin visa en principio") continue;
            var d = r.Document;
            if (!d.HasRecognizedDocument) r.Finding = VisaFinding.Review("Fila visible, DOCS no reconocido: verificar manualmente.");
            else if (d.ReadingNote.Length > 0 && r.Finding.Detail == "Pendiente de consulta y validación.") r.Finding = VisaFinding.Review(d.ReadingNote);
            var i = _grid.Rows.Add(r.Reviewed, d.PassengerRow, d.Surname, d.GivenNames, d.Nationality,
                d.IssuingCountry, d.DocumentTypeName, d.Destination, d.ExpirationDateText, r.Finding.Status, r.Finding.Detail);
            var row = _grid.Rows[i]; row.Tag = r;
            row.DefaultCellStyle.BackColor = r.Finding.Status == "Posible visa requerida" ? Color.MistyRose :
                r.Finding.Status == "Sin visa en principio" ? Color.Honeydew : Color.LemonChiffon;
        }
    }

    private void CorrectSelected()
    {
        if (_cancel is not null || _grid.CurrentRow?.Tag is not DocReview r) return;
        var d = r.Document;
        if (!int.TryParse(d.PassengerRow, out var row) || row <= 0)
        { MessageBox.Show(this, "Primero identificá la fila exacta en Sabre; un registro sin fila no se puede confirmar."); return; }
        using var dialog = new Form { Text = $"Verificación manual — fila {row}", Width = 570, Height = 425,
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(12), AutoScroll = true };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 205));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        TextBox Field(string label, string text, int maxLength = 80)
        {
            var box = new TextBox { Text = text, MaxLength = maxLength, CharacterCasing = CharacterCasing.Upper, Dock = DockStyle.Top };
            layout.Controls.Add(new Label { Text = label, AutoSize = true }); layout.Controls.Add(box); return box;
        }
        var surname = Field("Apellido (Sabre)", d.Surname);
        var names = Field("Nombres (Sabre)", d.GivenNames);
        var nationality = Field("Nacionalidad (código país)", d.Nationality, 3);
        var issuer = Field("País emisor", d.IssuingCountry, 3);
        var type = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
        type.Items.AddRange(new object[] { "Sin confirmar", "I — Identidad", "P — Pasaporte" });
        type.SelectedIndex = d.DocumentType == "I" ? 1 : d.DocumentType == "P" ? 2 : 0;
        layout.Controls.Add(new Label { Text = "Tipo documental", AutoSize = true }); layout.Controls.Add(type);
        var dest = Field("Destino del tramo (IATA)", d.Destination, 3);
        var birth = Field("Nacimiento (dd/mm/aaaa)", d.BirthDate == DateTime.MinValue ? "" : d.BirthDate.ToString("dd/MM/yyyy"), 10);
        var expiry = Field("Vencimiento (dd/mm/aaaa)", d.ExpirationDate == DateTime.MinValue ? "" : d.ExpirationDate.ToString("dd/MM/yyyy"), 10);
        var verified = new CheckBox { Text = "Comparé todos estos campos con Sabre.", AutoSize = true };
        layout.Controls.Add(verified); layout.SetColumnSpan(verified, 2);
        var save = new Button { Text = "Confirmar datos", AutoSize = true };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
        layout.Controls.Add(save); layout.Controls.Add(cancel);
        save.Click += (_, _) =>
        {
            bool Country(string code) => System.Text.RegularExpressions.Regex.IsMatch(code.Trim(), @"^[A-Z]{2,3}$");
            bool Date(string input, out DateTime date) => DateTime.TryParseExact(input.Trim(), "dd/MM/yyyy",
                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out date);
            if (!verified.Checked || type.SelectedIndex == 0 || !Country(nationality.Text) || !Country(issuer.Text) ||
                !System.Text.RegularExpressions.Regex.IsMatch(dest.Text.Trim(), @"^[A-Z]{3}$") ||
                !Date(birth.Text, out var dob) || !Date(expiry.Text, out var exp) || dob.Date > DateTime.Today ||
                surname.Text.Trim().Length == 0 || names.Text.Trim().Length == 0)
            { MessageBox.Show(dialog, "Confirmá todos los campos con Sabre antes de continuar. Revisá formato de fechas y códigos."); return; }
            r.Document = new PassengerDocument { PassengerRow = d.PassengerRow, Surname = surname.Text.Trim(), GivenNames = names.Text.Trim(),
                Nationality = nationality.Text.Trim(), IssuingCountry = issuer.Text.Trim(), DocumentType = type.SelectedIndex == 1 ? "I" : "P",
                Destination = dest.Text.Trim(), BirthDate = dob, ExpirationDate = exp, Sex = d.Sex,
                DocumentNumber = d.DocumentNumber, ReadingNote = "" };
            r.Finding = VisaFinding.Review("Datos migratorios confirmados manualmente; pendiente de consulta y Timatic.");
            r.Reviewed = true; dialog.DialogResult = DialogResult.OK;
        };
        dialog.Controls.Add(layout); dialog.CancelButton = cancel;
        if (dialog.ShowDialog(this) == DialogResult.OK) RenderRows();
    }

    private async Task QueryAsync()
    {
        if (_cancel is not null) return;
        var settings = VisionSettings.Load();
        if (settings.ProtectedKey.Length == 0 || !settings.FreeProjectConfirmed)
        { MessageBox.Show(this, "Primero configurá la clave de Gemini y un proyecto sin facturación en Configurar IA.", "Consulta visa"); return; }
        var date = _date.Value.Date;
        var groups = _reviews.Where(r => r.Document.HasRecognizedDocument && r.Document.ReadingNote.Length == 0 && r.Document.PassengerRow.Length > 0 && r.Document.Destination.Length == 3).GroupBy(r => VisaProfile.FromDocument(r.Document, date)).ToList();
        if (groups.Count == 0) { MessageBox.Show(this, "No hay DOCS con asociación y destino suficientemente legibles. Revisá en Sabre.", "Consulta visa"); return; }
        if (MessageBox.Show(this, $"Consultar hasta {groups.Count} perfiles distintos para {date:d}? Google Search puede no estar disponible en el plan gratuito o generar cargos si el proyecto tiene facturación. Confirmá que tu proyecto no tiene facturación. No se envían datos identificatorios.", "Consulta migratoria", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        using var cancel = new CancellationTokenSource();
        _cancel = cancel; _query.Enabled = false; _date.Enabled = false;
        try
        {
            int done = 0;
            foreach (var group in groups)
            {
                cancel.Token.ThrowIfCancellationRequested();
                _progress.Text = $"Consultando {++done}/{groups.Count} perfiles…";
                VisaFinding finding;
                var key = (group.Key, date);
                if (!_cache.TryGetValue(key, out var cached) || cached.CheckedAt.Date != DateTime.Today)
                {
                    try { finding = await new VisaLookupClient().LookupAsync(group.Key, date, settings, cancel.Token); }
                    catch (OperationCanceledException) when (cancel.IsCancellationRequested) { throw; }
                    catch (Exception) { finding = VisaFinding.Review("No se pudo consultar. Revisá conexión, clave, modelo o límite diario."); }
                    if (finding.Sources.Length > 0) _cache[key] = finding;
                }
                else finding = cached;
                foreach (var r in group)
                {
                    r.Reviewed = false;
                    r.Finding = r.Document.ReadingNote.Length > 0
                        ? new VisaFinding("Revisar", r.Document.ReadingNote + " " + finding.Status + ": " + finding.Detail, finding.Sources, finding.CheckedAt)
                        : r.Document.ExpirationDate == DateTime.MinValue || r.Document.BirthDate == DateTime.MinValue
                        ? new VisaFinding("Revisar", "Fecha de nacimiento o vencimiento dudosa. " + finding.Status + ": " + finding.Detail, finding.Sources, finding.CheckedAt)
                        : r.Document.ExpirationDate.Date < date
                        ? new VisaFinding("Revisar", "Documento vencido según OCR. " + finding.Status + ": " + finding.Detail, finding.Sources, finding.CheckedAt)
                        : finding;
                }
                RenderRows();
            }
            _progress.Text = "Consultas terminadas. Validar todas las condiciones en Timatic.";
        }
        catch (OperationCanceledException) { _progress.Text = "Consulta detenida. Resultados parciales."; }
        finally { _cancel = null; _query.Enabled = true; _date.Enabled = true; }
    }

    private void ExportToExcel()
    {
        using var dialog = new SaveFileDialog { Filter = "Archivo Excel (*.xlsx)|*.xlsx", DefaultExt = "xlsx",
            AddExtension = true, FileName = $"Documentacion-PAX-{DateTime.Now:yyyyMMdd-HHmm}.xlsx" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            PassengerDocumentExcelExporter.Export(dialog.FileName, _documents);
            MessageBox.Show(this, "Excel de lecturas OCR completas originales generado. No incluye correcciones manuales, filas incompletas ni dictamen de visa.");
        }
        catch (Exception ex) { MessageBox.Show(this, "No se pudo generar el Excel: " + ex.Message); }
    }
}
