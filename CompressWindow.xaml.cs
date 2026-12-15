using System.Windows;

namespace PdfToolbox
{
    public partial class CompressWindow : Window
    {
        public int JpegQuality => (int)qualitySlider.Value;
        public int Dpi => (int)dpiSlider.Value;

        public CompressWindow()
        {
            InitializeComponent();
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }
    }
}
