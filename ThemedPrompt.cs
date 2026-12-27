namespace Sprzataczka;

internal sealed class ThemedPrompt : ThemedForm
{
    private readonly Button? acceptChoice;
    private readonly Button closeChoice;

    internal ThemedPrompt(string title, string message, string theme, string? action = null, string? details = null,
        string? detailsName = null)
    {
        Text = title;
        AccessibleRole = AccessibleRole.Dialog;
        AccessibleDescription = message;
        AutoScaleMode = AutoScaleMode.Font;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ShowInTaskbar = false;
        MinimizeBox = MaximizeBox = false;

        var layout = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill,
            Padding = new(18), ColumnCount = 1, RowCount = details is null ? 2 : 3,
            MinimumSize = new(370, 0)
        };
        layout.Controls.Add(new Label
        {
            Text = message, AutoSize = true, UseMnemonic = false, MaximumSize = new(520, 0),
            Margin = new(0, 0, 0, 16)
        }, 0, 0);
        if (details is not null)
        {
            layout.Controls.Add(new TextBox
            {
                ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Width = 490, Height = 190,
                AccessibleName = detailsName ?? UiText.T("Opis zmian", "Release notes"), Text = details
            }, 0, 1);
        }
        var buttons = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right, WrapContents = false };
        if (action is not null)
        {
            acceptChoice = new Button { Text = action, DialogResult = DialogResult.Yes, AutoSize = true, MinimumSize = new(88, 30) };
            buttons.Controls.Add(acceptChoice);
        }
        closeChoice = new Button
        {
            Text = action is null ? UiText.T("&Zamknij", "&Close") : UiText.T("&Nie", "&No"),
            DialogResult = action is null ? DialogResult.OK : DialogResult.No,
            AutoSize = true, MinimumSize = new(88, 30)
        };
        buttons.Controls.Add(closeChoice);
        layout.Controls.Add(buttons, 0, details is null ? 1 : 2);
        Controls.Add(layout);
        AcceptButton = CancelButton = closeChoice;
        ApplyTheme(theme);
        Shown += (_, _) => closeChoice.Focus();
    }

    protected override bool ProcessDialogKey(Keys keyData)
    {
        if (acceptChoice is not null)
        {
            if (keyData == Keys.Left && closeChoice.Focused)
                return acceptChoice.Focus();
            if (keyData == Keys.Right && acceptChoice.Focused)
                return closeChoice.Focus();
        }
        return base.ProcessDialogKey(keyData);
    }
}
