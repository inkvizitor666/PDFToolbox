using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Drawing.Imaging;

using PdfiumDoc = PdfiumViewer.PdfDocument;

namespace PdfToolbox
{
    public partial class MainWindow : Window
    {
        private readonly ObservableCollection<PageItem> _pages = new ObservableCollection<PageItem>();
        private Point _startPoint;
        private bool _dragging;

        private ListBoxItem _hintItem;
        private Point _dropPos;
        private static readonly Brush HintBrush =
            new SolidColorBrush(Color.FromArgb(70, 25, 118, 210));

        private bool _isDirty = false;
        private bool _isGridView = true;

        private readonly ItemsPanelTemplate _gridPanelTemplate;
        private readonly ItemsPanelTemplate _listPanelTemplate;
        private DataTemplate _gridTemplate;
        private DataTemplate _listTemplate;

        // ===== РАЗМЕР СТРАНИЦ (DependencyProperty для привязки в XAML) =====
        public static readonly DependencyProperty PageScaleProperty =
            DependencyProperty.Register(nameof(PageScale), typeof(double), typeof(MainWindow),
                new PropertyMetadata(1.0));

        public double PageScale
        {
            get => (double)GetValue(PageScaleProperty);
            set => SetValue(PageScaleProperty, value);
        }

        private readonly Stack<List<PageItem>> _undoStack = new Stack<List<PageItem>>();
        private readonly Stack<List<PageItem>> _redoStack = new Stack<List<PageItem>>();
        private const int MaxHistory = 60;

        public MainWindow()
        {
            InitializeComponent();
            PagesList.ItemsSource = _pages;
            _pages.CollectionChanged += Pages_CollectionChanged;
            string savedTheme = SettingsManager.LoadTheme();
            ThemeManager.Apply(savedTheme);
            UpdateCounter();

            _gridPanelTemplate = CreatePanelTemplate("WrapPanel");
            _listPanelTemplate = CreatePanelTemplate("StackPanel");
            _gridTemplate = (DataTemplate)PagesList.FindResource("GridTemplate");
            _listTemplate = (DataTemplate)PagesList.FindResource("ListTemplate");

            SetThemeComboBoxValue(savedTheme);

            int savedSize = SettingsManager.LoadPageSize();
            SizeSlider.Value = savedSize;
            SizeLabel.Text = savedSize + "%";
            PageScale = savedSize / 100.0;
        }

        // ===== РАЗМЕР СТРАНИЦ =====
        private void SizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) { int size = (int)e.NewValue; if (SizeLabel != null) SizeLabel.Text = size + "%"; PageScale = size / 100.0; SettingsManager.SavePageSize(size); }

        // ===== UNDO / REDO =====
        private void PushUndoState()
        {
            var snapshot = _pages.Select(p => p.Clone()).ToList();
            _undoStack.Push(snapshot);
            if (_undoStack.Count > MaxHistory)
            {
                var arr = _undoStack.ToArray();
                _undoStack.Clear();
                for (int i = Math.Min(arr.Length, MaxHistory) - 1; i >= 0; i--)
                    _undoStack.Push(arr[i]);
            }
            _redoStack.Clear();
        }

        private void RestoreFrom(List<PageItem> snapshot)
        {
            _pages.Clear();
            foreach (var p in snapshot) _pages.Add(p);
            MarkAsDirty();
        }

        private void Undo()
        {
            if (_undoStack.Count == 0) { StatusText.Text = "Нечего отменять."; return; }
            _redoStack.Push(_pages.Select(p => p.Clone()).ToList());
            RestoreFrom(_undoStack.Pop());
            StatusText.Text = "Отменено.";
        }

        private void Redo()
        {
            if (_redoStack.Count == 0) { StatusText.Text = "Нечего повторять."; return; }
            _undoStack.Push(_pages.Select(p => p.Clone()).ToList());
            RestoreFrom(_redoStack.Pop());
            StatusText.Text = "Повторено.";
        }

        private void UndoCommand_Executed(object sender, ExecutedRoutedEventArgs e) => Undo();
        private void RedoCommand_Executed(object sender, ExecutedRoutedEventArgs e) => Redo();
        private void Undo_Click(object sender, RoutedEventArgs e) => Undo();
        private void Redo_Click(object sender, RoutedEventArgs e) => Redo();

        // ===== ПОСЛЕДНЯЯ ПАПКА =====
        private void SetupDialog(FileDialog dlg)
        {
            string last = SettingsManager.LoadLastFolder();
            if (!string.IsNullOrEmpty(last) && Directory.Exists(last))
                dlg.InitialDirectory = last;
        }

        private void RememberFolder(string filePath)
        {
            try
            {
                string dir = Directory.Exists(filePath) ? filePath : Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    SettingsManager.SaveLastFolder(dir);
            }
            catch { }
        }

        // ===== СЧЁТЧИК =====
        private void Pages_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            UpdateCounter();
        }

        private void UpdateCounter()
        {
            int count = _pages.Count;
            CounterText.Text = count > 0 ? count + " стр." : "";
        }

        // ===== ТЕМЫ =====
        private void SetThemeComboBoxValue(string themeName)
        {
            foreach (ComboBoxItem item in ThemeComboBox.Items)
                if (item.Tag?.ToString() == themeName) { ThemeComboBox.SelectedItem = item; return; }
            ThemeComboBox.SelectedIndex = 0;
        }

        private void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ThemeComboBox.SelectedItem is ComboBoxItem selected && selected.Tag is string themeName)
            {
                ThemeManager.Apply(themeName);
                SettingsManager.SaveTheme(themeName);
            }
        }

        private ItemsPanelTemplate CreatePanelTemplate(string panelType)
        {
            var template = new ItemsPanelTemplate();
            var factory = new FrameworkElementFactory(
                panelType == "WrapPanel" ? typeof(WrapPanel) : typeof(StackPanel));
            if (panelType == "WrapPanel")
                factory.SetValue(WrapPanel.OrientationProperty, Orientation.Horizontal);
            template.VisualTree = factory;
            return template;
        }

        // ===== ПРОГРЕСС-БАР И ОТМЕНА =====
        private CancellationTokenSource _cancellationTokenSource;

        private void ShowProgress(string label)
        {
            _cancellationTokenSource?.Dispose();
            _cancellationTokenSource = new CancellationTokenSource();
            ProgressBorder.Visibility = Visibility.Visible;
            ProgressBar.Value = 0;
            ProgressText.Text = "0%";
            StatusText.Text = label;
            CancelButton.IsEnabled = true;
        }

        private void HideProgress()
        {
            ProgressBorder.Visibility = Visibility.Collapsed;
            _cancellationTokenSource?.Dispose();
            _cancellationTokenSource = null;
        }

        private CancellationToken CancellationToken =>
            _cancellationTokenSource?.Token ?? CancellationToken.None;

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            _cancellationTokenSource?.Cancel();
            CancelButton.IsEnabled = false;
            StatusText.Text = "Отмена...";
        }

        private Progress<int> CreateProgress()
        {
            return new Progress<int>(percent =>
            {
                ProgressBar.Value = percent;
                ProgressText.Text = percent + "%";
            });
        }

        /// <summary>
        /// Запускает долгую операцию в фоне с прогрессом и возможностью отмены.
        /// Возвращает true, если операция завершилась успешно.
        /// </summary>
        private async Task<bool> RunAsync(Action<IProgress<int>, CancellationToken> work, string label)
        {
            ShowProgress(label);
            var progress = CreateProgress();
            try
            {
                await Task.Run(() => work(progress, CancellationToken));
                return true;
            }
            catch (OperationCanceledException)
            {
                StatusText.Text = "Операция отменена.";
                return false;
            }
            catch (Exception ex)
            {
                StatusText.Text = "Ошибка: " + ex.Message;
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            finally
            {
                HideProgress();
            }
        }

        // ===== ГОРЯЧИЕ КЛАВИШИ =====
        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F1)
            {
                Help_Click(sender, e);
                e.Handled = true;
            }
        }

        private void SelectAll_Click(object sender, ExecutedRoutedEventArgs e)
        {
            PagesList.SelectAll();
        }

        // ===== СПРАВКА =====
        private void Help_Click(object sender, RoutedEventArgs e)
        {
            var helpWindow = new HelpWindow { Owner = this };
            helpWindow.ShowDialog();
        }

        // ===== ПРЕДУПРЕЖДЕНИЕ ПРИ ЗАКРЫТИИ =====
        private void MarkAsDirty()
        {
            _isDirty = true;
            Title = "PDF Toolbox *";
        }

        private void MarkAsClean()
        {
            _isDirty = false;
            Title = "PDF Toolbox";
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            if (_isDirty)
            {
                var result = MessageBox.Show(
                    "Есть несохранённые изменения. Сохранить перед выходом?",
                    "Подтверждение",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    e.Cancel = true;
                    Merge_Click(this, new RoutedEventArgs());
                }
                else if (result == MessageBoxResult.Cancel)
                {
                    e.Cancel = true;
                }
            }
        }

        // ===== ПЕРЕКЛЮЧЕНИЕ ВИДА =====
        private void ViewGrid_Click(object sender, RoutedEventArgs e)
        {
            if (!_isGridView)
            {
                _isGridView = true;
                PagesList.ItemsPanel = _gridPanelTemplate;
                PagesList.ItemTemplate = _gridTemplate;
                StatusText.Text = "Вид: сетка";
            }
        }

        private void ViewList_Click(object sender, RoutedEventArgs e)
        {
            if (_isGridView)
            {
                _isGridView = false;
                PagesList.ItemsPanel = _listPanelTemplate;
                PagesList.ItemTemplate = _listTemplate;
                StatusText.Text = "Вид: список";
            }
        }

        // ===== FLIP-АНИМАЦИЯ ПЕРЕМЕЩЕНИЯ =====
        private Dictionary<PageItem, Point> CapturePositions()
        {
            var dict = new Dictionary<PageItem, Point>();
            foreach (var p in _pages)
            {
                var c = PagesList.ItemContainerGenerator.ContainerFromItem(p) as ListBoxItem;
                if (c == null || c.ActualWidth <= 0) continue;
                dict[p] = c.TranslatePoint(new Point(0, 0), PagesList);
            }
            return dict;
        }

        private void PlayFlip(Dictionary<PageItem, Point> before)
        {
            if (before == null || before.Count == 0) return;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            foreach (var p in _pages)
            {
                var c = PagesList.ItemContainerGenerator.ContainerFromItem(p) as ListBoxItem;
                if (c == null || c.ActualWidth <= 0) continue;
                if (!before.TryGetValue(p, out var old)) continue;

                var tl = c.TranslatePoint(new Point(0, 0), PagesList);
                double dx = old.X - tl.X;
                double dy = old.Y - tl.Y;
                if (Math.Abs(dx) < 2 && Math.Abs(dy) < 2) continue;

                var tt = new TranslateTransform(dx, dy);
                c.RenderTransform = tt;

                var animX = new DoubleAnimation(dx, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease };
                var animY = new DoubleAnimation(dy, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease };
                animX.Completed += (s, a) => c.RenderTransform = null;
                tt.BeginAnimation(TranslateTransform.XProperty, animX);
                tt.BeginAnimation(TranslateTransform.YProperty, animY);
            }
        }

        // ===== ЗАГРУЗКА PDF =====
        private void AddPdf_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "PDF файлы|*.pdf", Multiselect = true };
            SetupDialog(dlg);
            if (dlg.ShowDialog() == true)
            {
                RememberFolder(dlg.FileName);
                LoadPdfs(dlg.FileNames);
            }
        }

        private async void LoadPdfs(IEnumerable<string> files)
        {
            var pdfs = files.Where(f => f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)).ToList();
            if (pdfs.Count == 0) { StatusText.Text = "PDF-файлы не найдены."; return; }

            int baseIndex = _pages.Count > 0 ? _pages.Max(p => p.FileIndex) + 1 : 0;
            var loaded = new List<PageItem>();

            bool ok = await RunAsync((progress, cancellationToken) =>
            {
                for (int fi = 0; fi < pdfs.Count; fi++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        var doc = PdfDocumentCache.Get(pdfs[fi]);
                        for (int pi = 0; pi < doc.PageCount; pi++)
                            loaded.Add(BuildPageItem(doc, pi, pdfs[fi], baseIndex + fi, 0));
                    }
                    catch (Exception ex)
                    {
                        Dispatcher.Invoke(() =>
                            MessageBox.Show("Не удалось открыть " + Path.GetFileName(pdfs[fi]) + ": " + ex.Message,
                                            "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning));
                    }
                    progress?.Report((fi + 1) * 100 / pdfs.Count);
                }
            }, "Загрузка страниц...");

            if (!ok) return;

            PushUndoState();
            foreach (var p in loaded) _pages.Add(p);
            MarkAsDirty();
            StatusText.Text = "Загружено страниц: " + _pages.Count + ". Тащи листы мышкой, ↺/↻ — поворот, «СОХРАНИТЬ» — сборка.";
        }

        private static PageItem BuildPageItem(PdfiumDoc doc, int index, string path, int fileIndex, int rotation)
        {
            var size = doc.PageSizes[index];
            int w = 150;
            int h = Math.Max(1, (int)(size.Height / size.Width * w));
            using (var bmp = doc.Render(index, w, h, true))
            {
                if (rotation != 0) bmp.RotateFlip(PdfDocumentCache.ToRotateFlip(rotation));
                return new PageItem
                {
                    FileIndex = fileIndex,
                    PageIndex = index,
                    SourceFile = path,
                    Thumbnail = ToBitmapImage(bmp),
                    Rotation = rotation
                };
            }
        }

        private static ImageSource RenderThumbnail(string path, int index, int rotation)
        {
            var size = PdfDocumentCache.GetPageSize(path, index);
            int w = 150;
            int h = Math.Max(1, (int)(size.Height / size.Width * w));
            using (var bmp = PdfDocumentCache.Render(path, index, w, h, rotation))
                return ToBitmapImage(bmp);
        }

        private static BitmapImage ToBitmapImage(System.Drawing.Image image)
        {
            using (var ms = new MemoryStream())
            {
                image.Save(ms, ImageFormat.Png);
                ms.Position = 0;
                var img = new BitmapImage();
                img.BeginInit();
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.StreamSource = ms;
                img.EndInit();
                img.Freeze();
                return img;
            }
        }

        // ===== ПОВОРОТ =====
        private void RotateLeft_Click(object sender, RoutedEventArgs e) { e.Handled = true; RotatePage(sender, -90); }
        private void RotateRight_Click(object sender, RoutedEventArgs e) { e.Handled = true; RotatePage(sender, +90); }

        private async void RotatePage(object sender, int delta)
        {
            if ((sender as Button)?.DataContext is PageItem p)
            {
                PushUndoState();
                int newRot = (p.Rotation + delta + 360) % 360;
                var newThumb = await Task.Run(() => RenderThumbnail(p.SourceFile, p.PageIndex, newRot));
                p.Rotation = newRot;
                p.Thumbnail = newThumb;
                MarkAsDirty();
                StatusText.Text = "Повернуто: " + p.Label + " → " + p.Rotation + "°";
            }
        }

        // ===== ПРЕДПРОСМОТР =====
        private async void PagesList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var item = GetListBoxItemFromPoint(e.GetPosition(PagesList));
            if (item?.DataContext is PageItem p)
            {
                var fullImage = await Task.Run(() => RenderFullPage(p.SourceFile, p.PageIndex, p.Rotation));
                var win = new PreviewWindow { Owner = this };
                win.SetImage(fullImage, p.Label + "  •  поворот: " + p.Rotation + "°");
                win.ShowDialog();
            }
        }

        private static ImageSource RenderFullPage(string path, int index, int rotation)
        {
            var size = PdfDocumentCache.GetPageSize(path, index);
            int w = Math.Max(1, (int)(size.Width * 3));
            int h = Math.Max(1, (int)(size.Height * 3));
            using (var bmp = PdfDocumentCache.Render(path, index, w, h, rotation))
                return ToBitmapImage(bmp);
        }

        // ===== ФАЙЛЫ ИЗ ПРОВОДНИКА =====
        private void Window_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }
        private void Window_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                LoadPdfs((string[])e.Data.GetData(DataFormats.FileDrop));
        }

        // ===== DRAG&DROP ВНУТРИ СПИСКА =====
        private void PagesList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _startPoint = e.GetPosition(null);
            _dragging = false;
            var item = GetListBoxItemFromPoint(e.GetPosition(PagesList));
            if (item?.DataContext is PageItem p && !PagesList.SelectedItems.Contains(p))
                PagesList.SelectedItem = p;
        }

        private void PagesList_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _dragging) return;
            var pos = e.GetPosition(null);
            if (Math.Abs(pos.X - _startPoint.X) > SystemParameters.MinimumHorizontalDragDistance ||
                Math.Abs(pos.Y - _startPoint.Y) > SystemParameters.MinimumVerticalDragDistance)
            {
                var selected = PagesList.SelectedItems.Cast<PageItem>().ToList();
                if (selected.Count == 0) return;
                _dragging = true;
                DragDrop.DoDragDrop(PagesList, new DataObject("PageItems", selected), DragDropEffects.Move);
                _dragging = false;
                ClearDropHint();
            }
        }

        private void PagesList_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent("PageItems") || e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effects = DragDropEffects.Move;
        }

        private void PagesList_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                ClearDropHint();
                e.Handled = true;
                return;
            }
            if (!e.Data.GetDataPresent("PageItems")) { e.Effects = DragDropEffects.None; return; }
            e.Effects = DragDropEffects.Move;
            var moved = (List<PageItem>)e.Data.GetData("PageItems");
            _dropPos = e.GetPosition(PagesList);
            var item = GetNearestItem(_dropPos, moved);
            if (_hintItem != item)
            {
                if (_hintItem != null) _hintItem.Background = Brushes.Transparent;
                _hintItem = item;
                if (_hintItem != null) _hintItem.Background = HintBrush;
            }
            e.Handled = true;
        }

        private void PagesList_DragLeave(object sender, DragEventArgs e) => ClearDropHint();

        private void PagesList_Drop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            ClearDropHint();
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                LoadPdfs((string[])e.Data.GetData(DataFormats.FileDrop));
                return;
            }
            if (!e.Data.GetDataPresent("PageItems")) return;
            var moved = (List<PageItem>)e.Data.GetData("PageItems");
            if (moved.Count == 0) return;

            PushUndoState();
            var before = CapturePositions();

            int insertIndex = ComputeInsertIndex(moved, _dropPos);
            foreach (var m in moved) _pages.Remove(m);
            insertIndex = Math.Max(0, Math.Min(insertIndex, _pages.Count));
            for (int i = 0; i < moved.Count; i++)
                _pages.Insert(insertIndex + i, moved[i]);
            PagesList.SelectedItems.Clear();
            foreach (var m in moved) PagesList.SelectedItems.Add(m);
            MarkAsDirty();

            Dispatcher.BeginInvoke(new Action(() => PlayFlip(before)), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private int ComputeInsertIndex(List<PageItem> moved, Point cursor)
        {
            int countBefore = 0;
            foreach (var p in _pages)
            {
                if (moved.Contains(p)) continue;
                var c = PagesList.ItemContainerGenerator.ContainerFromItem(p) as ListBoxItem;
                if (c == null || c.ActualWidth <= 0) continue;
                var tl = c.TranslatePoint(new Point(0, 0), PagesList);
                double cx = tl.X + c.ActualWidth / 2;
                double cy = tl.Y + c.ActualHeight / 2;
                bool isBefore;
                if (cy < cursor.Y - c.ActualHeight / 2)
                    isBefore = true;
                else if (Math.Abs(cy - cursor.Y) <= c.ActualHeight / 2)
                    isBefore = cx < cursor.X;
                else
                    isBefore = false;
                if (isBefore) countBefore++;
            }
            return countBefore;
        }

        private ListBoxItem GetNearestItem(Point pt, List<PageItem> moved)
        {
            ListBoxItem best = null;
            double bestDist = double.MaxValue;
            foreach (var p in _pages)
            {
                if (moved.Contains(p)) continue;
                var c = PagesList.ItemContainerGenerator.ContainerFromItem(p) as ListBoxItem;
                if (c == null || c.ActualWidth <= 0) continue;
                var tl = c.TranslatePoint(new Point(0, 0), PagesList);
                var center = new Point(tl.X + c.ActualWidth / 2, tl.Y + c.ActualHeight / 2);
                double dx = center.X - pt.X, dy = center.Y - pt.Y;
                double d = dx * dx + dy * dy;
                if (d < bestDist) { bestDist = d; best = c; }
            }
            return best;
        }

        private void ClearDropHint()
        {
            if (_hintItem != null) _hintItem.Background = Brushes.Transparent;
            _hintItem = null;
        }

        private ListBoxItem GetListBoxItemFromPoint(Point pt)
        {
            var dep = PagesList.InputHitTest(pt) as DependencyObject;
            while (dep != null && !(dep is ListBoxItem))
                dep = VisualTreeHelper.GetParent(dep);
            return dep as ListBoxItem;
        }

        // ===== КЛАВИАТУРА =====
        private void PagesList_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Delete)
            {
                PushUndoState();
                foreach (var s in PagesList.SelectedItems.Cast<PageItem>().ToList())
                    _pages.Remove(s);
                MarkAsDirty();
                return;
            }
            if (e.Key == Key.Left) { MoveSelected(-1); e.Handled = true; }
            if (e.Key == Key.Right) { MoveSelected(+1); e.Handled = true; }
        }

        private void MoveSelected(int delta)
        {
            var selected = PagesList.SelectedItems.Cast<PageItem>().OrderBy(p => _pages.IndexOf(p)).ToList();
            if (selected.Count == 0) return;
            PushUndoState();
            var before = CapturePositions();

            foreach (var p in selected) _pages.Remove(p);
            for (int i = 0; i < selected.Count; i++)
            {
                int oldIdx = _pages.IndexOf(selected[i]);
                int idx = Math.Max(0, Math.Min(_pages.Count, oldIdx + delta));
                _pages.Insert(idx, selected[i]);
            }
            PagesList.SelectedItems.Clear();
            foreach (var p in selected) PagesList.SelectedItems.Add(p);
            MarkAsDirty();

            Dispatcher.BeginInvoke(new Action(() => PlayFlip(before)), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private void Clear_Click(object sender, RoutedEventArgs e)
        {
            PushUndoState();
            _pages.Clear();
            MarkAsDirty();
            StatusText.Text = "Список очищен.";
        }

        private void RemovePage_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if ((sender as Button)?.DataContext is PageItem page)
            {
                PushUndoState();
                _pages.Remove(page);
                MarkAsDirty();
                StatusText.Text = "Удалено: " + page.Label + ". Осталось страниц: " + _pages.Count;
            }
        }

        private void DeleteButton_MouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is Button btn) btn.Opacity = 1.0;
        }

        private void DeleteButton_MouseLeave(object sender, MouseEventArgs e)
        {
            if (sender is Button btn) btn.Opacity = 0.7;
        }

        // ===== СОХРАНЕНИЕ =====
        private async void Merge_Click(object sender, RoutedEventArgs e)
        {
            if (_pages.Count == 0) { MessageBox.Show("Сначала добавьте PDF-файлы."); return; }
            var saveDlg = new SaveFileDialog
            {
                Filter = "PDF файл|*.pdf",
                FileName = "merged.pdf",
                OverwritePrompt = false
            };
            SetupDialog(saveDlg);
            if (saveDlg.ShowDialog() != true) return;
            RememberFolder(saveDlg.FileName);

            string finalPath = GetUniqueFileName(saveDlg.FileName);
            bool renamed = !string.Equals(finalPath, saveDlg.FileName, StringComparison.OrdinalIgnoreCase);
            var order = _pages.ToList();

            bool ok = await RunAsync((progress, cancellationToken) =>
                PdfHelper.MergePagesByOrder(order, finalPath, progress, cancellationToken), "Сохранение...");
            if (!ok) return;

            MarkAsClean();
            StatusText.Text = renamed
                ? "Готово! Файл \"" + Path.GetFileName(saveDlg.FileName) + "\" уже существовал. Сохранено как: " + Path.GetFileName(finalPath)
                : "Готово! Сохранено: " + finalPath;
        }

        private static string GetUniqueFileName(string path)
        {
            if (!File.Exists(path)) return path;
            string dir = Path.GetDirectoryName(path);
            string name = Path.GetFileNameWithoutExtension(path);
            string ext = Path.GetExtension(path);
            int counter = 1;
            string candidate;
            do
            {
                candidate = Path.Combine(dir, name + " (" + counter + ")" + ext);
                counter++;
            } while (File.Exists(candidate));
            return candidate;
        }

        private async void Split_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "PDF файлы|*.pdf" };
            SetupDialog(dlg);
            if (dlg.ShowDialog() != true) return;
            RememberFolder(dlg.FileName);
            var folder = new System.Windows.Forms.FolderBrowserDialog();
            if (folder.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

            bool ok = await RunAsync((progress, cancellationToken) =>
                PdfHelper.SplitPdf(dlg.FileName, folder.SelectedPath, progress, cancellationToken), "Разделение...");
            if (ok) StatusText.Text = "Готово! Папка: " + folder.SelectedPath;
        }

        private async void Extract_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "PDF файлы|*.pdf" };
            SetupDialog(dlg);
            if (dlg.ShowDialog() != true) return;
            RememberFolder(dlg.FileName);

            int pageCount;
            try { pageCount = PdfDocumentCache.GetPageCount(dlg.FileName); }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось открыть файл: " + ex.Message, "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var rangeWindow = new RangeWindow(pageCount) { Owner = this };
            if (rangeWindow.ShowDialog() != true) return;

            var pages = PdfHelper.ParsePageRanges(rangeWindow.RangeText, pageCount);
            if (pages.Count == 0)
            {
                MessageBox.Show("Не удалось распознать номера страниц.", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var saveDlg = new SaveFileDialog
            {
                Filter = "PDF файл|*.pdf",
                FileName = Path.GetFileNameWithoutExtension(dlg.FileName) + "_pages.pdf",
                OverwritePrompt = false
            };
            SetupDialog(saveDlg);
            if (saveDlg.ShowDialog() != true) return;
            RememberFolder(saveDlg.FileName);

            string finalPath = GetUniqueFileName(saveDlg.FileName);
            bool ok = await RunAsync((progress, cancellationToken) =>
                PdfHelper.ExtractPages(dlg.FileName, finalPath, pages, progress, cancellationToken),
                "Извлечение страниц...");
            if (ok)
                StatusText.Text = "Готово! Извлечено страниц: " + pages.Count + ". Сохранено: " + finalPath;
        }

        private async void ImgToPdf_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "Изображения|*.jpg;*.jpeg;*.png;*.bmp", Multiselect = true };
            SetupDialog(dlg);
            if (dlg.ShowDialog() != true) return;
            RememberFolder(dlg.FileName);
            var saveDlg = new SaveFileDialog { Filter = "PDF файл|*.pdf", FileName = "images.pdf" };
            SetupDialog(saveDlg);
            if (saveDlg.ShowDialog() != true) return;
            RememberFolder(saveDlg.FileName);

            var images = new List<string>(dlg.FileNames);
            bool ok = await RunAsync((progress, cancellationToken) =>
                PdfHelper.ImagesToPdf(images, saveDlg.FileName, progress, cancellationToken), "Создание PDF...");
            if (ok) StatusText.Text = "Готово! Сохранено: " + saveDlg.FileName;
        }

        private async void PdfToImg_Click(object sender, RoutedEventArgs e)
        {
            var q = new QualityWindow { Owner = this };
            if (q.ShowDialog() != true) return;

            var dlg = new OpenFileDialog { Filter = "PDF файлы|*.pdf" };
            SetupDialog(dlg);
            if (dlg.ShowDialog() != true) return;
            RememberFolder(dlg.FileName);
            var folder = new System.Windows.Forms.FolderBrowserDialog();
            if (folder.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

            int dpi = q.Dpi, quality = q.JpegQuality;
            bool ok = await RunAsync((progress, cancellationToken) =>
                PdfHelper.PdfToImages(dlg.FileName, folder.SelectedPath, dpi, quality, progress, cancellationToken),
                "Конвертация в JPG (" + dpi + " DPI, " + quality + "%)...");
            if (ok) StatusText.Text = "Готово! Папка: " + folder.SelectedPath;
        }

        private async void Compress_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "PDF файлы|*.pdf" };
            SetupDialog(dlg);
            if (dlg.ShowDialog() != true) return;
            RememberFolder(dlg.FileName);

            var compressDlg = new CompressWindow { Owner = this };
            if (compressDlg.ShowDialog() != true) return;

            var saveDlg = new SaveFileDialog
            {
                Filter = "PDF файл|*.pdf",
                FileName = Path.GetFileNameWithoutExtension(dlg.FileName) + "_compressed.pdf",
                OverwritePrompt = false
            };
            SetupDialog(saveDlg);
            if (saveDlg.ShowDialog() != true) return;
            RememberFolder(saveDlg.FileName);

            string finalPath = GetUniqueFileName(saveDlg.FileName);
            long originalSize = new FileInfo(dlg.FileName).Length;
            CompressionMode mode = compressDlg.Mode;
            int quality = compressDlg.JpegQuality, dpi = compressDlg.Dpi;

            int rasterized = -1;
            bool ok = await RunAsync((progress, cancellationToken) =>
                rasterized = PdfHelper.CompressPdf(dlg.FileName, finalPath, quality, dpi, mode, progress, cancellationToken),
                "Сжатие (качество " + quality + "%, " + dpi + " DPI)...");
            if (!ok) return;

            long compressedSize = new FileInfo(finalPath).Length;
            double ratio = (1.0 - (double)compressedSize / originalSize) * 100;
            string sizeInfo = " Было: " + originalSize / 1024 + " КБ, стало: " + compressedSize / 1024 + " КБ.";

            if (mode == CompressionMode.Smart)
            {
                StatusText.Text = rasterized == 0
                    ? "Готово! Страниц-сканов нет — документ уже оптимален, текст не тронут."
                    : "Готово! Пересжато страниц-сканов: " + rasterized + "." + sizeInfo;
            }
            else
            {
                StatusText.Text = ratio > 0
                    ? "Готово! Сжато на " + ratio.ToString("F1") + "%." + sizeInfo
                    : "Готово! Файл уже оптимизирован. Размер: " + compressedSize / 1024 + " КБ";
            }
        }

        // ===== КОНТЕКСТНОЕ МЕНЮ =====
        private void DuplicatePage_Click(object sender, RoutedEventArgs e)
        {
            if (PagesList.SelectedItem is PageItem page)
            {
                PushUndoState();
                var duplicate = page.Clone();
                int index = _pages.IndexOf(page);
                _pages.Insert(index + 1, duplicate);
                MarkAsDirty();
                StatusText.Text = "Дублировано: " + page.Label;
            }
        }

        private async void ReplacePage_Click(object sender, RoutedEventArgs e)
        {
            if (PagesList.SelectedItem is PageItem page)
            {
                var dlg = new OpenFileDialog { Filter = "PDF файлы|*.pdf" };
                SetupDialog(dlg);
                if (dlg.ShowDialog() != true) return;
                RememberFolder(dlg.FileName);

                PushUndoState();
                var newPage = await Task.Run(() =>
                {
                    var doc = PdfDocumentCache.Get(dlg.FileName);
                    return BuildPageItem(doc, page.PageIndex % doc.PageCount, dlg.FileName, page.FileIndex, page.Rotation);
                });

                int index = _pages.IndexOf(page);
                _pages[index] = newPage;
                MarkAsDirty();
                StatusText.Text = "Заменено: " + page.Label + " → " + Path.GetFileName(dlg.FileName);
            }
        }

        private async void ResetRotation_Click(object sender, RoutedEventArgs e)
        {
            if (PagesList.SelectedItem is PageItem page && page.Rotation != 0)
            {
                PushUndoState();
                page.Rotation = 0;
                page.Thumbnail = await Task.Run(() => RenderThumbnail(page.SourceFile, page.PageIndex, 0));
                MarkAsDirty();
                StatusText.Text = "Сброшен поворот: " + page.Label;
            }
        }

        private void MoveToStart_Click(object sender, RoutedEventArgs e)
        {
            if (PagesList.SelectedItem is PageItem page)
            {
                PushUndoState();
                var before = CapturePositions();
                _pages.Remove(page);
                _pages.Insert(0, page);
                MarkAsDirty();
                StatusText.Text = "Перемещено в начало: " + page.Label;
                Dispatcher.BeginInvoke(new Action(() => PlayFlip(before)), System.Windows.Threading.DispatcherPriority.Loaded);
            }
        }

        private void MoveToEnd_Click(object sender, RoutedEventArgs e)
        {
            if (PagesList.SelectedItem is PageItem page)
            {
                PushUndoState();
                var before = CapturePositions();
                _pages.Remove(page);
                _pages.Add(page);
                MarkAsDirty();
                StatusText.Text = "Перемещено в конец: " + page.Label;
                Dispatcher.BeginInvoke(new Action(() => PlayFlip(before)), System.Windows.Threading.DispatcherPriority.Loaded);
            }
        }
    }
}

