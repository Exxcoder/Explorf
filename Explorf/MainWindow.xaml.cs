using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace Explorf
{
    public class FolderModel : INotifyPropertyChanged
    {
        private bool _isSelected = true;
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    OnPropertyChanged();
                }
            }
        }

        public string Name { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
        }
    }

    public partial class MainWindow : Window
    {
        public ObservableCollection<FolderModel> FolderList { get; set; } = new ObservableCollection<FolderModel>();

        private WindowStateConfig _windowState = new WindowStateConfig();

        // ---------- Win32 API для работы с окнами Explorer ----------
        private const uint WM_COMMAND = 0x0111;
        private const int ID_NEW_TAB = 0x0000A21B; // Системная команда создания вкладки в Explorer Windows 11
        private const int SW_RESTORE = 9;

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        public MainWindow()
        {
            InitializeComponent();

            try
            {
                Icon = new BitmapImage(new Uri("pack://application:,,,/appoh.ico"));
            }
            catch { }

            FolderListView.ItemsSource = FolderList;

            Loaded += Window_Loaded;
            Closing += Window_Closing;
        }

        // ---------- Жизненный цикл окна ----------
        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _windowState = WindowStateConfig.Load();
            RestoreWindowState();

            FolderList.Clear();
            if (_windowState.Folders.Count > 0)
            {
                foreach (var f in _windowState.Folders)
                {
                    FolderList.Add(new FolderModel
                    {
                        Name = f.Name,
                        Path = f.Path,
                        IsSelected = f.IsSelected
                    });
                }
            }
            else
            {
                FolderList.Add(new FolderModel { Name = "Проекты C#", Path = @"C:\Dev\Projects" });
                FolderList.Add(new FolderModel { Name = "Загрузки", Path = @"C:\Users\Public\Downloads" });
            }
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            SaveWindowState();
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                try { DragMove(); }
                catch (InvalidOperationException) { }
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
            => WindowState = WindowState.Minimized;

        // ---------- Сохранение / восстановление окна ----------
        private void RestoreWindowState()
        {
            if (_windowState.Width >= MinWidth) Width = _windowState.Width;
            if (_windowState.Height >= MinHeight) Height = _windowState.Height;

            if (!double.IsNaN(_windowState.Left) && !double.IsNaN(_windowState.Top))
            {
                double left = _windowState.Left;
                double top = _windowState.Top;

                double vLeft = SystemParameters.VirtualScreenLeft;
                double vTop = SystemParameters.VirtualScreenTop;
                double vRight = vLeft + SystemParameters.VirtualScreenWidth;
                double vBottom = vTop + SystemParameters.VirtualScreenHeight;

                bool onScreen =
                    left + Width > vLeft + 40 &&
                    top + Height > vTop + 40 &&
                    left < vRight - 40 &&
                    top < vBottom - 40;

                if (onScreen)
                {
                    WindowStartupLocation = WindowStartupLocation.Manual;
                    Left = left;
                    Top = top;
                }
            }

            if (_windowState.IsMaximized)
                WindowState = WindowState.Maximized;
        }

        private void SaveWindowState()
        {
            if (WindowState == WindowState.Maximized)
            {
                _windowState.IsMaximized = true;
                var rb = RestoreBounds;
                _windowState.Left = rb.Left;
                _windowState.Top = rb.Top;
                _windowState.Width = rb.Width;
                _windowState.Height = rb.Height;
            }
            else
            {
                _windowState.IsMaximized = false;
                _windowState.Left = Left;
                _windowState.Top = Top;
                _windowState.Width = Width;
                _windowState.Height = Height;
            }

            SaveFoldersOnly();
            _windowState.Save();
        }

        private void SaveFoldersOnly()
        {
            _windowState.Folders.Clear();
            foreach (FolderModel f in FolderList)
            {
                if (f == null) continue;
                _windowState.Folders.Add(new FolderEntry
                {
                    Name = f.Name,
                    Path = f.Path,
                    IsSelected = f.IsSelected
                });
            }
        }

        private void SaveFoldersOnlyAndSave()
        {
            SaveFoldersOnly();
            _windowState.Save();
        }

        // ---------- Перемещение элементов вверх / вниз ----------
        private void BtnMoveUp_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is FolderModel item)
            {
                int index = FolderList.IndexOf(item);
                if (index > 0)
                {
                    FolderList.Move(index, index - 1);
                    SaveFoldersOnlyAndSave();
                }
            }
        }

        private void BtnMoveDown_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is FolderModel item)
            {
                int index = FolderList.IndexOf(item);
                if (index >= 0 && index < FolderList.Count - 1)
                {
                    FolderList.Move(index, index + 1);
                    SaveFoldersOnlyAndSave();
                }
            }
        }

        // ---------- Добавление: буфер обмена ----------
        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            if (!Clipboard.ContainsText())
            {
                MessageBox.Show("Буфер обмена пуст. Скопируйте путь к папке и повторите.",
                                "Explorf", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var raw = Clipboard.GetText();

            var lines = raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

            if (lines.Length == 0)
            {
                MessageBox.Show("В буфере нет текста с путём.",
                                "Explorf", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            int added = 0;
            foreach (var line in lines)
            {
                string path = line.Trim().Trim('"');
                if (!string.IsNullOrWhiteSpace(path) && AddFolderByPath(path))
                    added++;
            }

            if (added == 0)
            {
                MessageBox.Show("Ничего не добавлено: путь не найден или уже в списке.",
                                "Explorf", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                SaveFoldersOnlyAndSave();
            }
        }

        // ---------- Добавление: диалог выбора папки ----------
        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Выберите папку для добавления",
                ShowNewFolderButton = true
            })
            {
                var result = dialog.ShowDialog();
                if (result == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
                {
                    if (AddFolderByPath(dialog.SelectedPath))
                        SaveFoldersOnlyAndSave();
                }
            }
        }

        // ---------- Общая логика добавления ----------
        private bool AddFolderByPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            path = path.Trim().Trim('"');

            if (!Directory.Exists(path)) return false;

            foreach (FolderModel item in FolderList)
            {
                if (item != null && string.Equals(item.Path, path, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            string name = System.IO.Path.GetFileName(path.TrimEnd('\\', '/'));
            if (string.IsNullOrEmpty(name)) name = path;

            FolderList.Add(new FolderModel { Name = name, Path = path });
            return true;
        }

        // ---------- Выбрать все / Снять все ----------
        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            if (FolderList.Count == 0) return;

            bool anyUnchecked = false;
            foreach (var f in FolderList)
            {
                if (!f.IsSelected)
                {
                    anyUnchecked = true;
                    break;
                }
            }

            bool targetState = anyUnchecked;
            foreach (var f in FolderList)
            {
                f.IsSelected = targetState;
            }

            SaveFoldersOnlyAndSave();
        }

        // ---------- Удаление ----------
        private void BtnRemove_Click(object sender, RoutedEventArgs e)
        {
            for (int i = FolderList.Count - 1; i >= 0; i--)
            {
                if (FolderList[i].IsSelected)
                {
                    FolderList.RemoveAt(i);
                }
            }

            SaveFoldersOnlyAndSave();
        }

        // ---------- Открытие папок (в одном новом окне с вкладками для Windows 11) ----------
        private async void BtnOpen_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button != null) button.IsEnabled = false;

            try
            {
                await OpenFoldersAsync();
            }
            finally
            {
                if (button != null) button.IsEnabled = true;
            }
        }

        private async Task OpenFoldersAsync()
        {
            var selectedFolders = new List<string>();
            foreach (FolderModel f in FolderList)
            {
                if (f != null && f.IsSelected && !string.IsNullOrWhiteSpace(f.Path) && Directory.Exists(f.Path))
                {
                    string fullPath = System.IO.Path.GetFullPath(f.Path);
                    bool alreadyAdded = false;
                    foreach (string existing in selectedFolders)
                    {
                        if (string.Equals(existing, fullPath, StringComparison.OrdinalIgnoreCase))
                        {
                            alreadyAdded = true;
                            break;
                        }
                    }

                    if (!alreadyAdded)
                    {
                        selectedFolders.Add(fullPath);
                    }
                }
            }

            if (selectedFolders.Count == 0)
            {
                MessageBox.Show("Нет отмеченных существующих папок для открытия.",
                                "Explorf", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string[] foldersToOpen = selectedFolders.ToArray();

            // Если выбрана всего 1 папка — обычное открытие
            if (foldersToOpen.Length == 1)
            {
                Process.Start("explorer.exe", "\"" + foldersToOpen[0] + "\"");
                return;
            }

            // Несколько папок: открываем в одном новом окне с вкладками
            await OpenInTabbedWindowAsync(foldersToOpen);
        }

        private async Task OpenInTabbedWindowAsync(string[] folders)
        {
            List<IntPtr> beforeWindows = GetAllExplorerWindows();

            Process.Start("explorer.exe", "\"" + folders[0] + "\"");

            IntPtr targetHwnd = IntPtr.Zero;
            for (int i = 0; i < 40; i++)
            {
                await Task.Delay(100);
                List<IntPtr> currentWindows = GetAllExplorerWindows();
                for (int c = 0; c < currentWindows.Count; c++)
                {
                    IntPtr candidate = currentWindows[c];
                    if (!beforeWindows.Contains(candidate))
                    {
                        targetHwnd = candidate;
                        break;
                    }
                }

                if (targetHwnd != IntPtr.Zero)
                    break;
            }

            if (targetHwnd == IntPtr.Zero)
            {
                List<IntPtr> current = GetAllExplorerWindows();
                if (current.Count > 0)
                {
                    targetHwnd = current[current.Count - 1];
                }
            }

            if (targetHwnd == IntPtr.Zero) return;

            ShowWindow(targetHwnd, SW_RESTORE);
            SetForegroundWindow(targetHwnd);
            await Task.Delay(500);

            Type shellType = Type.GetTypeFromProgID("Shell.Application");
            dynamic shell = (shellType != null) ? Activator.CreateInstance(shellType) : null;

            for (int k = 1; k < folders.Length; k++)
            {
                string targetFolder = folders[k];

                List<dynamic> beforeTabs = (shell != null) ? GetTabsForWindow(shell.Windows(), targetHwnd.ToInt64()) : new List<dynamic>();
                List<IntPtr> beforeIds = new List<IntPtr>();
                for (int b = 0; b < beforeTabs.Count; b++)
                {
                    IntPtr unk = GetComIdentity(beforeTabs[b]);
                    if (unk != IntPtr.Zero) beforeIds.Add(unk);
                }

                PostMessage(targetHwnd, WM_COMMAND, (IntPtr)ID_NEW_TAB, IntPtr.Zero);

                dynamic newTab = null;
                if (shell != null)
                {
                    for (int attempt = 0; attempt < 30; attempt++)
                    {
                        await Task.Delay(100);
                        List<dynamic> currentTabs = GetTabsForWindow(shell.Windows(), targetHwnd.ToInt64());

                        for (int cur = 0; cur < currentTabs.Count; cur++)
                        {
                            IntPtr unk = GetComIdentity(currentTabs[cur]);
                            if (unk != IntPtr.Zero && !beforeIds.Contains(unk))
                            {
                                newTab = currentTabs[cur];
                                break;
                            }
                        }

                        if (newTab == null && currentTabs.Count > beforeTabs.Count)
                        {
                            newTab = currentTabs[currentTabs.Count - 1];
                        }

                        if (newTab != null) break;
                    }
                }

                if (newTab != null)
                {
                    NavigateTab(newTab, targetFolder);
                    await Task.Delay(200);
                }
            }

            ShowWindow(targetHwnd, SW_RESTORE);
            SetForegroundWindow(targetHwnd);
        }

        // ---------- Вспомогательные методы Win32 / COM ----------
        private static List<IntPtr> GetAllExplorerWindows()
        {
            var list = new List<IntPtr>();
            IntPtr h = IntPtr.Zero;
            while ((h = FindWindowEx(IntPtr.Zero, h, "CabinetWClass", null)) != IntPtr.Zero)
            {
                list.Add(h);
            }
            return list;
        }

        private static List<dynamic> GetTabsForWindow(dynamic shellWindows, long targetHwnd)
        {
            var list = new List<dynamic>();
            if (shellWindows == null) return list;

            try
            {
                int count = shellWindows.Count;
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        dynamic w = shellWindows.Item(i);
                        if (w != null && Convert.ToInt64(w.HWND) == targetHwnd)
                        {
                            list.Add(w);
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return list;
        }

        private static IntPtr GetComIdentity(object comObj)
        {
            if (comObj == null) return IntPtr.Zero;
            try
            {
                IntPtr pUnk = Marshal.GetIUnknownForObject(comObj);
                Marshal.Release(pUnk);
                return pUnk;
            }
            catch
            {
                return IntPtr.Zero;
            }
        }

        private static void NavigateTab(dynamic tab, string path)
        {
            try
            {
                tab.Navigate2(path);
            }
            catch
            {
                try
                {
                    tab.Navigate(path);
                }
                catch
                {
                    try
                    {
                        string uri = new Uri(path).AbsoluteUri;
                        tab.Navigate2(uri);
                    }
                    catch { }
                }
            }
        }
    }
}