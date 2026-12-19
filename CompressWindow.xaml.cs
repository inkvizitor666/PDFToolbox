using System.Windows;

namespace PdfToolbox
{
    public partial class CompressWindow : Window
    {
        public int JpegQuality => (int)qualitySlider.Value;
        public int Dpi => (int)dpiSlider.Value;

        public CompressionMode Mode => fullMode.IsChecked == true ? CompressionMode.Full : CompressionMode.Smart;

        public CompressWindow()
        {
            InitializeComponent();
        }

        private void Mode_Changed(object sender, RoutedEventArgs e)
        {
            // режим выбирается до сжатия, отдельная логика не требуется
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }
    }
}
