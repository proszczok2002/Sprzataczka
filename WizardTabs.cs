using System.ComponentModel;

namespace Sprzataczka;

internal sealed class WizardTabs : TableLayoutPanel
{
    private readonly FlowLayoutPanel strip = new()
    {
        Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        TabStop = false, Margin = Padding.Empty, AccessibleRole = AccessibleRole.Grouping,
        AccessibleName = "Zakładki Sprzątaczki"
    };
    private readonly Panel content = new()
    {
        Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, TabStop = false, Margin = Padding.Empty
    };
    private Panel[] pages = [];
    private Header[] headers = [];
    private int selected = -1;

    internal IReadOnlyList<Panel> TabPages => pages;
    internal int TabCount => pages.Length;
    internal bool HeaderFocused => strip.ContainsFocus;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Predicate<Panel>? CanSelectPage { get; set; }
    internal event EventHandler? SelectedIndexChanged;
    internal Control SelectedHeader => headers[selected];
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int SelectedIndex
    {
        get => selected;
        set => SelectPage(value);
    }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Panel? SelectedTab
    {
        get => selected >= 0 ? pages[selected] : null;
        set
        {
            if (value is not null)
                SelectPage(Array.IndexOf(pages, value));
        }
    }

    internal WizardTabs()
    {
        TabStop = false;
        ColumnCount = 1;
        RowCount = 2;
        ColumnStyles.Add(new(SizeType.Percent, 100));
        RowStyles.Add(new(SizeType.AutoSize));
        RowStyles.Add(new(SizeType.Percent, 100));
        Controls.Add(strip, 0, 0);
        Controls.Add(content, 0, 1);
    }

    internal void SetPages(Panel[] orderedPages)
    {
        pages = orderedPages;
        headers = new Header[pages.Length];
        for (int i = 0; i < pages.Length; i++)
        {
            Panel page = pages[i];
            int index = i;
            var header = new Header(this) { Text = page.Text };
            header.Click += (_, _) =>
            {
                SelectPage(index);
                SelectedHeader.Focus();
            };
            headers[i] = header;
            strip.Controls.Add(header);
            page.Dock = DockStyle.Fill;
            page.Visible = false;
            content.Controls.Add(page);
        }
        SelectPage(0);
    }

    internal Control HeaderAt(int index) => headers[index];

    internal void MoveHeader(int offset)
    {
        SelectPage((selected + offset + pages.Length) % pages.Length);
        SelectedHeader.Focus();
    }

    private void SelectPage(int index)
    {
        if (index < 0 || index >= pages.Length || index == selected || CanSelectPage?.Invoke(pages[index]) == false)
            return;

        if (selected >= 0)
        {
            pages[selected].Visible = false;
            headers[selected].Checked = headers[selected].TabStop = false;
        }
        selected = index;
        headers[selected].Checked = headers[selected].TabStop = true;
        pages[selected].Visible = true;
        pages[selected].BringToFront();
        SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
    }

    internal sealed class Header : RadioButton
    {
        private readonly WizardTabs owner;

        internal Header(WizardTabs owner)
        {
            this.owner = owner;
            Appearance = System.Windows.Forms.Appearance.Button;
            AutoCheck = false;
            AutoSize = true;
            TabStop = false;
            Padding = new(12, 4, 12, 4);
            Margin = new(0, 0, 4, 4);
            AccessibleRole = AccessibleRole.PageTab;
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyData is not (Keys.Left or Keys.Right))
            {
                base.OnKeyDown(e);
                return;
            }
            owner.MoveHeader(e.KeyCode == Keys.Right ? 1 : -1);
            e.SuppressKeyPress = true;
        }

        internal void ApplyPalette(bool dark)
        {
            UseVisualStyleBackColor = !dark;
            FlatStyle = dark ? FlatStyle.Flat : FlatStyle.Standard;
            FlatAppearance.BorderColor = dark ? Sprzataczka.Appearance.Border : Color.Empty;
            FlatAppearance.CheckedBackColor = dark ? Sprzataczka.Appearance.Highlight : Color.Empty;
        }
    }
}
