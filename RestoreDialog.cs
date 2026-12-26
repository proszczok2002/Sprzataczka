namespace Sprzataczka;

internal sealed class RestoreDialog : ThemedForm
{
    private readonly Label count = new() { AutoSize = true };
    private readonly ListBox list = new()
    {
        AccessibleName = "Punkty przywracania",
        AccessibleDescription = "Najnowszy punkt jest pierwszy. Control i spacja zmieniają zaznaczenie. Użyj Ctrl+A lub Ctrl+Shift+A dla całej listy.",
        Dock = DockStyle.Fill,
        SelectionMode = SelectionMode.MultiExtended,
        TabIndex = 2,
        IntegralHeight = false
    };

    internal RestorePoint[] Selection => list.SelectedItems.Cast<RestorePoint>().ToArray();

    internal RestoreDialog(RestorePoint[] points, string theme)
    {
        Text = "Punkty przywracania — Sprzątaczka";
        AccessibleRole = AccessibleRole.Dialog;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new(740, 330);
        MinimumSize = new(680, 280);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(12), ColumnCount = 1, RowCount = 5 };
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.Controls.Add(new Label
        {
            Text = "Wybierz punkty do usunięcia. Najnowszy jest pierwszy. Windows nie podaje rozmiaru każdego punktu.",
            AutoSize = true
        }, 0, 0);
        list.Items.AddRange(points);
        layout.Controls.Add(list, 0, 3);
        layout.Controls.Add(count, 0, 2);
        var selection = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, TabIndex = 1 };
        var all = new Button { Text = "Zaznacz w&szystko", AutoSize = true, Enabled = points.Length > 0 };
        var older = new Button { Text = "Zaznacz s&tarsze", AutoSize = true, Enabled = points.Length > 1 };
        var clear = new Button { Text = "&Odznacz wszystko", AutoSize = true, Enabled = points.Length > 0 };
        all.Click += (_, _) => SelectFrom(0);
        older.Click += (_, _) => SelectFrom(1);
        clear.Click += (_, _) => SelectFrom(list.Items.Count);
        selection.Controls.AddRange([all, clear, older]);
        layout.Controls.Add(selection, 0, 1);
        var remove = new Button { Text = "&Usuń zaznaczone…", AutoSize = true, Enabled = false };
        void UpdateCount()
        {
            int selected = list.SelectedItems.Count;
            remove.Enabled = selected > 0;
            count.Text = UiText.T($"Zaznaczono {selected:N0} z {points.Length:N0} punktów.",
                $"Selected {selected:N0} of {points.Length:N0} restore points.");
        }
        list.SelectedIndexChanged += (_, _) => UpdateCount();
        UpdateCount();
        remove.Click += (_, _) =>
        {
            if (Selection.Length == 0)
                return;
            bool newest = list.GetSelected(0);
            string message = UiText.T($"Trwale usunąć zaznaczone punkty przywracania ({Selection.Length})?",
                $"Permanently remove the {Selection.Length} selected restore points?")
                + (newest ? UiText.T(" Zaznaczono również najnowszy punkt.", " The newest point is selected as well.")
                    : UiText.T(" Najnowszy punkt pozostanie.", " The newest point will be kept."));
            using var prompt = new ThemedPrompt(Text, message, theme, UiText.T("&Usuń", "&Remove"));
            if (prompt.ShowDialog(this) == DialogResult.Yes)
                DialogResult = DialogResult.OK;
        };
        var close = new Button { Text = "Anuluj", AutoSize = true, DialogResult = DialogResult.Cancel };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, TabIndex = 3 };
        buttons.Controls.AddRange([remove, close]);
        layout.Controls.Add(buttons, 0, 4);
        CancelButton = close;
        Controls.Add(layout);
        UiText.Translate(this);
        ApplyTheme(theme);
        Shown += (_, _) => (points.Length > 0 ? (Control)list : close).Focus();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        HandleSelectionShortcut(keyData, selected => SelectFrom(selected ? 0 : list.Items.Count))
        || base.ProcessCmdKey(ref msg, keyData);

    private void SelectFrom(int index)
    {
        list.BeginUpdate();
        try
        {
            for (int i = 0; i < list.Items.Count; i++)
                list.SetSelected(i, i >= index);
        }
        finally { list.EndUpdate(); }
        AnnounceSelection(count);
    }
}
