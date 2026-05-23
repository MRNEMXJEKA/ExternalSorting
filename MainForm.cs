using System.Drawing.Drawing2D;
using System.Text;
using ExternalSorting.Services;
using ExternalSorting.Sorters;

namespace ExternalSorting;

public class MainForm : Form
{
    private readonly FileGenerator _fileGenerator = new();
    private readonly FileSortValidator _validator = new();
    private readonly SortedFileExporter _exporter = new();
    private readonly TempFileManager _tempFileManager = new(AppSettings.TempDir);
    private readonly List<IExternalSorter> _sorters;
    private readonly List<SortStatistics> _results = new();

    private NumericUpDown _countInput = null!;
    private Button _generateButton = null!;
    private Button _naturalButton = null!;
    private Button _balancedButton = null!;
    private Button _polyphaseButton = null!;
    private Button _verifyButton = null!;
    private Button _exportButton = null!;
    private Button _sampleButton = null!;
    private Button _clearButton = null!;
    private ComboBox _sampleFileSelector = null!;
    private TextBox _logBox = null!;
    private DataGridView _resultsGrid = null!;
    private ListBox _sampleList = null!;
    private Panel _chartPanel = null!;
    private Label _statusLabel = null!;

    public MainForm()
    {
        _sorters =
        [
            new NaturalMergeSorter(AppSettings.TempDir),
            new BalancedMultiwayMergeSorter(AppSettings.TempDir),
            new PolyphaseMergeSorter(AppSettings.TempDir)
        ];

        Console.OutputEncoding = Encoding.UTF8;
        Console.SetOut(new ControlTextWriter(AppendLog));

        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Зовнішнє упорядкування масивів";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1120, 720);
        Size = new Size(1240, 780);
        Font = new Font("Segoe UI", 10F);

        TableLayoutPanel root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            Padding = new Padding(14),
            BackColor = Color.FromArgb(247, 249, 252)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 330));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 116));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        Controls.Add(root);

        TableLayoutPanel header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 1
        };
        header.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(header, 0, 0);
        root.SetColumnSpan(header, 2);

        Label title = new Label
        {
            Text = "Зовнішнє упорядкування масивів",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 18F),
            TextAlign = ContentAlignment.MiddleLeft
        };
        header.Controls.Add(title, 0, 0);

        Label description = new Label
        {
            Text = "Цей застосунок дозволяє виконувати зовнішнє упорядкування великих масивів цілих чисел, що зберігаються у файлі, з використанням методів природного злиття, збалансованого багатошляхового злиття та багатофазного сортування.",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(72, 78, 88),
            TextAlign = ContentAlignment.TopLeft
        };
        header.Controls.Add(description, 0, 1);

        GroupBox controlBox = new GroupBox
        {
            Text = "Керування",
            Dock = DockStyle.Fill,
            Padding = new Padding(12)
        };
        root.Controls.Add(controlBox, 0, 1);

        TableLayoutPanel controls = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 12
        };
        controls.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        controls.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        for (int i = 2; i < 10; i++) controls.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        controls.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        controls.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        controls.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        controls.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        controlBox.Controls.Add(controls);

        controls.Controls.Add(new Label { Text = "Кількість елементів", Dock = DockStyle.Fill }, 0, 0);
        _countInput = new NumericUpDown
        {
            Minimum = AppSettings.MinCount,
            Maximum = AppSettings.MaxCount,
            Value = AppSettings.MinCount,
            Increment = 1_000_000,
            ThousandsSeparator = true,
            Dock = DockStyle.Fill
        };
        controls.Controls.Add(_countInput, 0, 1);

        _generateButton = CreateButton("Згенерувати input.bin", GenerateFileAsync);
        _naturalButton = CreateButton("Природне злиття", () => RunSortAsync(_sorters[0]));
        _balancedButton = CreateButton("Багатошляхове злиття", () => RunSortAsync(_sorters[1]));
        _polyphaseButton = CreateButton("Багатофазне сортування", () => RunSortAsync(_sorters[2]));
        _verifyButton = CreateButton("Перевірити sorted.bin", VerifyOutputFile);
        _exportButton = CreateButton("Експортувати у sorted.txt", ExportSortedFile);
        _sampleButton = CreateButton("Показати початок і кінець", ShowSample);
        _clearButton = CreateButton("Очистити результати", ClearResultFiles);

        controls.Controls.Add(_generateButton, 0, 2);
        controls.Controls.Add(_naturalButton, 0, 3);
        controls.Controls.Add(_balancedButton, 0, 4);
        controls.Controls.Add(_polyphaseButton, 0, 5);
        controls.Controls.Add(_verifyButton, 0, 6);
        controls.Controls.Add(_exportButton, 0, 7);
        controls.Controls.Add(_sampleButton, 0, 8);
        controls.Controls.Add(_clearButton, 0, 9);

        controls.Controls.Add(new Label { Text = "Файл для перегляду", Dock = DockStyle.Fill }, 0, 10);
        _sampleFileSelector = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _sampleFileSelector.Items.Add(AppSettings.InputFile);
        _sampleFileSelector.Items.Add(AppSettings.OutputFile);
        _sampleFileSelector.SelectedIndex = 0;
        controls.Controls.Add(_sampleFileSelector, 0, 11);

        Label info = new Label
        {
            Text = $"Діапазон: {AppSettings.MinCount:N0} - {AppSettings.MaxCount:N0}\nРобочий формат: .bin\nТекстовий експорт: sorted.txt",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(72, 78, 88)
        };
        controls.Controls.Add(info, 0, 13);

        TabControl tabs = new TabControl { Dock = DockStyle.Fill };
        root.Controls.Add(tabs, 1, 1);

        TabPage logPage = new TabPage("Журнал");
        _logBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Consolas", 10F),
            BackColor = Color.White
        };
        logPage.Controls.Add(_logBox);
        tabs.TabPages.Add(logPage);

        TabPage resultsPage = new TabPage("Результати");
        TableLayoutPanel resultsLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2 };
        resultsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 35));
        resultsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 65));
        resultsPage.Controls.Add(resultsLayout);

        _resultsGrid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White,
            RowHeadersVisible = false
        };
        _resultsGrid.Columns.Add("Method", "Метод");
        _resultsGrid.Columns.Add("Time", "Час, с");
        _resultsGrid.Columns.Add("Passes", "Проходи/фази");
        _resultsGrid.Columns.Add("TempFiles", "Тимчасові файли");
        _resultsGrid.Columns.Add("Status", "Перевірка");
        _resultsGrid.Columns["Time"]!.ValueType = typeof(double);
        _resultsGrid.Columns["Time"]!.DefaultCellStyle.Format = "F2";
        _resultsGrid.Columns["Passes"]!.ValueType = typeof(int);
        _resultsGrid.Columns["TempFiles"]!.ValueType = typeof(int);
        resultsLayout.Controls.Add(_resultsGrid, 0, 0);

        _chartPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        _chartPanel.Paint += DrawTimeChart;
        resultsLayout.Controls.Add(_chartPanel, 0, 1);
        tabs.TabPages.Add(resultsPage);

        TabPage samplePage = new TabPage("Перегляд файлу");
        _sampleList = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = new Font("Consolas", 10F)
        };
        samplePage.Controls.Add(_sampleList);
        tabs.TabPages.Add(samplePage);

        _statusLabel = new Label
        {
            Text = "Готово",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(72, 78, 88),
            TextAlign = ContentAlignment.MiddleLeft
        };
        root.Controls.Add(_statusLabel, 0, 2);
        root.SetColumnSpan(_statusLabel, 2);
    }

    private Button CreateButton(string text, Func<Task> action)
    {
        Button button = CreateButtonBase(text);
        button.Click += async (_, _) => await action();
        return button;
    }

    private Button CreateButton(string text, Action action)
    {
        Button button = CreateButtonBase(text);
        button.Click += (_, _) => action();
        return button;
    }

    private static Button CreateButtonBase(string text)
    {
        return new Button
        {
            Text = text,
            Dock = DockStyle.Fill,
            Height = 38,
            FlatStyle = FlatStyle.System
        };
    }

    private async Task GenerateFileAsync()
    {
        int count = (int)_countInput.Value;

        // Генерація великого файлу виконується поза UI-потоком, щоб форма не зависала.
        await RunLongOperationAsync("Генерація файлу...", () =>
        {
            _fileGenerator.Generate(AppSettings.InputFile, count);
            DeleteOldResultFiles();
        });
    }

    private async Task RunSortAsync(IExternalSorter sorter)
    {
        if (!File.Exists(AppSettings.InputFile))
        {
            MessageBox.Show($"Спочатку згенеруйте файл {AppSettings.InputFile}.", "Файл не знайдено",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        await RunLongOperationAsync($"Виконується: {sorter.Name}", () =>
        {
            // Кожне сортування починається з очищення тимчасової папки.
            _tempFileManager.Recreate();
            SortStatistics statistics = sorter.Sort(AppSettings.InputFile, AppSettings.OutputFile);
            statistics.IsSorted = _validator.IsSorted(AppSettings.OutputFile);

            // Елементи інтерфейсу оновлюються через BeginInvoke, бо сортування
            // виконується у фоновому потоці.
            BeginInvoke(() =>
            {
                AddResult(statistics);
                AppendLog(statistics.IsSorted ? "Перевірка: файл відсортовано." : "Перевірка: помилка сортування.");
            });
        });
    }

    private async Task RunLongOperationAsync(string status, Action action)
    {
        SetBusy(true, status);

        try
        {
            // Тривалі файлові операції переносяться у робочий потік.
            await Task.Run(action);
            SetStatus("Готово");
        }
        catch (Exception ex)
        {
            AppendLog($"Помилка: {ex.Message}");
            MessageBox.Show(ex.Message, "Помилка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            SetStatus("Помилка виконання");
        }
        finally
        {
            SetBusy(false, _statusLabel.Text);
        }
    }

    private void VerifyOutputFile()
    {
        if (!File.Exists(AppSettings.OutputFile))
        {
            MessageBox.Show($"Файл {AppSettings.OutputFile} не знайдено. Спочатку виконайте сортування.",
                "Файл не знайдено", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        bool sorted = _validator.IsSorted(AppSettings.OutputFile);
        string message = sorted ? "Файл відсортовано." : "Файл не відсортовано.";
        AppendLog(message);
        MessageBox.Show(message, "Перевірка", MessageBoxButtons.OK,
            sorted ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    private void ExportSortedFile()
    {
        if (!File.Exists(AppSettings.OutputFile))
        {
            MessageBox.Show($"Файл {AppSettings.OutputFile} не знайдено. Спочатку виконайте сортування.",
                "Файл не знайдено", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _exporter.ExportBinaryToText(AppSettings.OutputFile, AppSettings.TextOutputFile);
        AppendLog($"Файл експортовано у {Path.GetFullPath(AppSettings.TextOutputFile)}");
        MessageBox.Show($"Файл експортовано у {AppSettings.TextOutputFile}.", "Експорт",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ShowSample()
    {
        string fileName = _sampleFileSelector.SelectedItem?.ToString() ?? AppSettings.InputFile;

        if (!File.Exists(fileName))
        {
            MessageBox.Show("Файл для перегляду не знайдено.", "Файл не знайдено",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _sampleList.Items.Clear();
        _sampleList.Items.Add($"Файл: {Path.GetFullPath(fileName)}");
        _sampleList.Items.Add("");

        List<int> first = new List<int>();
        Queue<int> last = new Queue<int>();

        using BinaryReader reader = new BinaryReader(File.Open(fileName, FileMode.Open));

        // Зберігаємо перші 20 значень і чергу з останніх 20 значень.
        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            int value = reader.ReadInt32();

            if (first.Count < 20)
            {
                first.Add(value);
            }

            last.Enqueue(value);
            if (last.Count > 20)
            {
                last.Dequeue();
            }
        }

        _sampleList.Items.Add("Перші 20 чисел:");
        _sampleList.Items.Add(string.Join(" ", first));
        _sampleList.Items.Add("");
        _sampleList.Items.Add("Останні 20 чисел:");
        _sampleList.Items.Add(string.Join(" ", last));
    }

    private void ClearResultFiles()
    {
        DeleteOldResultFiles();
        if (Directory.Exists(AppSettings.TempDir))
        {
            Directory.Delete(AppSettings.TempDir, true);
        }

        _results.Clear();
        _resultsGrid.Rows.Clear();
        _sampleList.Items.Clear();
        _chartPanel.Invalidate();
        AppendLog("Результати та тимчасові файли очищено.");
    }

    private void AddResult(SortStatistics statistics)
    {
        _results.Add(statistics);

        const int MaxResultRows = 50;

        while (_results.Count > MaxResultRows)
        {
            _results.RemoveAt(0);
            _resultsGrid.Rows.RemoveAt(0);
        }

        // Одна й та сама статистика виводиться в таблицю та на графік.
        _resultsGrid.Rows.Add(
            statistics.MethodName,
            statistics.ElapsedTime.TotalSeconds,
            statistics.PassCount,
            statistics.TempFileCount,
            statistics.IsSorted ? "Файл відсортовано" : "Помилка");

        _chartPanel.Invalidate();
    }

    private void DrawTimeChart(object? sender, PaintEventArgs e)
    {
        Graphics graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(Color.White);

        Rectangle area = _chartPanel.ClientRectangle;
        if (_results.Count == 0)
        {
            TextRenderer.DrawText(graphics, "Після сортування тут зʼявиться графік часу виконання.",
                Font, area, Color.FromArgb(100, 105, 115), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        const int MaxChartBars = 12;
        List<SortStatistics> chartResults = _results.TakeLast(MaxChartBars).ToList();

        int left = 86;
        int bottom = area.Height - 88;
        int top = 76;
        int barTop = top + 34;
        int right = area.Width - 40;
        double maxSeconds = Math.Max(0.01, chartResults.Max(r => r.ElapsedTime.TotalSeconds) * 1.12);
        int plotWidth = Math.Max(1, right - left);
        int slotWidth = plotWidth / chartResults.Count;
        int barWidth = Math.Clamp((int)(slotWidth * 0.55), 42, 170);

        // Графік будується вручну, щоб не підключати зовнішні бібліотеки.
        using Font titleFont = new Font("Segoe UI Semibold", 10F);
        using Font labelFont = new Font("Segoe UI", 9F);
        TextRenderer.DrawText(graphics, "Порівняння часу виконання методів сортування",
            titleFont, new Rectangle(left, 8, right - left, 24), Color.FromArgb(35, 40, 50),
            TextFormatFlags.HorizontalCenter);

        using Pen axisPen = new Pen(Color.FromArgb(120, 125, 135));
        graphics.DrawLine(axisPen, left, top, left, bottom);
        graphics.DrawLine(axisPen, left, bottom, right, bottom);

        using Pen gridPen = new Pen(Color.FromArgb(230, 233, 238));
        for (int i = 0; i <= 4; i++)
        {
            int y = bottom - (bottom - top) * i / 4;
            double value = maxSeconds * i / 4;
            graphics.DrawLine(gridPen, left, y, right, y);
            TextRenderer.DrawText(graphics, value.ToString("F1"),
                labelFont, new Rectangle(8, y - 12, left - 18, 24), Color.FromArgb(80, 86, 96),
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoClipping);
        }

        TextRenderer.DrawText(graphics, "Час, с",
            labelFont, new Rectangle(8, top - 38, left - 18, 28), Color.FromArgb(80, 86, 96),
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoClipping);
        TextRenderer.DrawText(graphics, "Метод сортування",
            labelFont, new Rectangle(left, area.Height - 38, right - left, 28), Color.FromArgb(80, 86, 96),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoClipping);

        for (int i = 0; i < chartResults.Count; i++)
        {
            SortStatistics result = chartResults[i];
            int height = (int)((bottom - barTop) * (result.ElapsedTime.TotalSeconds / maxSeconds));
            int slotLeft = left + i * slotWidth;
            int x = slotLeft + (slotWidth - barWidth) / 2;
            int y = bottom - height;
            Rectangle bar = new Rectangle(x, y, barWidth, height);

            using Brush brush = new SolidBrush(Color.FromArgb(56, 117, 246));
            graphics.FillRectangle(brush, bar);
            graphics.DrawRectangle(Pens.White, bar);

            string seconds = $"{result.ElapsedTime.TotalSeconds:F2} с";
            Rectangle valueLabel = new Rectangle(x - 16, Math.Max(top + 8, y - 30), barWidth + 32, 22);
            using Brush labelBackground = new SolidBrush(Color.White);
            graphics.FillRectangle(labelBackground, valueLabel);
            TextRenderer.DrawText(graphics, seconds, Font, valueLabel,
                Color.FromArgb(35, 40, 50), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoClipping);
            TextRenderer.DrawText(graphics, ShortMethodName(result.MethodName), Font,
                new Rectangle(x - 20, bottom + 8, barWidth + 40, 42), Color.FromArgb(55, 60, 70),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoClipping);
        }

        using Brush legendBrush = new SolidBrush(Color.FromArgb(56, 117, 246));
        int legendX = right - 190;
        int legendY = 14;
        graphics.FillRectangle(legendBrush, legendX, legendY + 5, 22, 10);
        TextRenderer.DrawText(graphics, "Час виконання", labelFont,
            new Rectangle(legendX + 28, legendY, 150, 22), Color.FromArgb(55, 60, 70),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
    }

    private static string ShortMethodName(string name)
    {
        if (name.Contains("природ", StringComparison.OrdinalIgnoreCase)) return "Природне";
        if (name.Contains("багатошлях", StringComparison.OrdinalIgnoreCase)) return "Багатошляхове";
        return "Багатофазне";
    }

    private void SetBusy(bool busy, string status)
    {
        SetStatus(status);

        foreach (Control control in new Control[]
        {
            _countInput, _sampleFileSelector, _generateButton, _naturalButton, _balancedButton, _polyphaseButton,
            _verifyButton, _exportButton, _sampleButton, _clearButton
        })
        {
            control.Enabled = !busy;
        }
    }

    private void SetStatus(string status)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => SetStatus(status));
            return;
        }

        _statusLabel.Text = status;
    }

    private void AppendLog(string text)
    {
        if (IsDisposed) return;

        if (InvokeRequired)
        {
            BeginInvoke(() => AppendLog(text));
            return;
        }

        _logBox.AppendText($"{DateTime.Now:HH:mm:ss}  {text}{Environment.NewLine}");
    }

    private static void DeleteOldResultFiles()
    {
        // Новий вхідний файл робить попередні результати сортування неактуальними.
        DeleteFileIfExists(AppSettings.OutputFile);
        DeleteFileIfExists(AppSettings.TextOutputFile);
    }

    private static void DeleteFileIfExists(string fileName)
    {
        if (File.Exists(fileName))
        {
            File.Delete(fileName);
        }
    }

    private sealed class ControlTextWriter : TextWriter
    {
        private readonly Action<string> _writeLine;
        private readonly StringBuilder _buffer = new();

        public ControlTextWriter(Action<string> writeLine)
        {
            _writeLine = writeLine;
        }

        public override Encoding Encoding => Encoding.UTF8;

        // Перенаправляє повідомлення Console.WriteLine із сортувальників у журнал GUI.
        public override void Write(char value)
        {
            if (value == '\n')
            {
                FlushBuffer();
                return;
            }

            if (value != '\r')
            {
                _buffer.Append(value);
            }
        }

        public override void WriteLine(string? value)
        {
            if (_buffer.Length > 0)
            {
                FlushBuffer();
            }

            if (!string.IsNullOrEmpty(value))
            {
                _writeLine(value);
            }
        }

        private void FlushBuffer()
        {
            if (_buffer.Length == 0) return;

            _writeLine(_buffer.ToString());
            _buffer.Clear();
        }
    }
}
