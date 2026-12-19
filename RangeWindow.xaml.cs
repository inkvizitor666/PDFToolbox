using System.Collections.Generic;
using System.Windows;

namespace PdfToolbox
{
    public partial class RangeWindow : Window
    {
        private readonly int _pageCount;

        public string RangeText => RangeBox.Text.Trim();

        public RangeWindow(int pageCount)
        {
            _pageCount = pageCount;
            InitializeComponent();
            HintText.Text = $"Всего страниц: {pageCount}. Через запятую и тире, например: 1-3, 5, 8-10";
            UpdateCount();
        }

        private void RangeBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => UpdateCount();

        private void UpdateCount()
        {
            List<int> pages = PdfHelper.ParsePageRanges(RangeText, _pageCount);
            CountText.Text = pages.Count > 0
                ? "Будет извлечено страниц: " + pages.Count
                : "Ничего не выбрано";
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }
    }
}