using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TraySysMonitor
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
#if ICON_PREVIEW
            if (args.Length > 0 && args[0] == "--dump-icons")
            {
                TrayIconRenderer.DumpPreviews(Path.Combine(Path.GetTempPath(), "TraySysMonitor-preview"));
                return;
            }
#endif

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += OnThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

            bool created;
            using (Mutex mutex = new Mutex(true, @"Local\TraySysMonitor.SingleInstance", out created))
            {
                if (!created)
                {
                    return;
                }

                Application.Run(new TrayContext());
            }
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            Logger.Write("Exceção na thread de UI: " + e.Exception);
            try
            {
                MessageBox.Show(
                    "O TraySysMonitor encontrou um erro inesperado, mas continuará em execução.\n\n" + e.Exception.Message,
                    "TraySysMonitor",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            catch
            {
            }
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Logger.Write("Exceção não tratada: " + e.ExceptionObject);
        }
    }

    internal static class Logger
    {
        private static readonly object Sync = new object();
        private const long MaxBytes = 256 * 1024;

        public static void Write(string message)
        {
            try
            {
                lock (Sync)
                {
                    string directory = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "TraySysMonitor");
                    Directory.CreateDirectory(directory);
                    string path = Path.Combine(directory, "error.log");

                    FileInfo info = new FileInfo(path);
                    if (info.Exists && info.Length > MaxBytes)
                    {
                        string old = path + ".old";
                        if (File.Exists(old))
                        {
                            File.Delete(old);
                        }
                        File.Move(path, old);
                    }

                    File.AppendAllText(
                        path,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "  " + message + Environment.NewLine);
                }
            }
            catch
            {
                // Logging must never take the app down.
            }
        }
    }

    internal sealed class TrayContext : ApplicationContext
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string SettingsKeyPath = @"Software\TraySysMonitor";
        private const string AppName = "TraySysMonitor";
        private const string TempQuery = "SELECT HighPrecisionTemperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation";
        private const int TempMaxAgeMs = 30000;
        private const int TrimIntervalMs = 600000;
        private const int TrimWarmupMs = 30000;

        private readonly NotifyIcon _tray;
        private readonly ContextMenuStrip _menu;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly Thread _tempThread;
        private readonly ManualResetEvent _stopEvent = new ManualResetEvent(false);
        private ToolStripMenuItem _modeItem;
        private ToolStripMenuItem _autoStartItem;

        private Icon _currentIcon;
        private volatile int _tempC = int.MinValue;
        private volatile int _lastTempTick;
        private int _tempFailures;
        private int _cpuPercent;
        private ulong _prevIdle;
        private ulong _prevKernel;
        private ulong _prevUser;
        private bool _cpuInitialized;
        private bool _showCpuDigits;
        private string _lastIconKey;
        private string _lastTooltip;
        private int _iconSize;
        private readonly int _startTick = Environment.TickCount;
        private int _lastTrimTick;
        private bool _trimmed;

        public TrayContext()
        {
            _showCpuDigits = ReadShowCpuDigits();
            RepairAutoStartPath();

            _menu = new ContextMenuStrip();
            BuildMenu();

            _tray = new NotifyIcon();
            _tray.ContextMenuStrip = _menu;

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 2000;
            _timer.Tick += OnTick;

            RefreshAll(true);
            _tray.Visible = true;

            _tempThread = new Thread(TemperatureLoop);
            _tempThread.IsBackground = true;
            _tempThread.Name = "Temperatura";
            _tempThread.Start();

            _timer.Start();
        }

        private void BuildMenu()
        {
            _modeItem = new ToolStripMenuItem("Mostrar &CPU em destaque");
            _modeItem.Checked = _showCpuDigits;
            _modeItem.Click += OnToggleMode;
            _menu.Items.Add(_modeItem);

            _autoStartItem = new ToolStripMenuItem("Iniciar com o &Windows");
            _autoStartItem.Checked = IsAutoStartEnabled();
            _autoStartItem.Click += OnToggleAutoStart;
            _menu.Items.Add(_autoStartItem);

            _menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem exit = new ToolStripMenuItem("&Sair");
            exit.Click += OnExit;
            _menu.Items.Add(exit);
        }

        private void OnTick(object sender, EventArgs e)
        {
            try
            {
                int cpu = ComputeCpuUsage();
                if (cpu >= 0)
                {
                    _cpuPercent = cpu;
                }
                RefreshAll(false);
                TrimMemoryIfDue();
            }
            catch (Exception ex)
            {
                Logger.Write("Falha ao atualizar o ícone: " + ex);
            }
        }

        private void TrimMemoryIfDue()
        {
            int now = Environment.TickCount;
            if (unchecked(now - _startTick) < TrimWarmupMs
                || (_trimmed && unchecked(now - _lastTrimTick) < TrimIntervalMs))
            {
                return;
            }

            _trimmed = true;
            _lastTrimTick = now;
            try
            {
                EmptyWorkingSet(GetCurrentProcess());
            }
            catch
            {
            }
        }

        private void RefreshAll(bool force)
        {
            int temp;
            bool fresh;
            SnapshotTemperature(out temp, out fresh);
            UpdateIcon(force, _cpuPercent, temp, fresh);
            UpdateTooltip(_cpuPercent, temp, fresh);
        }

        private void SnapshotTemperature(out int temp, out bool fresh)
        {
            temp = _tempC;
            fresh = temp != int.MinValue
                && unchecked(Environment.TickCount - _lastTempTick) < TempMaxAgeMs;
            if (!fresh)
            {
                temp = int.MinValue;
            }
        }

        private int ComputeCpuUsage()
        {
            FileTime idle;
            FileTime kernel;
            FileTime user;
            if (!GetSystemTimes(out idle, out kernel, out user))
            {
                return -1;
            }

            ulong idleTicks = ToUInt64(idle);
            ulong kernelTicks = ToUInt64(kernel);
            ulong userTicks = ToUInt64(user);

            if (!_cpuInitialized)
            {
                _prevIdle = idleTicks;
                _prevKernel = kernelTicks;
                _prevUser = userTicks;
                _cpuInitialized = true;
                return -1;
            }

            ulong idleDelta = idleTicks - _prevIdle;
            ulong kernelDelta = kernelTicks - _prevKernel;
            ulong userDelta = userTicks - _prevUser;

            _prevIdle = idleTicks;
            _prevKernel = kernelTicks;
            _prevUser = userTicks;

            ulong total = kernelDelta + userDelta;
            if (total == 0)
            {
                return 0;
            }

            int usage = (int)Math.Round((total - idleDelta) * 100.0 / total);
            if (usage < 0)
            {
                usage = 0;
            }
            if (usage > 100)
            {
                usage = 100;
            }
            return usage;
        }

        private void TemperatureLoop()
        {
            ManagementObjectSearcher searcher = null;
            try
            {
                if (_stopEvent.WaitOne(2500))
                {
                    return;
                }

                while (true)
                {
                    try
                    {
                        if (searcher == null)
                        {
                            searcher = new ManagementObjectSearcher(TempQuery);
                        }

                        int hottest = ReadHottestTemperature(searcher);
                        if (hottest != int.MinValue)
                        {
                            _tempC = hottest;
                            _lastTempTick = Environment.TickCount;
                            if (_tempFailures > 0)
                            {
                                Logger.Write("Temperatura voltou a responder após " + _tempFailures + " falha(s).");
                                _tempFailures = 0;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _tempFailures++;
                        bool expected = ex is ManagementException
                            || ex is COMException
                            || ex is UnauthorizedAccessException;
                        if (!expected || _tempFailures == 1 || _tempFailures % 60 == 0)
                        {
                            Logger.Write("Falha ao ler temperatura (" + _tempFailures + "x): " + ex);
                        }

                        if (searcher != null)
                        {
                            try
                            {
                                searcher.Dispose();
                            }
                            catch
                            {
                            }
                            searcher = null;
                        }
                    }

                    if (_stopEvent.WaitOne(10000))
                    {
                        return;
                    }
                }
            }
            finally
            {
                if (searcher != null)
                {
                    searcher.Dispose();
                }
            }
        }

        private static int ReadHottestTemperature(ManagementObjectSearcher searcher)
        {
            int hottest = int.MinValue;
            using (ManagementObjectCollection items = searcher.Get())
            {
                foreach (ManagementBaseObject item in items)
                {
                    try
                    {
                        object raw = item["HighPrecisionTemperature"];
                        if (raw != null)
                        {
                            long tenthKelvin = Convert.ToInt64(raw, CultureInfo.InvariantCulture);
                            if (tenthKelvin > 0)
                            {
                                int celsius = (int)Math.Round(tenthKelvin / 10.0 - 273.15);
                                if (celsius >= -20 && celsius <= 120 && celsius > hottest)
                                {
                                    hottest = celsius;
                                }
                            }
                        }
                    }
                    finally
                    {
                        item.Dispose();
                    }
                }
            }
            return hottest;
        }

        private void UpdateIcon(bool force, int cpu, int temp, bool hasTemp)
        {
            if (_iconSize <= 0)
            {
                _iconSize = SystemInformation.SmallIconSize.Width;
            }

            int shown = _showCpuDigits
                ? Math.Min(99, cpu)
                : (hasTemp ? Math.Min(99, Math.Max(0, temp)) : -1);
            int secondary = _showCpuDigits ? (hasTemp ? temp : -1000) : cpu;
            int bucket = secondary / 5;
            string key = string.Format(
                CultureInfo.InvariantCulture,
                "{0}|{1}|{2}|{3}",
                _iconSize,
                _showCpuDigits ? 1 : 0,
                shown,
                bucket);

            if (!force && key == _lastIconKey)
            {
                return;
            }

            using (Bitmap bitmap = TrayIconRenderer.Render(_iconSize, _showCpuDigits, cpu, temp, hasTemp))
            {
                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (Icon temporary = Icon.FromHandle(handle))
                    {
                        Icon clone = (Icon)temporary.Clone();
                        try
                        {
                            Icon old = _currentIcon;
                            _tray.Icon = clone;
                            _currentIcon = clone;
                            _lastIconKey = key;
                            if (old != null)
                            {
                                old.Dispose();
                            }
                        }
                        catch
                        {
                            clone.Dispose();
                            throw;
                        }
                    }
                }
                finally
                {
                    DestroyIcon(handle);
                }
            }
        }

        private void UpdateTooltip(int cpu, int temp, bool hasTemp)
        {
            string text = string.Format(
                CultureInfo.InvariantCulture,
                "CPU {0}%  |  Temp {1}",
                cpu,
                hasTemp ? temp + "°C" : "--");

            if (text.Length > 63)
            {
                text = text.Substring(0, 63);
            }

            if (text != _lastTooltip)
            {
                _tray.Text = text;
                _lastTooltip = text;
            }
        }

        private void OnToggleMode(object sender, EventArgs e)
        {
            try
            {
                _showCpuDigits = !_showCpuDigits;
                _modeItem.Checked = _showCpuDigits;
                SaveShowCpuDigits(_showCpuDigits);
                RefreshAll(true);
            }
            catch (Exception ex)
            {
                Logger.Write("Falha ao alternar o modo de exibição: " + ex);
            }
        }

        private void OnToggleAutoStart(object sender, EventArgs e)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    if (key == null)
                    {
                        return;
                    }

                    if (IsAutoStartEnabled())
                    {
                        key.DeleteValue(AppName, false);
                    }
                    else
                    {
                        key.SetValue(AppName, ExpectedRunValue());
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Write("Falha ao alterar inicialização automática: " + ex);
                MessageBox.Show(
                    "Não foi possível alterar a inicialização automática: " + ex.Message,
                    AppName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            finally
            {
                _autoStartItem.Checked = IsAutoStartEnabled();
            }
        }

        private void OnExit(object sender, EventArgs e)
        {
            _timer.Stop();
            _stopEvent.Set();
            if (_tempThread != null && _tempThread.IsAlive)
            {
                _tempThread.Join(1500);
            }

            _tray.Visible = false;
            _tray.Dispose();
            _menu.Dispose();
            if (_currentIcon != null)
            {
                _currentIcon.Dispose();
                _currentIcon = null;
            }
            _timer.Dispose();
            _stopEvent.Dispose();
            ExitThread();
        }

        private static string ExpectedRunValue()
        {
            return "\"" + Application.ExecutablePath + "\"";
        }

        private static bool ReadShowCpuDigits()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SettingsKeyPath, false))
                {
                    if (key == null)
                    {
                        return false;
                    }

                    object value = key.GetValue("ShowCpuDigits");
                    return value is int && (int)value != 0;
                }
            }
            catch (Exception ex)
            {
                Logger.Write("Falha ao ler configuração: " + ex);
                return false;
            }
        }

        private static void SaveShowCpuDigits(bool value)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsKeyPath))
            {
                if (key != null)
                {
                    key.SetValue("ShowCpuDigits", value ? 1 : 0, RegistryValueKind.DWord);
                }
            }
        }

        private static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null)
                    {
                        return false;
                    }

                    object value = key.GetValue(AppName);
                    return value != null
                        && string.Equals(value.ToString(), ExpectedRunValue(), StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception ex)
            {
                Logger.Write("Falha ao ler inicialização automática: " + ex);
                return false;
            }
        }

        private static void RepairAutoStartPath()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null)
                    {
                        return;
                    }

                    object value = key.GetValue(AppName);
                    if (value == null)
                    {
                        return;
                    }

                    string expected = ExpectedRunValue();
                    if (!string.Equals(value.ToString(), expected, StringComparison.OrdinalIgnoreCase))
                    {
                        key.SetValue(AppName, expected);
                        Logger.Write("Caminho da inicialização automática corrigido.");
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Write("Falha ao corrigir inicialização automática: " + ex);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FileTime
        {
            public uint Low;
            public uint High;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out FileTime idleTime, out FileTime kernelTime, out FileTime userTime);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr handle);

        [DllImport("psapi.dll", SetLastError = true)]
        private static extern bool EmptyWorkingSet(IntPtr process);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        private static ulong ToUInt64(FileTime value)
        {
            return ((ulong)value.High << 32) | value.Low;
        }
    }

    internal static class TrayIconRenderer
    {
        public static Bitmap Render(int size, bool cpuDigits, int cpu, int temp, bool hasTemp)
        {
            if (size < 12)
            {
                size = 12;
            }

            bool light = IsLightTaskbar();
            bool highContrast = SystemInformation.HighContrast;

            Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.Transparent);
                graphics.SmoothingMode = SmoothingMode.None;
                graphics.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
                graphics.CompositingQuality = CompositingQuality.HighSpeed;

                int barHeight = Math.Max(2, size / 8);
                int barY = size - barHeight - 1;

                int primary = cpuDigits
                    ? Clamp(cpu, 0, 99)
                    : (hasTemp ? Clamp(temp, 0, 99) : -1);
                Color primaryColor = highContrast
                    ? (light ? Color.Black : Color.White)
                    : (cpuDigits ? CpuColor(cpu, light) : TempColor(temp, hasTemp, light));

                float fontSize = Math.Max(8f, (float)Math.Round(size * 12.0 / 16.0));
                using (Font font = new Font("Tahoma", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                using (StringFormat format = StringFormat.GenericTypographic)
                using (SolidBrush brush = new SolidBrush(primaryColor))
                {
                    string text = primary < 0 ? "--" : primary.ToString(CultureInfo.InvariantCulture);
                    SizeF measured = graphics.MeasureString(text, font, 1000, format);
                    float x = (size - measured.Width) / 2f;
                    float y = (barY - measured.Height) / 2f;
                    if (y < 0)
                    {
                        y = 0;
                    }
                    graphics.DrawString(text, font, brush, x, y, format);
                }

                int percent = cpuDigits ? TempPercent(temp, hasTemp) : Clamp(cpu, 0, 100);
                using (SolidBrush track = new SolidBrush(light ? Color.FromArgb(160, 120, 120, 120) : Color.FromArgb(150, 110, 110, 110)))
                {
                    graphics.FillRectangle(track, 1, barY, size - 2, barHeight);
                }

                int fill = (int)Math.Round((size - 2) * percent / 100.0);
                if (fill > 0)
                {
                    Color barColor = highContrast
                        ? (light ? Color.Black : Color.White)
                        : (cpuDigits ? TempColor(temp, hasTemp, light) : CpuColor(cpu, light));
                    using (SolidBrush bar = new SolidBrush(barColor))
                    {
                        graphics.FillRectangle(bar, 1, barY, fill, barHeight);
                    }
                }
            }

            return bitmap;
        }

#if ICON_PREVIEW
        public static void DumpPreviews(string directory)
        {
            Directory.CreateDirectory(directory);
            int[] sizes = new int[] { 16, 20, 24, 32 };
            int[][] samples = new int[][]
            {
                new int[] { 12, 49 },
                new int[] { 87, 92 },
                new int[] { 100, 100 },
                new int[] { 99, 100 },
                new int[] { 100, 99 },
                new int[] { 0, -1 },
                new int[] { 0, 0 },
                new int[] { 50, 0 },
                new int[] { 99, 65 }
            };

            foreach (int size in sizes)
            {
                foreach (int[] sample in samples)
                {
                    int cpu = sample[0];
                    int temp = sample[1];
                    bool hasTemp = temp >= 0;
                    using (Bitmap tempIcon = Render(size, false, cpu, temp, hasTemp))
                    {
                        tempIcon.Save(
                            Path.Combine(directory, string.Format(CultureInfo.InvariantCulture, "temp-{0}-cpu{1}-t{2}.png", size, cpu, temp)),
                            ImageFormat.Png);
                    }
                    using (Bitmap cpuIcon = Render(size, true, cpu, temp, hasTemp))
                    {
                        cpuIcon.Save(
                            Path.Combine(directory, string.Format(CultureInfo.InvariantCulture, "cpu-{0}-cpu{1}-t{2}.png", size, cpu, temp)),
                            ImageFormat.Png);
                    }
                }
            }
        }
#endif

        private static bool IsLightTaskbar()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    false))
                {
                    if (key != null)
                    {
                        object value = key.GetValue("SystemUsesLightTheme");
                        if (value is int)
                        {
                            return (int)value != 0;
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static Color TempColor(int temp, bool hasTemp, bool light)
        {
            if (!hasTemp)
            {
                return light ? Color.FromArgb(255, 90, 90, 90) : Color.FromArgb(255, 170, 170, 170);
            }
            if (temp >= 80)
            {
                return light ? Color.FromArgb(255, 190, 0, 0) : Color.FromArgb(255, 255, 70, 70);
            }
            if (temp >= 65)
            {
                return light ? Color.FromArgb(255, 190, 95, 0) : Color.FromArgb(255, 255, 170, 40);
            }
            return light ? Color.FromArgb(255, 0, 130, 60) : Color.FromArgb(255, 90, 220, 130);
        }

        private static Color CpuColor(int cpu, bool light)
        {
            if (cpu >= 80)
            {
                return light ? Color.FromArgb(255, 190, 0, 0) : Color.FromArgb(255, 255, 70, 70);
            }
            if (cpu >= 50)
            {
                return light ? Color.FromArgb(255, 190, 95, 0) : Color.FromArgb(255, 255, 170, 40);
            }
            return light ? Color.FromArgb(255, 0, 130, 60) : Color.FromArgb(255, 90, 220, 130);
        }

        private static int TempPercent(int temp, bool hasTemp)
        {
            if (!hasTemp)
            {
                return 0;
            }
            return Clamp((temp - 30) * 100 / 70, 0, 100);
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min)
            {
                return min;
            }
            if (value > max)
            {
                return max;
            }
            return value;
        }
    }
}
