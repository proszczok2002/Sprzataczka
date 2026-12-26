using static Sprzataczka.UiText;
using static Sprzataczka.CleanupReport;

namespace Sprzataczka;

internal sealed class CleanupPreviewDialog : ThemedForm
{
    private const int PageSize = 200;
    private readonly CleanupCandidate[] items;
    private readonly PreviewCheckList list = new()
    {
        Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true,
        CheckOnClick = true,
        AccessibleName = T("Pozycje do czyszczenia", "Items to clean")
    };
    private readonly TextBox details = new()
    {
        Multiline = true, WordWrap = true, ReadOnly = true, Dock = DockStyle.Fill, Height = 62,
        ScrollBars = ScrollBars.Vertical,
        AccessibleName = T("Ścieżka, kategoria i dokładny rozmiar bieżącej pozycji",
            "Path, category and exact size of the current item")
    };
    private readonly Label summary = new() { AutoSize = true };
    private readonly Label selection = new() { AutoSize = true };
    private readonly Button previous = new() { Text = T("&Poprzednia strona", "&Previous page"), AutoSize = true };
    private readonly Button next = new() { Text = T("&Następna strona", "&Next page"), AutoSize = true };
    private int start;
    private long selectedBytes;
    private bool loading;

    internal HashSet<string> ExcludedPaths { get; }

    internal CleanupPreviewDialog(IReadOnlyList<CleanupCandidate> candidates, HashSet<string> excludedPaths, string theme)
    {
        items = candidates.OrderBy(item => item.Directory).ThenByDescending(item => item.Stamp.Size)
            .ThenBy(item => item.Path, StringComparer.OrdinalIgnoreCase).ToArray();
        ExcludedPaths = new(excludedPaths, StringComparer.OrdinalIgnoreCase);
        selectedBytes = items.Where(item => !item.Directory && !ExcludedPaths.Contains(item.Path)).Sum(item => item.Stamp.Size);
        Text = T("Lista plików i rozmiarów", "List of files and sizes");
        AccessibleRole = AccessibleRole.Dialog;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new(760, 420);
        MinimumSize = new(560, 300);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(12), ColumnCount = 1, RowCount = 6 };
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.Controls.Add(summary, 0, 0);
        var selectionActions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        var all = new Button { Text = Get("Zaznacz w&szystko"), AutoSize = true };
        var clear = new Button { Text = Get("&Odznacz wszystko"), AutoSize = true };
        all.Click += (_, _) => SelectItems(true);
        clear.Click += (_, _) => SelectItems(false);
        selectionActions.Controls.AddRange([all, clear]);
        layout.Controls.Add(selectionActions, 0, 1);
        layout.Controls.Add(selection, 0, 2);
        layout.Controls.Add(list, 0, 3);
        layout.Controls.Add(details, 0, 4);
        var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        var apply = new Button { Text = T("&Zastosuj wybór", "Apply s&election"), AutoSize = true, DialogResult = DialogResult.OK };
        var close = new Button { Text = T("Anuluj", "Cancel"), AutoSize = true, DialogResult = DialogResult.Cancel };
        actions.Controls.AddRange([previous, next, apply, close]);
        layout.Controls.Add(actions, 0, 5);
        previous.Click += (_, _) => ShowPage(start - PageSize);
        next.Click += (_, _) => ShowPage(start + PageSize);
        list.SelectedIndexChanged += (_, _) =>
        {
            if (list.SelectedIndex < 0)
                return;
            CleanupCandidate item = items[start + list.SelectedIndex];
            string size = item.Directory ? ItemSize(item) : $"{item.Stamp.Size:N0} B";
            details.Text = $"{item.Path}{Environment.NewLine}{Get(item.Category.Label)} — {size}";
            details.Select(0, 0);
        };
        list.ItemCheck += (_, e) =>
        {
            if (loading)
                return;
            CleanupCandidate item = items[start + e.Index];
            bool selected = e.NewValue == CheckState.Checked;
            bool changed = selected ? ExcludedPaths.Remove(item.Path) : ExcludedPaths.Add(item.Path);
            if (changed && !item.Directory)
                selectedBytes += selected ? item.Stamp.Size : -item.Stamp.Size;
            UpdateSelection();
        };
        CancelButton = close;
        Controls.Add(layout);
        ApplyTheme(theme);
        Shown += (_, _) => ShowPage(0);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        (!details.Focused && HandleSelectionShortcut(keyData, SelectItems)) || base.ProcessCmdKey(ref msg, keyData);

    private void SelectItems(bool selected)
    {
        ExcludedPaths.Clear();
        if (!selected)
            ExcludedPaths.UnionWith(items.Select(item => item.Path));
        selectedBytes = selected ? items.Where(item => !item.Directory).Sum(item => item.Stamp.Size) : 0;
        loading = true;
        list.BeginUpdate();
        try
        {
            for (int i = 0; i < list.Items.Count; i++)
                list.SetItemChecked(i, selected);
        }
        finally
        {
            list.EndUpdate();
            loading = false;
        }
        UpdateSelection();
        AnnounceSelection(selection);
    }

    private void UpdateSelection()
    {
        int selected = items.Length - ExcludedPaths.Count;
        string size = FormatSize(selectedBytes);
        selection.Text = T($"Zaznaczone na wszystkich stronach: {selected:N0} z {items.Length:N0}. Rozmiar plików: {size}.",
            $"Selected across all pages: {selected:N0} of {items.Length:N0}. File size: {size}.");
    }

    private void ShowPage(int offset)
    {
        start = offset;
        int count = Math.Min(PageSize, items.Length - start);
        loading = true;
        list.BeginUpdate();
        try
        {
            list.Items.Clear();
            foreach (CleanupCandidate item in items.Skip(start).Take(count))
                list.Items.Add($"{ItemSize(item)} — {Path.GetFileName(item.Path)}", !ExcludedPaths.Contains(item.Path));
            if (count > 0)
                list.SelectedIndex = 0;
        }
        finally
        {
            list.EndUpdate();
            loading = false;
        }
        int first = count == 0 ? 0 : start + 1;
        summary.Text = T($"Pozycje od {first:N0} do {start + count:N0} z {items.Length:N0}. Największe pliki na początku.",
            $"Items {first:N0} to {start + count:N0} of {items.Length:N0}. Largest files first.");
        list.AccessibleDescription = summary.Text + T(" Spacja zmienia zaznaczenie. Tab przechodzi do szczegółów.",
            " Space toggles a checkmark. Tab moves to the details.");
        previous.Enabled = start > 0;
        next.Enabled = start + count < items.Length;
        UpdateSelection();
        list.Focus();
    }
}
