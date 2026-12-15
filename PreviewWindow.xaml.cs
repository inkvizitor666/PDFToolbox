using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PdfToolbox
{
    public partial class PreviewWindow : Window
    {
        private ImageSource _source;
        private double _originalWidth;
        private double _originalHeight;
        private Point _lastMousePos;
        private bool _isDragging;

        public PreviewWindow()
        {
            InitializeComponent();
            PreviewMouseWheel += PreviewWindow_MouseWheel;
        }

        public void SetImage(ImageSource source, string label)
        {
            _source = source;
            previewImage.Source = source;

            if (source is BitmapSource bmp)
            {
                _originalWidth = bmp.PixelWidth;
                _originalHeight = bmp.PixelHeight;
            }

            pageLabel.Text = label;
            ApplyZoom(100);
        }

        private void ApplyZoom(double percent)
        {
            if (_source == null) return;
            zoomSlider.Value = percent;
            double scale = percent / 100.0;
            previewImage.Width = _originalWidth * scale;
            previewImage.Height = _originalHeight * scale;

            // Сбрасываем прокрутку к началу после пересчёта layout
            Dispatcher.BeginInvoke(new Action(() =>
            {
                scrollViewer.ScrollToHorizontalOffset(0);
                scrollViewer.ScrollToVerticalOffset(0);
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private void zoomSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_source == null) return;
            ApplyZoom(e.NewValue);
        }

        private void ZoomIn_Click(object sender, RoutedEventArgs e)
        {
            double next = Math.Min(400, zoomSlider.Value + 25);
            ApplyZoom(next);
        }

        private void ZoomOut_Click(object sender, RoutedEventArgs e)
        {
            double next = Math.Max(25, zoomSlider.Value - 25);
            ApplyZoom(next);
        }

        private void ResetZoom_Click(object sender, RoutedEventArgs e) => ApplyZoom(100);

        private void PreviewWindow_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            double delta = e.Delta > 0 ? 25 : -25;
            double next = Math.Max(25, Math.Min(400, zoomSlider.Value + delta));
            ApplyZoom(next);
            e.Handled = true;
        }

        // ===== ПЕРЕТАСКИВАНИЕ (панорамирование) =====
        private bool CanPan() =>
            scrollViewer.ScrollableWidth > 0 || scrollViewer.ScrollableHeight > 0;

        private void scrollViewer_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!CanPan()) return;
            _isDragging = true;
            _lastMousePos = e.GetPosition(scrollViewer);
            scrollViewer.CaptureMouse();
            scrollViewer.Cursor = Cursors.Hand;
            e.Handled = true;
        }

        private void scrollViewer_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging) return;
            Point cur = e.GetPosition(scrollViewer);
            double dx = cur.X - _lastMousePos.X;
            double dy = cur.Y - _lastMousePos.Y;

            // Тянем картинку за курсором: offset уменьшается при движении вправо/вниз
            scrollViewer.ScrollToHorizontalOffset(scrollViewer.HorizontalOffset - dx);
            scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset - dy);

            _lastMousePos = cur;
            e.Handled = true;
        }

        private void scrollViewer_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging) return;
            _isDragging = false;
            scrollViewer.ReleaseMouseCapture();
            scrollViewer.Cursor = Cursors.SizeAll;
            e.Handled = true;
        }
    }
}
