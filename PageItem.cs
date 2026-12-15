using System.ComponentModel;
using System.IO;
using System.Windows.Media;

namespace PdfToolbox
{
    public class PageItem : INotifyPropertyChanged
    {
        public int FileIndex { get; set; }
        public int PageIndex { get; set; }
        public string SourceFile { get; set; }
        public string Label => Path.GetFileName(SourceFile) + " — стр. " + (PageIndex + 1);

        private ImageSource _thumbnail;
        public ImageSource Thumbnail
        {
            get => _thumbnail;
            set { _thumbnail = value; OnPropertyChanged(nameof(Thumbnail)); }
        }

        private int _rotation;
        public int Rotation
        {
            get => _rotation;
            set { _rotation = ((value % 360) + 360) % 360; OnPropertyChanged(nameof(Rotation)); }
        }

        // Снимок для undo: новый объект, но Thumbnail — та же ссылка на замороженный BitmapImage
        public PageItem Clone()
        {
            return new PageItem
            {
                FileIndex = FileIndex,
                PageIndex = PageIndex,
                SourceFile = SourceFile,
                Thumbnail = Thumbnail,
                Rotation = Rotation
            };
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged(string n) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }
}
