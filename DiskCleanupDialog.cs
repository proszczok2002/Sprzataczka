namespace Sprzataczka;

internal sealed class DiskCleanupDialog : ThemedForm
{
    private readonly Dictionary<DiskItem, CheckBox> categories = [];
    private readonly Label total = new() { AutoSize = true, Margin = new(3, 5, 3, 5) };
    internal DiskItem[] Selected => categories.Where(pair => pair.Value.Checked).Select(pair => pair.Key).ToArray();

    internal DiskCleanupDialog(DiskPlan plan, string theme, Func<long, string> formatSize, bool showDescriptions = true)
    {
        Text = UiText.T("Oczyszczanie plików systemowych", "System file cleanup");
        AccessibleRole = AccessibleRole.Dialog;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new(720, 390);
        MinimumSize = new(570, 300);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(12), ColumnCount = 1, RowCount = 6 };
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        string warning = CleanupReport.WarningSummary(plan.Notes, reportShortcut: false);
        var intro = new Label
        {
            AutoSize = true, UseMnemonic = false, Text = UiText.T("Zaznacz kategorie do czyszczenia. Windows podaje rozmiar całej kategorii.",
                "Select the categories to clean. Windows reports the size of each category as a whole.")
                + (warning.Length == 0 ? "" : Environment.NewLine + warning)
        };
        layout.SizeChanged += (_, _) => intro.MaximumSize = new(Math.Max(180, layout.ClientSize.Width - 32), 0);
        layout.Controls.Add(intro, 0, 0);
        var scroller = new Panel { Dock = DockStyle.Fill, AutoScroll = true, TabStop = false, TabIndex = 2 };
        var options = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Top };
        var detail = new Label { AutoSize = true, Visible = showDescriptions, MaximumSize = new(530, 0), Margin = new(3, 5, 3, 5) };
        var submit = new Button
        {
            Text = UiText.T("&Wyczyść wybrane…", "&Clean selected…"), DialogResult = DialogResult.OK,
            AutoSize = true, Enabled = false
        };
        var all = new Button { Text = "Zaznacz w&szystko", AutoSize = true };
        var clear = new Button { Text = "&Odznacz wszystko", AutoSize = true };
        foreach (DiskItem item in plan.Items)
        {
            string size = item.Bytes is long bytes ? formatSize(bytes) : UiText.T("rozmiar nieznany", "size unavailable");
            var box = new CheckBox { Text = $"{item.Category.Name} — {size}", AutoSize = true, Enabled = item.Bytes != 0 };
            if (showDescriptions)
            {
                string description = CleanupDescriptions.ForSystemFile(item.Category.Key);
                box.AccessibleDescription = description;
                box.Enter += (_, _) => detail.Text = description;
                box.MouseEnter += (_, _) => detail.Text = description;
            }
            categories.Add(item, box);
            box.CheckedChanged += (_, _) => UpdateTotal();
            options.Controls.Add(box);
        }
        scroller.Controls.Add(options);
        layout.Controls.Add(scroller, 0, 3);
        layout.Controls.Add(detail, 0, 4);
        layout.Controls.Add(total, 0, 2);
        var selection = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, TabIndex = 1 };
        selection.Controls.AddRange([all, clear]);
        layout.Controls.Add(selection, 0, 1);
        var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, TabIndex = 3 };
        all.Click += (_, _) => SelectCategories(true);
        clear.Click += (_, _) => SelectCategories(false);
        var close = new Button { Text = UiText.T("Anuluj", "Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
        actions.Controls.AddRange([submit, close]);
        layout.Controls.Add(actions, 0, 5);
        CancelButton = close;
        Controls.Add(layout);
        UpdateTotal();
        UiText.Translate(this);
        ApplyTheme(theme);
        Shown += (_, _) => (categories.Values.FirstOrDefault(box => box.Enabled) as Control ?? close).Focus();

        void UpdateTotal()
        {
            DiskItem[] selection = Selected;
            string size = formatSize(selection.Sum(item => item.Bytes ?? 0));
            int unknown = selection.Count(item => item.Bytes is null);
            total.Text = UiText.T($"Zaznaczone kategorie: {selection.Length}. Szacunek: {size}. Bez wyceny: {unknown}.",
                $"Selected categories: {selection.Length}. Estimate: {size}. No estimate: {unknown}.");
            submit.Enabled = selection.Length > 0;
            all.Enabled = clear.Enabled = categories.Values.Any(box => box.Enabled);
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        HandleSelectionShortcut(keyData, SelectCategories) || base.ProcessCmdKey(ref msg, keyData);

    private void SelectCategories(bool selected)
    {
        foreach (CheckBox box in categories.Values.Where(box => box.Enabled))
            box.Checked = selected;
        AnnounceSelection(total);
    }
}
