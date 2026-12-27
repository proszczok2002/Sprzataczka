using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms.Automation;
using static Sprzataczka.CleanupReport;
using static Sprzataczka.UiText;

namespace Sprzataczka;

internal sealed partial class MainForm : ThemedForm
{
    private readonly CleanupEngine engine;
    private readonly string portableFolder;
    private readonly Icon appIcon = Appearance.LoadApplicationIcon();
    private readonly WizardTabs tabs = new() { Dock = DockStyle.Fill };
    private readonly Panel filesPage = new() { Text = "Zakres", Padding = new(10), TabStop = false };
    private readonly Panel reviewPage = new() { Text = "Podgląd", Padding = new(10), TabStop = false };
    private readonly Panel windowsPage = new() { Text = "Windows", Padding = new(10), TabStop = false };
    private readonly Dictionary<string, CheckBox> categories = new(StringComparer.Ordinal);
    private Action? fitCategoryList;
    private readonly Label categoryHelp = new() { AutoSize = true, Margin = new(3, 7, 3, 7) };
    private readonly Label scopeCount = new() { AutoSize = true, UseMnemonic = false, Margin = new(3, 5, 3, 5) };
    private readonly Label reviewCount = new() { AutoSize = true, UseMnemonic = false, Margin = new(3, 5, 3, 5) };
    private readonly Label reviewWarning = new() { AutoSize = true, UseMnemonic = false, Margin = new(3, 5, 3, 5) };
    private string? explainedCategory;
    private readonly NumericUpDown days = new()
    {
        Minimum = 0, Maximum = 365, Width = 70, AccessibleName = "Minimalny wiek plików w dniach"
    };
    private readonly CheckBox emptyFolders = new()
    {
        Text = "Uwzględnij stare puste podfoldery", AutoSize = true
    };
    private readonly TextBox report = new()
    {
        AccessibleName = "Raport Sprzątaczki",
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        WordWrap = true,
        Dock = DockStyle.Fill
    };
    private readonly Label reportCaption = Caption("&Raport (Ctrl+R)");
    private readonly RowStyle reportHeight = new(SizeType.Absolute, 0);
    private readonly ProgressBar progressBar = new()
    {
        Dock = DockStyle.Fill, Height = 18, AccessibleName = "Postęp operacji", Style = ProgressBarStyle.Continuous
    };
    private readonly Label progressLabel = new() { AutoSize = true, UseMnemonic = false, AccessibleRole = AccessibleRole.StaticText };
    private readonly Label status = new() { AutoSize = true, UseMnemonic = false, AccessibleRole = AccessibleRole.StatusBar, Margin = new(3, 5, 3, 4) };
    private Button analyze = null!;
    private Button clean = null!;
    private Button showFiles = null!;
    private Button selectCategories = null!;
    private Button clearCategories = null!;
    private Button selectFiles = null!;
    private Button clearFiles = null!;
    private Button cancel = null!;
    private Button saveReport = null!;
    private Button showReports = null!;
    private Button showDiagnostics = null!;
    private Button firstWindows = null!;
    private Button previous = null!;
    private Button next = null!;
    private Button settingsButton = null!;
    private ScanResult? plan;
    private HashSet<string> excludedPaths = new(StringComparer.OrdinalIgnoreCase);
    private bool changingCategories;
    private CancellationTokenSource? scanning;
    private bool busy;
    private int workGeneration;
    private OperationLog? operationLog;
    private string? logError;
    private string? loggedActivity;
    private int loggedProgress;
    private IReadOnlyList<string> reportPaths = [];
    private IReadOnlyList<string> extraNotes = [];
    private PortableSettings preferences;

    internal MainForm(CleanupEngine engine, string portableFolder, UpdateService? updates = null, bool failedUpdate = false)
    {
        this.engine = engine;
        this.portableFolder = portableFolder;
        this.updates = updates;
        preferences = PortableSettings.Load(portableFolder, out string? settingsWarning);
        UiText.English = preferences.Language == "en";

        Text = $"Sprzątaczka {UpdateService.DisplayVersion(typeof(MainForm).Assembly.GetName().Version!)}";
        Icon = appIcon;
        Disposed += (_, _) => appIcon.Dispose();
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new(930, 770);
        MinimumSize = new(600, 540);

        var layout = SingleColumnGrid(6);
        layout.Padding = new(10);
        layout.RowStyles.Add(new(SizeType.Percent, 66));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(reportHeight);
        layout.RowStyles.Add(new(SizeType.AutoSize));
        tabs.TabIndex = 0;
        tabs.SetPages([filesPage, reviewPage, windowsPage]);
        tabs.CanSelectPage = page => scanning is null || page == filesPage;
        BuildFiles(preferences);
        BuildReview();
        BuildWindows();
        layout.Controls.Add(tabs, 0, 0);
        layout.Controls.Add(status, 0, 1);
        var progressRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
        progressRow.ColumnStyles.Add(new(SizeType.Percent, 42));
        progressRow.ColumnStyles.Add(new(SizeType.Percent, 58));
        progressRow.Controls.Add(progressBar, 0, 0);
        progressRow.Controls.Add(progressLabel, 1, 0);
        progressBar.Visible = progressLabel.Visible = false;
        layout.Controls.Add(progressRow, 0, 2);
        reportCaption.Visible = report.Visible = false;
        layout.Controls.Add(reportCaption, 0, 3);
        report.TabIndex = 1;
        layout.Controls.Add(report, 0, 4);
        var footer = Buttons();
        previous = Button("&Wstecz", (_, _) => MoveStep(-1));
        next = Button("&Dalej", async (_, _) =>
        {
            if (tabs.SelectedTab == filesPage && plan is null)
                await Scan();
            else
                MoveStep(1);
        });
        settingsButton = Button("&Ustawienia…", async (_, _) => await ChangeSettings());
        var close = Button("&Zamknij", (_, _) => Close());
        saveReport = Button("Zapisz rapor&t obok programu", (_, _) => SaveReport());
        saveReport.Enabled = false;
        showReports = Button("Otwórz &folder raportów", (_, _) => Launch(() =>
        {
            Directory.CreateDirectory(ReportsFolder);
            SystemTools.OpenUri(ReportsFolder);
        }, T("Otwarto folder raportów.", "Opened the reports folder.")));
        showDiagnostics = Button("Otwórz &logi diagnostyczne", (_, _) => Launch(() =>
        {
            Directory.CreateDirectory(DiagnosticsFolder);
            SystemTools.OpenUri(DiagnosticsFolder);
        }, T("Otwarto folder logów diagnostycznych.", "Opened the diagnostic log folder.")));
        cancelUpdate = Button("Anu&luj pobieranie", (_, _) => updateDownload?.Cancel());
        cancelUpdate.Visible = false;
        footer.Controls.AddRange([previous, next, settingsButton, showReports, saveReport, showDiagnostics, close, cancelUpdate]);
        layout.Controls.Add(footer, 0, 5);
        Controls.Add(layout);

        void FitStatus() => status.MaximumSize = new(Math.Max(180, ClientSize.Width - layout.Padding.Horizontal
            - status.Margin.Horizontal), 0);
        FitStatus();
        ClientSizeChanged += (_, _) => FitStatus();

        tabs.SelectedIndexChanged += (_, _) => UpdateNavigation();
        ApplyPreferences();
        SetStatus(settingsWarning ?? UiText.T("Wybierz zakres czyszczenia.", "Choose what to clean."));
        if (settingsWarning is not null)
            SetReport(settingsWarning);

        UpdateNavigation();
        Shown += (_, _) =>
        {
            FitWorkingArea();
            BeginInvoke(new Action(() => FirstOption().Focus()));
            if (failedUpdate)
                BeginInvoke(new Action(() => ShowUpdateMessage(this, UpdateFailureMessage())));
            else if (updates is not null && preferences.ShouldCheckForUpdates(DateTimeOffset.UtcNow, ReadUpdateCheck()))
                _ = CheckAtStartupAsync();
        };
        FormClosing += (_, e) =>
        {
            if (!busy || restartingForUpdate)
                return;
            e.Cancel = true;
            SetStatus(T("Poczekaj na zakończenie trwającej operacji.", "Wait for the current operation to finish."));
        };
    }

    private void BuildFiles(PortableSettings settings)
    {
        var page = SingleColumnGrid(6);
        page.RowStyles.Add(new(SizeType.AutoSize));
        page.RowStyles.Add(new(SizeType.AutoSize));
        page.RowStyles.Add(new(SizeType.Percent, 100));
        page.RowStyles.Add(new(SizeType.AutoSize));
        page.RowStyles.Add(new(SizeType.AutoSize));
        page.RowStyles.Add(new(SizeType.AutoSize));
        var intro = Caption("Wybierz kategorie. Dalej lub F5 uruchamia podgląd.");
        page.Controls.Add(intro, 0, 0);
        var selection = Buttons();
        selectCategories = Button("Zaznacz w&szystko", (_, _) => SetCategoryChecks(true));
        clearCategories = Button("&Odznacz wszystko", (_, _) => SetCategoryChecks(false));
        selection.Controls.AddRange([selectCategories, clearCategories, scopeCount]);
        page.Controls.Add(selection, 0, 1);
        var scroller = new Panel { Dock = DockStyle.Fill, AutoScroll = true, TabStop = false };
        var list = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
        list.ColumnStyles.Add(new(SizeType.Percent, 100));
        for (int i = 0; i < CleanupCatalog.Categories.Length; i++)
        {
            CleanupCategory category = CleanupCatalog.Categories[i];
            var box = new CheckBox
            {
                Text = category.Label,
                AutoSize = true,
                Checked = settings.Categories.Contains(category.Id, StringComparer.Ordinal),
                TabIndex = i,
                Margin = new(3, 2, 8, 2)
            };
            categories.Add(category.Id, box);
            box.CheckedChanged += (_, _) =>
            {
                if (changingCategories)
                    return;
                UpdateScopeCount();
                InvalidateScan();
            };
            box.Enter += (_, _) => ShowCategoryDescription(category.Id);
            box.MouseEnter += (_, _) => ShowCategoryDescription(category.Id);
            list.Controls.Add(box, 0, i);
        }
        scroller.Controls.Add(list);
        fitCategoryList = () =>
        {
            int width = Math.Max(1, scroller.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
            int longest = CleanupCatalog.Categories.Where(IsAvailable)
                .Select(category => categories[category.Id])
                .Max(box => TextRenderer.MeasureText(box.Text, box.Font).Width + LogicalToDeviceUnits(24) + box.Margin.Horizontal);
            int columns = width >= 2 * longest ? 2 : 1;
            list.SuspendLayout();
            try
            {
                if (list.ColumnCount != columns)
                {
                    list.ColumnCount = columns;
                    list.RowCount = (categories.Count + columns - 1) / columns;
                    list.ColumnStyles.Clear();
                    for (int i = 0; i < columns; i++)
                        list.ColumnStyles.Add(new(SizeType.Percent, 100f / columns));
                    int index = 0;
                    foreach (CheckBox box in categories.Values)
                    {
                        list.SetCellPosition(box, new TableLayoutPanelCellPosition(index % columns, index / columns));
                        index++;
                    }
                }
                foreach (CheckBox box in categories.Values)
                    box.MaximumSize = new(Math.Max(1, width / columns - box.Margin.Horizontal), 0);
            }
            finally { list.ResumeLayout(); }
        };
        scroller.ClientSizeChanged += (_, _) => fitCategoryList();
        page.Controls.Add(scroller, 0, 2);
        page.Controls.Add(categoryHelp, 0, 3);
        page.SizeChanged += (_, _) =>
        {
            intro.MaximumSize = categoryHelp.MaximumSize = new(Math.Max(180, page.ClientSize.Width - 12), 0);
        };

        var options = Buttons();
        var ageLabel = Caption("Minimalny wiek plików w dn&iach");
        ageLabel.Margin = new(3, 7, 4, 3);
        days.Value = settings.MinimumDays;
        days.ValueChanged += (_, _) => InvalidateScan();
        options.Controls.AddRange([ageLabel, days, Caption("0 obejmuje też bieżący cache.")]);
        page.Controls.Add(options, 0, 4);

        var actions = Buttons();
        analyze = Button("&Analizuj (F5)", async (_, _) => await Scan());
        cancel = Button("Anu&luj analizę", (_, _) => scanning?.Cancel());
        cancel.Enabled = false;
        emptyFolders.Checked = settings.EmptyFolders;
        emptyFolders.CheckedChanged += (_, _) => InvalidateScan();
        actions.Controls.AddRange([emptyFolders, analyze, cancel]);
        page.Controls.Add(actions, 0, 5);
        filesPage.Controls.Add(page);
    }

    private void SetCategoryChecks(bool selected)
    {
        if (busy)
            return;
        bool changed = false;
        changingCategories = true;
        try
        {
            foreach (CleanupCategory category in CleanupCatalog.Categories.Where(IsAvailable))
            {
                CheckBox box = categories[category.Id];
                changed |= box.Checked != selected;
                box.Checked = selected;
            }
        }
        finally { changingCategories = false; }
        UpdateScopeCount();
        if (changed)
            InvalidateScan();
        SetStatus(scopeCount.Text);
    }

    private void UpdateScopeCount()
    {
        int total = 0, selected = 0;
        foreach (CleanupCategory category in CleanupCatalog.Categories.Where(IsAvailable))
        {
            total++;
            if (categories[category.Id].Checked)
                selected++;
        }
        scopeCount.Text = T($"Zaznaczone kategorie: {selected:N0} z {total:N0}.",
            $"Selected categories: {selected:N0} of {total:N0}.");
    }

    private void BuildReview()
    {
        var page = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, AutoScroll = true };
        var selection = Buttons();
        selectFiles = Button("Zaznacz w&szystko", (_, _) => SetFileChecks(true));
        clearFiles = Button("&Odznacz wszystko", (_, _) => SetFileChecks(false));
        selection.Controls.AddRange([selectFiles, clearFiles]);
        page.Controls.Add(selection);
        page.Controls.Add(reviewCount);
        showFiles = Button("Lista &plików i rozmiarów…", (_, _) =>
        {
            if (plan is not { Candidates.Count: > 0 } snapshot)
                return;
            using var dialog = new CleanupPreviewDialog(snapshot.Candidates, excludedPaths, preferences.Theme);
            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;
            excludedPaths = dialog.ExcludedPaths;
            UpdateReview();
            SetStatus(reviewCount.Text);
        });
        clean = Button("Wy&czyść zaznaczone (F8)…", async (_, _) => await Clean());
        var actions = Buttons();
        actions.Controls.AddRange([showFiles, clean]);
        page.Controls.Add(actions);
        page.Controls.Add(reviewWarning);
        page.SizeChanged += (_, _) =>
        {
            foreach (Control control in page.Controls)
                control.MaximumSize = new(Math.Max(180, page.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 18), 0);
        };
        reviewPage.Controls.Add(page);
    }

    private void SetFileChecks(bool selected)
    {
        if (busy || plan is not { Candidates.Count: > 0 } snapshot)
            return;
        excludedPaths.Clear();
        if (!selected)
            excludedPaths.UnionWith(snapshot.Candidates.Select(item => item.Path));
        UpdateReview();
        SetStatus(reviewCount.Text);
    }

    private void UpdateReview()
    {
        bool listAvailable = !busy && plan is { Candidates.Count: > 0 };
        selectFiles.Enabled = clearFiles.Enabled = showFiles.Enabled = listAvailable;
        reviewWarning.Text = plan is null ? "" : WarningSummary(plan.Warnings);
        reviewWarning.Visible = reviewWarning.Text.Length != 0;
        if (plan is null)
        {
            clean.Enabled = false;
            reviewCount.Text = T("Przejdź do zakładki Zakres i uruchom analizę (F5).",
                "Go to the Scope tab and run the scan (F5).");
            return;
        }
        int count = 0;
        long bytes = 0;
        foreach (CleanupCandidate item in plan.Candidates)
        {
            if (excludedPaths.Contains(item.Path))
                continue;
            count++;
            if (!item.Directory)
                bytes += item.Stamp.Size;
        }
        clean.Enabled = !busy && count > 0;
        reviewCount.Text = T($"Do czyszczenia: {count:N0} z {plan.Candidates.Count:N0} pozycji. Rozmiar plików: {FormatSize(bytes)}.",
            $"To clean: {count:N0} of {plan.Candidates.Count:N0} items. File size: {FormatSize(bytes)}.");
        showFiles.AccessibleDescription = $"{reviewCount.Text} {reviewWarning.Text}".TrimEnd();
    }

    private void MoveStep(int offset)
    {
        int index = tabs.SelectedIndex + offset;
        if (busy || index < 0 || index >= tabs.TabCount)
            return;
        tabs.SelectedIndex = index;
        FirstOption().Focus();
    }

    private void UpdateNavigation()
    {
        previous.Enabled = !busy && tabs.SelectedIndex > 0;
        next.Enabled = !busy && tabs.SelectedTab == filesPage;
        settingsButton.Enabled = !busy;
    }

    private void ApplyPreferences()
    {
        UiText.English = preferences.Language == "en";
        UiText.Translate(this);
        foreach (CleanupCategory category in CleanupCatalog.Categories)
        {
            CheckBox box = categories[category.Id];
            box.Visible = IsAvailable(category);
            box.AccessibleDescription = preferences.ShowDescriptions ? CleanupDescriptions.For(category.Id) : null;
        }
        categoryHelp.Visible = preferences.ShowDescriptions;
        fitCategoryList?.Invoke();
        UpdateScopeCount();
        UpdateReview();
        ShowCategoryDescription(CleanupCatalog.Categories.Any(category => category.Id == explainedCategory && IsAvailable(category))
            ? explainedCategory : null);
        ApplyTheme(preferences.Theme);
    }

    private bool IsAvailable(CleanupCategory category) => !category.Advanced || preferences.ShowAdvanced;

    private void ShowCategoryDescription(string? id)
    {
        explainedCategory = id;
        if (!preferences.ShowDescriptions)
            return;
        categoryHelp.Text = id is null
            ? T("Przejdź do kategorii, aby zobaczyć, co usuwa. Więcej kategorii możesz odkryć w Ustawieniach.",
                "Move to a category to see what it removes. Settings can reveal more categories.")
            : CleanupDescriptions.For(id);
    }

    private async Task ChangeSettings()
    {
        if (busy)
            return;
        using var dialog = new SettingsDialog(preferences, updates is null ? null : CheckManuallyAsync, portableFolder);
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        bool scopeChanged = preferences.ShowAdvanced != dialog.ShowAdvanced;
        preferences = new(categories.Where(item => item.Value.Checked).Select(item => item.Key).ToArray(),
            (int)days.Value, emptyFolders.Checked, dialog.Language, dialog.Theme, dialog.ShowDescriptions, dialog.ShowAdvanced,
            dialog.AutomaticUpdates, dialog.UpdateIntervalDays);
        ApplyPreferences();
        if (scopeChanged)
            InvalidateScan();
        Launch(() => preferences.Save(portableFolder),
            UiText.T("Zapisano ustawienia obok programu.", "Settings saved beside the program."));
        if (dialog.AcceptedUpdate is ReleaseUpdate update)
            await InstallUpdateAsync(update);
    }

    private void BuildWindows()
    {
        var actions = ActionRows(windowsPage, "Wybierz operację Windows.");

        firstWindows = AddAction(actions, "&Oczyszczanie plików systemowych…",
            "Sprawdza kategorie Windows i podaje rozmiary przed wyborem.",
            async (_, _) => await DiskCleanupWizard());
        AddAction(actions, "Win&SxS — analizuj i wyczyść…",
            "DISM pokazuje rozmiar i zalecenie przed potwierdzeniem.",
            async (_, _) => await DismWizard());
        AddAction(actions, "Wyczyść ca&che Windows Update…",
            "Usuwa nieprzypięty cache Optymalizacji dostarczania.",
            async (_, _) =>
            {
                if (!busy && Confirm(T("Wyczyścić nieprzypięty cache pobrań Optymalizacji dostarczania?",
                        "Clear unpinned downloads from the Delivery Optimization cache?")))
                    await RunWork(T("Czyszczenie cache aktualizacji", "Cleaning the update cache"),
                        async () => DescribeCommand(await SystemTools.DeliveryCache(), null,
                            T("Windows zakończył czyszczenie cache Optymalizacji dostarczania.",
                                "Windows finished cleaning the Delivery Optimization cache.")), persist: true);
            });
        AddAction(actions, "Pun&kty przywracania…",
            "Pokazuje punkty do wyboru. Najnowszy jest pierwszy.",
            async (_, _) => await RestorePoints());
    }

    private static TableLayoutPanel SingleColumnGrid(int rows)
    {
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = rows };
        grid.ColumnStyles.Add(new(SizeType.Percent, 100));
        return grid;
    }

    private static Label Caption(string text) => new() { Text = text, AutoSize = true, Margin = new(3, 5, 3, 5) };

    private static Button Button(string text, EventHandler click)
    {
        var button = new Button { Text = text, AutoSize = true, MinimumSize = new(0, 28) };
        button.Click += click;
        return button;
    }

    private static FlowLayoutPanel Buttons() =>
        new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };

    private static TableLayoutPanel ActionRows(Panel page, string description)
    {
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, TabStop = false };
        var rows = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 1 };
        rows.ColumnStyles.Add(new(SizeType.Percent, 100));
        var intro = Caption(description);
        rows.Controls.Add(intro, 0, 0);
        rows.ClientSizeChanged += (_, _) =>
        {
            int width = Math.Max(1, rows.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 8);
            foreach (Label label in rows.Controls.OfType<Label>())
                label.MaximumSize = new(width, 0);
        };
        scroll.Controls.Add(rows);
        page.Controls.Add(scroll);
        return rows;
    }

    private static Button AddAction(TableLayoutPanel rows, string text, string description, EventHandler click)
    {
        int index = rows.RowCount;
        rows.RowCount += 2;
        var button = Button(text, click);
        button.AccessibleDescription = description;
        var label = Caption(description);
        label.Margin = new(3, 0, 3, 8);
        rows.Controls.Add(button, 0, index);
        rows.Controls.Add(label, 0, index + 1);
        return button;
    }

    private Control FirstOption()
    {
        if (tabs.SelectedTab == filesPage)
            return categories.Values.First();
        if (tabs.SelectedTab == windowsPage)
            return firstWindows;
        if (showFiles.Enabled)
            return showFiles;
        return tabs.SelectedHeader;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!busy && !report.Focused && !days.ContainsFocus)
        {
            if (tabs.SelectedTab == filesPage && HandleSelectionShortcut(keyData, SetCategoryChecks))
                return true;
            if (tabs.SelectedTab == reviewPage && showFiles.Enabled && HandleSelectionShortcut(keyData, SetFileChecks))
                return true;
        }
        switch (keyData)
        {
            case Keys.Control | Keys.Tab:
            case Keys.Control | Keys.Shift | Keys.Tab:
                if (!busy)
                    tabs.MoveHeader((keyData & Keys.Shift) == 0 ? 1 : -1);
                return true;
            case Keys.F6:
                if (report.Focused && tabs.Enabled)
                    FirstOption().Focus();
                else
                    FocusReport();
                return true;
            case Keys.Control | Keys.R:
                FocusReport();
                return true;
            case Keys.F1:
                OpenDocumentation();
                return true;
            case Keys.F7 when busy:
                SetStatus(progressLabel.Text.Length == 0 ? status.Text : progressLabel.Text);
                return true;
            case Keys.F5 when (tabs.SelectedTab == filesPage || tabs.SelectedTab == reviewPage) && !busy:
                _ = Scan();
                return true;
            case Keys.F8 when tabs.SelectedTab == reviewPage && !busy:
                if (clean.Enabled)
                    clean.PerformClick();
                else
                    SetStatus(reviewCount.Text);
                return true;
            case Keys.Escape when scanning is not null:
                scanning.Cancel();
                return true;
            case Keys.Escape when updateDownload is not null:
                updateDownload.Cancel();
                return true;
            default:
                return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    private void SetStatus(string text, string? announcement = null)
    {
        status.Text = text;
        announcement ??= text;
        operationLog?.Write(announcement);
        if (status.IsHandleCreated)
            status.AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.Other,
                AutomationNotificationProcessing.ImportantMostRecent, announcement);
    }

    private void SetReport(string text, bool focus = false, IReadOnlyList<string>? paths = null,
        IReadOnlyList<string>? notes = null)
    {
        ShowReportPane();
        report.Text = text;
        reportPaths = paths ?? [];
        extraNotes = notes ?? [];
        report.Select(0, 0);
        saveReport.Enabled = !busy;
        if (focus)
            report.Focus();
    }

    private void FocusReport()
    {
        ShowReportPane();
        report.Focus();
    }

    private void ShowReportPane()
    {
        if (report.Visible)
            return;
        reportHeight.SizeType = SizeType.Percent;
        reportHeight.Height = 34;
        reportCaption.Visible = report.Visible = true;
    }

    private void InvalidateScan()
    {
        if (plan is null)
            return;
        plan = null;
        excludedPaths.Clear();
        UpdateReview();
        SetStatus(UiText.T("Zmieniono zakres. Naciśnij F5, aby odświeżyć podgląd.",
            "The scope changed. Press F5 to refresh the preview."));
    }

    private void StartWork(string message, bool canCancel = false, bool determinate = false)
    {
        busy = true;
        UpdateReview();
        workGeneration++;
        loggedActivity = null;
        loggedProgress = -10;
        logError = null;
        try { operationLog = new OperationLog(DiagnosticsFolder); }
        catch (Exception ex) when (CleanupPaths.IsFileError(ex)) { logError = ex.Message; }
        UpdateNavigation();
        SetStatus(message);
        progressBar.Style = determinate ? ProgressBarStyle.Continuous : ProgressBarStyle.Marquee;
        progressBar.Value = 0;
        progressLabel.Text = message;
        progressBar.Visible = progressLabel.Visible = true;
        saveReport.Enabled = false;
        showReports.Enabled = false;
        showDiagnostics.Enabled = false;
        if (canCancel)
        {
            tabs.SelectedTab = filesPage;
            foreach (CheckBox box in categories.Values)
                box.Enabled = false;
            emptyFolders.Enabled = false;
            days.Enabled = analyze.Enabled = clean.Enabled = showFiles.Enabled = selectCategories.Enabled = clearCategories.Enabled = false;
            windowsPage.Enabled = false;
            cancel.Enabled = true;
            cancel.Focus();
        }
        else
        {
            FocusReport();
            tabs.Enabled = false;
        }
    }

    private void FinishWork()
    {
        busy = false;
        tabs.Enabled = windowsPage.Enabled = true;
        foreach (CheckBox box in categories.Values)
            box.Enabled = true;
        emptyFolders.Enabled = true;
        days.Enabled = analyze.Enabled = selectCategories.Enabled = clearCategories.Enabled = true;
        UpdateReview();
        cancel.Enabled = false;
        saveReport.Enabled = report.TextLength > 0;
        showReports.Enabled = true;
        showDiagnostics.Enabled = true;
        progressBar.Visible = progressLabel.Visible = false;
        UpdateNavigation();
    }

    private void ShowProgress(CleanupProgress progress)
    {
        if (!busy)
            return;
        progressBar.Maximum = Math.Max(progress.Total, 1);
        progressBar.Value = Math.Min(progress.Done, progressBar.Maximum);
        int percent = progress.Total == 0 ? 0 : (int)(100L * progress.Done / progress.Total);
        progressLabel.Text = $"{percent}% ({progress.Done:N0}/{progress.Total:N0}) — {progress.Activity}";
        RecordProgress(progress.Activity, percent);
    }

    private void RecordProgress(string activity, int percent)
    {
        if (activity == loggedActivity && percent >= loggedProgress && percent < loggedProgress + 10)
            return;
        loggedActivity = activity;
        loggedProgress = percent;
        operationLog?.Write($"{activity}: {percent}%");
    }

    private IProgress<int> DismProgress()
    {
        int generation = workGeneration;
        return new Progress<int>(value =>
        {
            if (!busy || generation != workGeneration)
                return;
            progressBar.Style = ProgressBarStyle.Continuous;
            progressBar.Maximum = 100;
            progressBar.Value = value;
            progressLabel.Text = $"DISM — {value}%";
            RecordProgress("DISM", value);
        });
    }

    private async Task Scan()
    {
        if (busy)
            return;
        var selected = CleanupCatalog.Categories.Where(category => IsAvailable(category) && categories[category.Id].Checked)
            .Select(category => category.Id).ToHashSet(StringComparer.Ordinal);
        if (selected.Count == 0)
        {
            SetStatus(UiText.T("Zaznacz co najmniej jedną kategorię.", "Select at least one category."));
            SetReport(status.Text, true);
            return;
        }

        using OperationLease? lease = EnterOperation();
        if (lease is null)
            return;
        int age = (int)days.Value;
        bool includeEmpty = emptyFolders.Checked;
        plan = null;
        excludedPaths.Clear();
        using var source = new CancellationTokenSource();
        scanning = source;
        StartWork(UiText.T("Trwa analiza plików… Escape anuluje skanowanie.", "Scanning files… Press Escape to cancel."), true, true);
        operationLog?.Write($"Categories: {string.Join(", ", selected.Order(StringComparer.Ordinal))} | Minimum age: {age} | Empty folders: {includeEmpty}");
        SetReport(status.Text);
        try
        {
            var progress = new Progress<CleanupProgress>(ShowProgress);
            plan = await Task.Run(() => engine.Scan(selected, age, source.Token, progress, includeEmpty));
            if (source.IsCancellationRequested)
                plan = null;
            DescribeScan(selected);
        }
        catch (OperationCanceledException)
        {
            DescribeScan(selected);
        }
        catch (Exception ex) when (IsOperationError(ex))
        {
            operationLog?.Write(ex.ToString());
            SetStatus(UiText.T("Analiza zakończona błędem.", "The scan failed."));
            SetReport($"{status.Text} {ex.Message}");
        }
        finally
        {
            scanning = null;
            FinishWork();
            if (plan is not null)
                tabs.SelectedTab = reviewPage;
            CompleteDiagnostics(persist: true);
            (showFiles.Enabled ? showFiles : (Control)report).Focus();
        }
    }

    private void DescribeScan(HashSet<string> selected)
    {
        if (plan is null)
        {
            SetStatus(T("Analizę anulowano.", "The scan was canceled."));
            SetReport(status.Text);
            return;
        }
        int folderCount = plan.Candidates.Count(item => item.Directory);
        int fileCount = plan.Candidates.Count - folderCount;
        string estimate = FormatSize(plan.Candidates.Where(item => !item.Directory).Sum(file => file.Stamp.Size));
        string summary = T($"Analiza gotowa. Pliki: {fileCount:N0}. Puste foldery: {folderCount:N0}. Łączny rozmiar plików: {estimate}. Uwagi: {plan.NoteCount:N0}.",
            $"Scan complete. Files: {fileCount:N0}. Empty folders: {folderCount:N0}. Total file size: {estimate}. Notes: {plan.NoteCount:N0}.");
        string warning = WarningSummary(plan.Warnings);
        string detailedSummary = $"{summary} {warning}".TrimEnd();
        SetStatus(summary, detailedSummary);
        StringBuilder text = new(detailedSummary);
        AppendLines(text, T("Pominięcia i powody", "Skipped items and reasons"), plan.Notes.Take(120).ToArray(), plan.NoteCount);
        text.AppendLine().AppendLine().AppendLine(T("Wybrane kategorie", "Selected categories"));
        var counts = plan.Candidates.ToLookup(file => file.Category.Id);
        foreach (CleanupCategory category in CleanupCatalog.Categories.Where(category => selected.Contains(category.Id)))
            text.AppendLine(CategoryLine(category, counts[category.Id]));
        var largestFirst = plan.Candidates.OrderBy(item => item.Directory).ThenByDescending(item => item.Stamp.Size).ToArray();
        AppendLines(text, T("Rozmiary i ścieżki pozycji do czyszczenia", "Sizes and paths of items to clean"),
            largestFirst.Take(250).Select(ItemLine).ToArray(), plan.Candidates.Count);
        AppendLines(text, T("Sprawdzone lokalizacje", "Locations scanned"), plan.Roots, plan.Roots.Count);
        SetReport(text.ToString(), paths: largestFirst.Skip(250).Select(ItemLine).ToArray(),
            notes: plan.Notes.Skip(120).ToArray());
    }

    private async Task Clean()
    {
        if (busy || plan is not { Candidates.Count: > 0 } snapshot)
            return;
        if (excludedPaths.Count > 0)
            snapshot = snapshot with { Candidates = snapshot.Candidates.Where(item => !excludedPaths.Contains(item.Path)).ToArray() };
        if (snapshot.Candidates.Count == 0)
            return;
        using OperationLease? lease = EnterOperation();
        if (lease is null)
            return;
        int folderCount = snapshot.Candidates.Count(item => item.Directory);
        int fileCount = snapshot.Candidates.Count - folderCount;
        string sizeToRemove = FormatSize(snapshot.Candidates.Where(item => !item.Directory).Sum(item => item.Stamp.Size));
        string[] groups = snapshot.Candidates.Select(item => Get(item.Category.Label)).Distinct().ToArray();
        string[] paths = snapshot.Candidates.Select(item => Path.GetDirectoryName(item.Path) ?? item.Path)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        string categoriesText = ShortList(groups);
        string locations = ShortList(paths);
        if (!Confirm(T($"Trwale usunąć zaznaczone pozycje? Pliki: {fileCount:N0}. Puste foldery: {folderCount:N0}. Rozmiar plików: {sizeToRemove}.",
                $"Permanently remove the selected items? Files: {fileCount:N0}. Empty folders: {folderCount:N0}. File size: {sizeToRemove}.")
            + Environment.NewLine + T($"Kategorie: {categoriesText}.", $"Categories: {categoriesText}.")
            + Environment.NewLine + T($"Foldery zawierające wybrane pozycje: {locations}.",
                $"Folders containing the selected items: {locations}.")
            + Environment.NewLine + T("Pełne ścieżki są w oknie Listy plików i rozmiarów. Raport poda powód każdego pominięcia.",
                "Open List of files and sizes for full paths. The report lists each skipped item and its reason.")))
            return;
        plan = null;
        excludedPaths.Clear();
        await RunWork(T("Czyszczenie wybranych plików", "Cleaning selected files"), async () =>
        {
            var progress = new Progress<CleanupProgress>(ShowProgress);
            CleanupResult result = await Task.Run(() => engine.Clean(snapshot, progress));
            string size = FormatSize(result.Bytes);
            int files = result.Count - result.DirectoryCount;
            string summary = T($"Usunięto {result.Count:N0} z {snapshot.Candidates.Count:N0} pozycji. Pliki: {files:N0}. Foldery: {result.DirectoryCount:N0}. Rozmiar plików: {size}. Uwagi: {result.NoteCount:N0}.",
                $"Removed {result.Count:N0} of {snapshot.Candidates.Count:N0} items. Files: {files:N0}. Folders: {result.DirectoryCount:N0}. File size: {size}. Notes: {result.NoteCount:N0}.");
            string warning = WarningSummary(result.Warnings);
            var text = new StringBuilder($"{summary} {warning}".TrimEnd());
            text.AppendLine().AppendLine(T("Restart po czyszczeniu plików: niewymagany.", "Restart after file cleanup: not required."));
            AppendLines(text, T("Pominięcia i powody", "Skipped items and reasons"), result.Notes.Take(120).ToArray(), result.NoteCount);
            if (result.Count > 0)
            {
                text.AppendLine().AppendLine(T("Usunięte pliki i foldery według kategorii", "Removed files and folders by category"));
                foreach (var group in result.Removed.GroupBy(item => item.Category))
                    text.AppendLine(CategoryLine(group.Key, group));
            }
            AppendLines(text, T("Rozmiary i ścieżki usuniętych pozycji", "Sizes and paths of removed items"),
                result.Removed.Take(250).Select(ItemLine).ToArray(), result.Count);
            reportPaths = result.Removed.Skip(250).Select(ItemLine).ToArray();
            extraNotes = result.Notes.Skip(120).ToArray();
            return text.ToString();
        }, persist: true, determinate: true);
    }

    private static string ShortList(string[] values)
    {
        string summary = string.Join(", ", values.Take(2).Select(value => value.Length > 120 ? $"{value[..57]}…{value[^57..]}" : value));
        if (values.Length > 2)
            summary += T($" oraz {values.Length - 2:N0} więcej", $" and {values.Length - 2:N0} more");
        return summary;
    }

    private async Task RestorePoints()
    {
        if (busy)
            return;
        await RunWork(T("Odczyt punktów przywracania", "Reading restore points"), async () =>
        {
            RestorePoint[] points = await SystemTools.ListRestorePoints();
            if (points.Length == 0)
                return T("Windows nie zgłasza zapisanych punktów przywracania.", "Windows reports no saved restore points.");
            using var dialog = new RestoreDialog(points, preferences.Theme);
            if (dialog.ShowDialog(this) != DialogResult.OK)
                return T($"Wykryto {points.Length} punktów przywracania. Zamknięto wybór.",
                    $"Found {points.Length} restore points. The selection was closed.");
            SetStatus(T("Windows usuwa wybrane punkty przywracania…", "Windows is removing selected restore points…"));
            return await SystemTools.RemoveRestorePoints(dialog.Selection) + Environment.NewLine +
                T("Restart po usuwaniu punktów: niewymagany.", "Restart after removing restore points: not required.");
        }, persist: true);
    }

    private async Task DismWizard()
    {
        if (busy)
            return;
        using OperationLease? lease = EnterOperation();
        if (lease is null)
            return;

        DismPreview? preview = null;
        await RunWork(T("Analiza magazynu WinSxS", "Analyzing the WinSxS component store"), async () =>
        {
            CommandResult result = await SystemTools.Dism(false, DismProgress());
            string details = DescribeCommand(result, null);
            if (result.Code == 0)
                preview = DismPreview.Parse(result.Output);
            return preview is null ? details : preview.Summary() + Environment.NewLine + Environment.NewLine + details;
        }, persist: true);
        if (preview is null)
            return;

        string summary = preview.Summary();
        bool pendingRestart = SystemTools.HasPendingRestart();
        bool canClean = preview.OfferCleanup && !pendingRestart;
        string notice = pendingRestart
            ? T("Windows czeka na restart. Po ponownym uruchomieniu wykonaj analizę jeszcze raz.",
                "Windows is waiting for a restart. Run the analysis again after restarting.")
            : canClean
                ? T("Czy uruchomić czyszczenie zastąpionych składników?", "Clean superseded components now?")
                : T("Analiza DISM nie wskazała składników do czyszczenia.", "The DISM analysis found no cleanup to run.");
        using var prompt = new ThemedPrompt(T("Wynik analizy WinSxS", "WinSxS analysis result"),
            summary + Environment.NewLine + Environment.NewLine + notice, preferences.Theme,
            canClean ? T("&Wyczyść WinSxS", "&Clean WinSxS") : null);
        if (prompt.ShowDialog(this) != DialogResult.Yes)
            return;
        await RunWork(T("Czyszczenie magazynu WinSxS", "Cleaning the WinSxS component store"), async () =>
        {
            long before = SystemTools.SystemFreeSpace();
            return DescribeCommand(await SystemTools.Dism(true, DismProgress()), before,
                T("DISM zakończył czyszczenie magazynu WinSxS.", "DISM finished cleaning the WinSxS component store."));
        }, persist: true);
    }

    private async Task DiskCleanupWizard()
    {
        if (busy)
            return;
        using OperationLease? lease = EnterOperation();
        if (lease is null)
            return;
        DiskPlan? plan = null;
        await RunWork(T("Analiza plików systemowych", "Analyzing system files"), async () =>
        {
            plan = await DiskCleanupTools.Scan(new Progress<CleanupProgress>(ShowProgress));
            string summary = T($"Analiza plików systemowych gotowa. Kategorie: {plan.Items.Count:N0}.",
                $"System file analysis complete. Categories: {plan.Items.Count:N0}.");
            StringBuilder details = new($"{summary} {WarningSummary(plan.Notes)}".TrimEnd());
            details.AppendLine();
            foreach (DiskItem item in plan.Items)
                details.AppendLine($"{item.Category.Name} — " +
                    (item.Bytes is long size ? FormatSize(size) : T("rozmiar nieznany", "size unavailable")));
            AppendLines(details, T("Uwagi", "Notes"), plan.Notes, plan.Notes.Count);
            return details.ToString();
        }, persist: true, determinate: true);
        if (plan is null || !plan.Items.Any(item => item.Bytes != 0))
        {
            if (plan is not null)
            {
                using var empty = new ThemedPrompt(T("Pliki systemowe", "System files"),
                    T("Windows nie wskazał plików do czyszczenia w sprawdzonych kategoriach. Szczegóły są w raporcie.",
                        "Windows found no files to clean in the scanned categories. See the report for details."),
                    preferences.Theme);
                empty.ShowDialog(this);
            }
            return;
        }

        using var dialog = new DiskCleanupDialog(plan, preferences.Theme, FormatSize, preferences.ShowDescriptions);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Selected is not { Length: > 0 } selected)
            return;
        string estimate = FormatSize(selected.Sum(item => item.Bytes ?? 0));
        int unknown = selected.Count(item => item.Bytes is null);
        string categoryNames = ShortList(selected.Select(item => item.Category.Name).ToArray());
        string volume = Path.GetPathRoot(Environment.SystemDirectory) ?? Environment.SystemDirectory;
        if (!Confirm(T($"Uruchomić Oczyszczanie dysku na {volume} dla {selected.Length:N0} kategorii? {categoryNames}.",
                $"Run Windows Disk Cleanup on {volume} for {selected.Length:N0} categories? {categoryNames}.")
            + Environment.NewLine + T($"Szacunek Windows: {estimate}. Kategorie bez wyceny: {unknown:N0}.",
                $"Windows estimate: {estimate}. Categories without estimates: {unknown:N0}.")))
            return;
        await RunWork(T("Czyszczenie plików systemowych", "Cleaning system files"), async () =>
        {
            long before = SystemTools.SystemFreeSpace();
            DiskCleanupResult result = await DiskCleanupTools.Clean(selected, new Progress<CleanupProgress>(ShowProgress));
            string summary = T($"Oczyszczanie dysku. Wykonano {result.Completed.Count:N0} z {selected.Length:N0} kategorii.",
                $"Windows Disk Cleanup. Completed {result.Completed.Count:N0} of {selected.Length:N0} categories.");
            var report = new StringBuilder($"{summary} {WarningSummary(result.Warnings)}".TrimEnd());
            report.AppendLine().AppendLine(SpaceChange(before)).AppendLine(RestartStatus());
            AppendLines(report, T("Pominięcia i powody", "Skipped items and reasons"), result.Warnings, result.Warnings.Count);
            AppendLines(report, T("Wyniki kategorii", "Category results"), result.Completed, result.Completed.Count);
            return report.ToString();
        }, persist: true, determinate: true);
    }

    private async Task RunWork(string title, Func<Task<string>> operation, bool persist = false, bool determinate = false)
    {
        if (busy)
            return;
        using OperationLease? lease = EnterOperation();
        if (lease is null)
            return;
        StartWork(T($"{title} — trwa operacja.", $"{title} — in progress."), determinate: determinate);
        SetReport(status.Text);
        try
        {
            string result = await operation();
            SetStatus(result.Split('\n')[0].TrimEnd('\r'));
            SetReport(result, paths: reportPaths, notes: extraNotes);
        }
        catch (Exception ex) when (IsOperationError(ex))
        {
            operationLog?.Write(ex.ToString());
            SetStatus(T($"{title} — błąd.", $"{title} — error."));
            SetReport($"{status.Text}{Environment.NewLine}{ex.Message}");
        }
        finally
        {
            FinishWork();
            CompleteDiagnostics(persist);
            report.Focus();
        }
    }

    private OperationLease? EnterOperation()
    {
        try
        {
            OperationLease? lease = OperationLease.TryEnter();
            if (lease is not null)
                return lease;
            SetStatus(T("Inne okno Sprzątaczki już pracuje. Poczekaj na wynik.", "Another Sprzątaczka window is working. Wait for it to finish."));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or WaitHandleCannotBeOpenedException or IOException)
        {
            SetStatus(T("Brak dostępu do blokady czyszczenia Windows.", "Access to the Windows cleanup lock was denied."));
        }
        return null;
    }

    private static string DescribeCommand(CommandResult result, long? before, string? success = null)
    {
        string summary = result.Code switch
        {
            0 => success ?? T("Narzędzie Windows zakończyło operację.", "The Windows tool finished."),
            3010 => T("Narzędzie zakończyło operację. Windows wymaga ponownego uruchomienia.",
                "The tool finished. Windows needs to restart."),
            _ => T($"Narzędzie Windows zwróciło błąd {result.Code} (0x{result.Code:X8}).",
                $"The Windows tool returned error {result.Code} (0x{result.Code:X8}).")
        };
        var text = new StringBuilder(summary);
        text.AppendLine();
        text.AppendLine(RestartStatus(result.Code == 3010));
        if (before is long baseline)
            text.AppendLine(SpaceChange(baseline));
        if (result.Output.Length > 0)
            text.AppendLine().AppendLine(result.Output);
        return text.ToString();
    }

    private static string RestartStatus(bool requested = false) => requested || SystemTools.HasPendingRestart()
        ? T("Restart: Windows zgłasza oczekujące ponowne uruchomienie.", "Restart: Windows reports a pending restart.")
        : T("Restart: Windows nie zgłasza oczekującego ponownego uruchomienia.", "Restart: Windows reports no pending restart.");

    private static string SpaceChange(long before)
    {
        long change = SystemTools.SystemFreeSpace() - before;
        string delta = (change < 0 ? "−" : change > 0 ? "+" : "") + FormatSize(Math.Abs(change));
        return T($"Bilans całego dysku systemowego w trakcie operacji: {delta}. Obejmuje także pracę innych procesów.",
            $"Overall change in system drive free space during the operation: {delta}. This includes activity from other processes.");
    }

    private void SaveReport()
    {
        if (report.TextLength == 0)
            return;
        string name = $"raport-{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}.txt";
        Launch(() => WriteReport(Path.Combine(portableFolder, name)),
            T($"Zapisano obok programu plik {name}.", $"Saved {name} beside the program."));
    }

    private string ReportsFolder => Path.Combine(portableFolder, "raporty");
    private string DiagnosticsFolder => Path.Combine(portableFolder, "diagnostyka");

    private void CompleteDiagnostics(bool persist)
    {
        if (persist)
            PersistReport();
        operationLog?.Dispose();
        string? failure = operationLog?.Error ?? logError;
        operationLog = null;
        if (failure is not null)
        {
            report.AppendText(Environment.NewLine +
                T("Nie zapisano całego logu diagnostycznego. ", "The full diagnostic log could not be saved. ") + failure);
            report.Select(0, 0);
        }
    }

    private void PersistReport()
    {
        try
        {
            Directory.CreateDirectory(ReportsFolder);
            string name = $"raport-{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}-{Guid.NewGuid():N}.txt";
            WriteReport(Path.Combine(ReportsFolder, name));
            operationLog?.Write($"Report: {name}");
        }
        catch (Exception ex) when (IsOperationError(ex))
        {
            operationLog?.Write(ex.ToString());
            SetStatus($"{status.Text} " + T("Zapis raportu nie powiódł się.", "Could not save the report."));
            report.AppendText(Environment.NewLine + T("Zapis obok programu: ", "Saving beside the program: ") + ex.Message);
            report.Select(0, 0);
        }
    }

    private void WriteReport(string path)
    {
        using var file = new FileStream(path, FileMode.CreateNew);
        using var writer = new StreamWriter(file, new UTF8Encoding(true));
        writer.WriteLine(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
        writer.WriteLine(report.Text);
        WriteExtra(reportPaths, T("Ciąg dalszy listy pozycji", "Additional items"));
        WriteExtra(extraNotes, T("Ciąg dalszy uwag", "Additional notes"));

        void WriteExtra(IReadOnlyList<string> values, string title)
        {
            if (values.Count == 0)
                return;
            writer.WriteLine(title);
            foreach (string entry in values)
                writer.WriteLine(entry);
        }
    }

    private void OpenDocumentation() => Launch(() =>
    {
        string file = Path.Combine(portableFolder, "DOKUMENTACJA.md");
        if (!File.Exists(file))
            throw new FileNotFoundException(T("Brakuje pliku DOKUMENTACJA.md obok programu.", "DOKUMENTACJA.md is missing beside the program."));
        SystemTools.OpenDocument(file);
    }, T("Otwarto dokumentację.", "Opened the documentation."));

    private void Launch(Action action, string message)
    {
        if (busy)
            return;
        try
        {
            action();
            SetStatus(message);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { SetStatus(T("Uruchomienie anulowane.", "Launch canceled.")); }
        catch (Exception ex) when (IsOperationError(ex))
        {
            SetStatus(T("Operacja zakończona błędem.", "The operation failed."));
            SetReport($"{status.Text} {ex.Message}", true);
        }
    }

    private bool Confirm(string message)
    {
        using var prompt = new ThemedPrompt(Text, message, preferences.Theme, T("&Tak", "&Yes"));
        return prompt.ShowDialog(this) == DialogResult.Yes;
    }

    private static bool IsOperationError(Exception ex) => CleanupPaths.IsFileError(ex) ||
        ex is InvalidOperationException or System.Security.SecurityException or System.Text.Json.JsonException
            or DllNotFoundException or EntryPointNotFoundException or ExternalException;

    private static void AppendLines(StringBuilder text, string section, IReadOnlyList<string> lines, int total)
    {
        if (lines.Count == 0)
            return;
        text.AppendLine().AppendLine().AppendLine(section);
        foreach (string line in lines)
            text.AppendLine(line);
        if (total > lines.Count)
            text.AppendLine(T($"… oraz {total - lines.Count:N0} kolejnych pozycji.",
                $"… and {total - lines.Count:N0} more items."));
    }
}
