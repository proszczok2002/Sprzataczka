using System.Runtime.InteropServices;
using System.Windows.Forms.Automation;
using Microsoft.Win32;
using ThemePalette = Sprzataczka.Appearance;

namespace Sprzataczka;

internal static class Appearance
{
    internal static readonly Color Surface = Color.FromArgb(20, 20, 20);
    internal static readonly Color Field = Color.FromArgb(10, 10, 10);
    internal static readonly Color Text = Color.FromArgb(245, 245, 245);
    internal static readonly Color Border = Color.FromArgb(130, 130, 130);
    internal static readonly Color ButtonSurface = Color.FromArgb(36, 36, 36);
    internal static readonly Color Highlight = Color.FromArgb(54, 54, 54);

    internal static bool IsDark(string theme) =>
        !SystemInformation.HighContrast && (theme == "dark" ||
            (theme == "system" && Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1) is 0));

    internal static void SetNativeMode(bool dark)
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            Application.SetColorMode(dark ? SystemColorMode.Dark : SystemColorMode.Classic);
    }

    internal static void Apply(Control control, bool dark, bool isInputChild = false)
    {
        bool isField = control is TextBoxBase or ListControl or UpDownBase || isInputChild;
        if (control is Button button)
        {
            button.UseVisualStyleBackColor = !dark;
            button.FlatStyle = dark ? FlatStyle.Flat : FlatStyle.Standard;
            button.FlatAppearance.BorderColor = dark ? Border : Color.Empty;
            button.FlatAppearance.MouseOverBackColor = dark ? Highlight : Color.Empty;
            button.FlatAppearance.MouseDownBackColor = dark ? Field : Color.Empty;
        }
        if (control is WizardTabs tabs)
            tabs.SetDark(dark);
        if (control is not ProgressBar)
        {
            control.BackColor = dark ? (isField ? Field : control is Button ? ButtonSurface : Surface)
                : (isField ? SystemColors.Window : SystemColors.Control);
            control.ForeColor = dark ? Text
                : (isField ? SystemColors.WindowText : SystemColors.ControlText);
        }
        if (control.IsHandleCreated)
        {
            RefreshNativeControl(control, dark);
            control.Invalidate();
        }
        foreach (Control child in control.Controls)
            Apply(child, dark, control is UpDownBase);
    }

    private static void RefreshNativeControl(Control control, bool dark)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            return;
        string? explorer = dark ? "DarkMode_Explorer" : null;
        if (control is ComboBox combo)
        {
            _ = SetWindowTheme(combo.Handle, dark ? "DarkMode_CFD" : null, null);
            var info = new ComboBoxInfo { Size = Marshal.SizeOf<ComboBoxInfo>() };
            if (GetComboBoxInfo(combo.Handle, ref info) && info.List != IntPtr.Zero)
                _ = SetWindowTheme(info.List, explorer, null);
        }
        else if (control is ButtonBase or TextBoxBase or ListBox or UpDownBase or ProgressBar
                 or ScrollableControl { AutoScroll: true })
            _ = SetWindowTheme(control.Handle, explorer, null);
    }

    internal static void ApplyTitleBar(Form form, bool dark)
    {
        if (!form.IsHandleCreated || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
            return;
        int mode = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(form.Handle, 20, ref mode, sizeof(int));
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            int fill = dark ? ColorTranslator.ToWin32(Field) : -1;
            int text = dark ? ColorTranslator.ToWin32(Text) : -1;
            _ = DwmSetWindowAttribute(form.Handle, 35, ref fill, sizeof(int));
            _ = DwmSetWindowAttribute(form.Handle, 36, ref text, sizeof(int));
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int bytes);

    [DllImport("uxtheme.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr window, string? application, string? identifiers);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetComboBoxInfo(IntPtr window, ref ComboBoxInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct ComboBoxInfo
    {
        internal int Size;
        internal Rectangle Item, Button;
        internal int ButtonState;
        internal IntPtr Combo, Edit, List;
    }
}

internal class ThemedForm : Form
{
    protected string ActiveTheme { get; private set; } = "dark";
    private bool? currentDark;

    protected void FitWorkingArea()
    {
        Rectangle area = Screen.FromControl(this).WorkingArea;
        if (area.Contains(Bounds))
            return;

        MinimumSize = new(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
        int width = Math.Min(Width, area.Width);
        int height = Math.Min(Height, area.Height);
        SetBounds(Math.Clamp(Left, area.Left, area.Right - width),
            Math.Clamp(Top, area.Top, area.Bottom - height), width, height);
    }

    protected static bool HandleSelectionShortcut(Keys keys, Action<bool> select)
    {
        if (keys == (Keys.Control | Keys.A))
            select(true);
        else if (keys == (Keys.Control | Keys.Shift | Keys.A))
            select(false);
        else
            return false;
        return true;
    }

    protected static void AnnounceSelection(Label summary)
    {
        if (summary.IsHandleCreated)
            summary.AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.Other,
                AutomationNotificationProcessing.ImportantMostRecent, summary.Text);
    }

    protected void ApplyTheme(string theme)
    {
        ActiveTheme = theme;
        bool dark = Appearance.IsDark(theme);
        bool previous = currentDark ?? !dark;
        currentDark = dark;
        if (previous != dark)
            Appearance.SetNativeMode(dark);
        Appearance.Apply(this, dark);
        Appearance.ApplyTitleBar(this, dark);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Appearance.ApplyTitleBar(this, Appearance.IsDark(ActiveTheme));
    }

    protected override void OnSystemColorsChanged(EventArgs e)
    {
        base.OnSystemColorsChanged(e);
        if (IsHandleCreated && !IsDisposed && currentDark.HasValue)
            ApplyTheme(ActiveTheme);
    }

    protected override void WndProc(ref Message message)
    {
        bool systemThemeChanged = message.Msg == 0x001A && message.LParam != IntPtr.Zero &&
            Marshal.PtrToStringUni(message.LParam) == "ImmersiveColorSet";
        base.WndProc(ref message);
        if (systemThemeChanged && ActiveTheme == "system")
            OnSystemColorsChanged(EventArgs.Empty);
    }
}

internal sealed class WizardTabs : TabControl
{
    private bool dark;

    internal void SetDark(bool value)
    {
        if (dark == value)
            return;
        dark = value;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (!dark)
        {
            base.OnPaint(e);
            return;
        }
        e.Graphics.Clear(ThemePalette.Surface);
        using var border = new Pen(ThemePalette.Border);
        using var active = new SolidBrush(ThemePalette.Highlight);
        using var inactive = new SolidBrush(ThemePalette.Field);
        Rectangle page = Rectangle.Inflate(DisplayRectangle, 3, 3);
        e.Graphics.DrawRectangle(border, page);
        for (int i = 0; i < TabCount; i++)
        {
            Rectangle bounds = GetTabRect(i);
            bool selected = i == SelectedIndex;
            e.Graphics.FillRectangle(selected ? active : inactive, bounds);
            e.Graphics.DrawRectangle(border, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
            Rectangle label = Rectangle.Inflate(bounds, -4, -2);
            TextRenderer.DrawText(e.Graphics, TabPages[i].Text, Font, label,
                TabPages[i].Enabled ? ThemePalette.Text : ThemePalette.Border,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if (selected && Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, label, ThemePalette.Text, ThemePalette.Highlight);
        }
    }

    protected override void OnSelectedIndexChanged(EventArgs e)
    {
        base.OnSelectedIndexChanged(e);
        if (dark)
            Invalidate();
    }
}

internal sealed class PreviewCheckList : CheckedListBox
{
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (BackColor == ThemePalette.Field && (e.State & DrawItemState.Selected) != 0)
        {
            // Keep the native checkbox and focus cues while supplying readable selection colors.
            base.OnDrawItem(new DrawItemEventArgs(e.Graphics, e.Font, e.Bounds, e.Index,
                e.State & ~DrawItemState.Selected, ThemePalette.Text, ThemePalette.Highlight));
        }
        else
            base.OnDrawItem(e);
    }
}

internal sealed class SettingsDialog : ThemedForm
{
    private readonly ComboBox languages = new() { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Język", Width = 235 };
    private readonly ComboBox themes = new() { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Motyw", Width = 235 };
    private readonly CheckBox descriptions = new() { Text = "Pokaż &opisy kategorii", AutoSize = true };
    private readonly CheckBox advanced = new() { Text = "Pokaż z&aawansowane kategorie", AutoSize = true };
    private readonly CheckBox automatic = new()
    {
        Text = "Sprawdzaj automatycznie przy &uruchomieniu", AutoSize = true
    };
    private readonly ComboBox interval = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Częstotliwość sprawdzania aktualizacji", Width = 235
    };
    private static readonly int[] Intervals = [0, 1, 7, 30];
    internal string Language => languages.SelectedIndex == 1 ? "en" : "pl";
    internal string Theme => themes.SelectedIndex switch { 1 => "light", 2 => "dark", _ => "system" };
    internal bool ShowDescriptions => descriptions.Checked;
    internal bool ShowAdvanced => advanced.Checked;
    internal bool AutomaticUpdates => automatic.Checked;
    internal int UpdateIntervalDays => Intervals[interval.SelectedIndex];
    internal ReleaseUpdate? AcceptedUpdate { get; private set; }

    internal SettingsDialog(PortableSettings preferences, Func<Form, Task<ReleaseUpdate?>>? checkUpdates = null)
    {
        Text = "Ustawienia — Sprzątaczka";
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        AccessibleRole = AccessibleRole.Dialog;
        ClientSize = new(625, 520);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(12), ColumnCount = 1, RowCount = 2 };
        layout.ColumnStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, TabStop = false };
        var fields = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = 7 };
        fields.ColumnStyles.Add(new(SizeType.Percent, 30));
        fields.ColumnStyles.Add(new(SizeType.Percent, 70));
        fields.Controls.Add(new Label { Text = "&Język", AutoSize = true }, 0, 0);
        languages.Items.AddRange(["Polski", "English"]);
        languages.SelectedIndex = preferences.Language == "en" ? 1 : 0;
        fields.Controls.Add(languages, 1, 0);
        fields.Controls.Add(new Label { Text = "&Motyw", AutoSize = true }, 0, 1);
        themes.Items.AddRange(UiText.English ? ["System", "Light", "Dark"] : ["Systemowy", "Jasny", "Ciemny"]);
        themes.SelectedIndex = preferences.Theme switch { "light" => 1, "dark" => 2, _ => 0 };
        fields.Controls.Add(themes, 1, 1);
        descriptions.Checked = preferences.ShowDescriptions;
        advanced.Checked = preferences.ShowAdvanced;
        fields.Controls.Add(descriptions, 0, 2);
        fields.SetColumnSpan(descriptions, 2);
        fields.Controls.Add(advanced, 0, 3);
        fields.SetColumnSpan(advanced, 2);
        var note = new Label
        {
            Text = "Zapisz zachowuje też bieżące zaznaczenia z kroku Zakres.",
            AutoSize = true, Margin = new(3, 5, 3, 5)
        };
        fields.Controls.Add(note, 0, 4);
        fields.SetColumnSpan(note, 2);

        var updater = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new(6), ColumnCount = 2 };
        automatic.Checked = preferences.AutomaticUpdates;
        updater.Controls.Add(automatic, 0, 0);
        updater.SetColumnSpan(automatic, 2);
        updater.Controls.Add(new Label { Text = "Jak &często sprawdzać aktualizacje?", AutoSize = true }, 0, 1);
        interval.Items.AddRange(UiText.English ? ["At every startup", "Daily", "Weekly", "Every 30 days"]
            : ["Przy każdym uruchomieniu", "Raz dziennie", "Raz w tygodniu", "Co 30 dni"]);
        interval.SelectedIndex = Math.Max(0, Array.IndexOf(Intervals, preferences.UpdateIntervalDays));
        interval.Enabled = automatic.Checked;
        automatic.CheckedChanged += (_, _) => interval.Enabled = automatic.Checked;
        updater.Controls.Add(interval, 1, 1);
        var check = new Button { Text = "Sprawdź aktualizacje &teraz", AutoSize = true, Enabled = checkUpdates is not null };
        if (checkUpdates is not null)
        {
            check.Click += async (_, _) =>
            {
                check.Enabled = false;
                try
                {
                    if (await checkUpdates(this) is ReleaseUpdate update && !IsDisposed)
                    {
                        AcceptedUpdate = update;
                        DialogResult = DialogResult.OK;
                    }
                }
                finally
                {
                    if (!IsDisposed && Visible)
                    {
                        check.Enabled = true;
                        check.Focus();
                    }
                }
            };
        }
        updater.Controls.Add(check, 0, 2);
        updater.SetColumnSpan(check, 2);
        AddGroup("Aktualizacje", updater, 5);

        var support = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, Padding = new(6), ColumnCount = 2, RowCount = 2
        };
        support.ColumnStyles.Add(new(SizeType.Percent, 50));
        support.ColumnStyles.Add(new(SizeType.Percent, 50));
        support.RowStyles.Add(new(SizeType.AutoSize));
        support.RowStyles.Add(new(SizeType.AutoSize));
        AddDestination("Wesprzyj przez &PayPal", "https://paypal.me/proszczok", 0, 0);
        AddDestination("Wesprzyj przez &Revolut", "https://revolut.me/r_rosiejka", 1, 0);
        AddDestination("Projekt na &GitHubie", UpdateService.Repository, 0, 1);
        AddDestination("&Strona autora", "https://proszczok.pl/", 1, 1);
        AddGroup("Wsparcie i kontakt", support, 6);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        var save = new Button { Text = "&Zapisz", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Anuluj", DialogResult = DialogResult.Cancel, AutoSize = true };
        buttons.Controls.AddRange([save, cancel]);
        scroll.Controls.Add(fields);
        layout.Controls.Add(scroll, 0, 0);
        layout.Controls.Add(buttons, 0, 1);
        Controls.Add(layout);
        AcceptButton = save;
        CancelButton = cancel;
        UiText.Translate(this);
        ApplyTheme(preferences.Theme);
        Shown += (_, _) => FitWorkingArea();

        void AddGroup(string title, Control content, int row)
        {
            var group = new GroupBox { Text = title, AutoSize = true, Dock = DockStyle.Fill };
            group.Controls.Add(content);
            fields.Controls.Add(group, 0, row);
            fields.SetColumnSpan(group, 2);
        }

        void AddDestination(string title, string url, int column, int row)
        {
            var button = new Button { Text = title, AutoSize = true, AccessibleDescription = url };
            button.Click += (_, _) =>
            {
                try { SystemTools.OpenUri(url); }
                catch (Exception ex) when (CleanupPaths.IsFileError(ex))
                {
                    using var error = new ThemedPrompt(Text,
                        UiText.T("Nie udało się otworzyć strony.", "Could not open the website.") + Environment.NewLine + ex.Message,
                        preferences.Theme);
                    error.ShowDialog(this);
                }
            };
            support.Controls.Add(button, column, row);
        }
    }
}
