using System.Windows;

namespace PdfToolbox
{
    public partial class QualityWindow : Window
    {
        public int Dpi => (int)dpiSlider.Value;
        public int JpegQuality => (int)qualitySlider.Value;

        public QualityWindow()
        {
            InitializeComponent();
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }
    }
}
