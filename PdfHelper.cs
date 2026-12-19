using System;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;
using PdfiumViewer;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;

using PdfSharpDoc = PdfSharp.Pdf.PdfDocument;
using PdfiumDoc = PdfiumViewer.PdfDocument;

namespace PdfToolbox
{
    public enum CompressionMode
    {
        /// <summary>Пересжимает только страницы-сканы, текстовые переносит без изменений.</summary>
        Smart,
        /// <summary>Полностью переводит документ в растр. Текст станет картинкой.</summary>
        Full
    }

    public static class PdfHelper
    {
        public static void MergePagesByOrder(List<PageItem> pages, string outputPath,
            IProgress<int> progress = null, CancellationToken cancellationToken = default)
        {
            var docs = new Dictionary<string, PdfSharpDoc>();
            try
            {
                using (PdfSharpDoc output = new PdfSharpDoc())
                {
                    int total = pages.Count;
                    for (int i = 0; i < total; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var p = pages[i];
                        if (!docs.TryGetValue(p.SourceFile, out var doc))
                        {
                            doc = PdfReader.Open(p.SourceFile, PdfDocumentOpenMode.Import);
                            docs[p.SourceFile] = doc;
                        }
                        var newPage = output.AddPage(doc.Pages[p.PageIndex]);
                        newPage.Rotate = p.Rotation;
                        progress?.Report((i + 1) * 100 / total);
                    }
                    output.Save(outputPath);
                }
            }
            finally { foreach (var d in docs.Values) d.Dispose(); }
        }

        public static void SplitPdf(string inputPath, string outputFolder,
            IProgress<int> progress = null, CancellationToken cancellationToken = default)
        {
            Directory.CreateDirectory(outputFolder);
            using (PdfSharpDoc inputDocument = PdfReader.Open(inputPath, PdfDocumentOpenMode.Import))
            {
                int total = inputDocument.PageCount;
                for (int i = 0; i < total; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    using (PdfSharpDoc outputDocument = new PdfSharpDoc())
                    {
                        outputDocument.AddPage(inputDocument.Pages[i]);
                        outputDocument.Save(Path.Combine(outputFolder, $"Page_{i + 1}.pdf"));
                    }
                    progress?.Report((i + 1) * 100 / total);
                }
            }
        }

        /// <summary>Разбирает строку вида "1-3, 5, 8-10" в список нулевых индексов страниц.</summary>
        public static List<int> ParsePageRanges(string text, int pageCount)
        {
            var result = new List<int>();
            if (string.IsNullOrWhiteSpace(text) || pageCount <= 0) return result;

            foreach (string part in text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string chunk = part.Trim();
                if (chunk.Length == 0) continue;

                int dash = chunk.IndexOf('-');
                if (dash < 0)
                {
                    if (int.TryParse(chunk, out int single))
                        AddPage(result, single, pageCount);
                }
                else
                {
                    if (!int.TryParse(chunk.Substring(0, dash).Trim(), out int from)) continue;
                    if (!int.TryParse(chunk.Substring(dash + 1).Trim(), out int to)) continue;
                    if (from > to) (from, to) = (to, from);
                    for (int i = from; i <= to; i++)
                        AddPage(result, i, pageCount);
                }
            }

            result.Sort();
            return result;
        }

        private static void AddPage(List<int> target, int oneBased, int pageCount)
        {
            if (oneBased < 1 || oneBased > pageCount) return;
            int index = oneBased - 1;
            if (!target.Contains(index)) target.Add(index);
        }

        public static void ExtractPages(string inputPath, string outputPath, List<int> pageIndexes,
            IProgress<int> progress = null, CancellationToken cancellationToken = default)
        {
            using (PdfSharpDoc input = PdfReader.Open(inputPath, PdfDocumentOpenMode.Import))
            using (PdfSharpDoc output = new PdfSharpDoc())
            {
                int total = pageIndexes.Count;
                for (int i = 0; i < total; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    output.AddPage(input.Pages[pageIndexes[i]]);
                    progress?.Report((i + 1) * 100 / total);
                }
                output.Save(outputPath);
            }
        }

        public static void ImagesToPdf(List<string> imageFiles, string outputPath,
            IProgress<int> progress = null, CancellationToken cancellationToken = default)
        {
            var streams = new List<Stream>();
            try
            {
                using (PdfSharpDoc document = new PdfSharpDoc())
                {
                    int total = imageFiles.Count;
                    for (int i = 0; i < total; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        PdfPage page = document.AddPage();

                        // PdfSharp читает поток только при Save и требует доступ к его буферу,
                        // поэтому буферизуем данные заранее в MemoryStream с publiclyVisible
                        byte[] bytes = File.ReadAllBytes(imageFiles[i]);
                        Stream imageStream;
                        using (var sourceStream = new MemoryStream(bytes))
                        using (var source = Image.FromStream(sourceStream))
                        {
                            // фото с EXIF-ориентацией иначе ложится на страницу боком
                            if (GetExifOrientation(source) != 1)
                            {
                                byte[] rotatedBytes;
                                using (var jpeg = new MemoryStream())
                                {
                                    using (var bmp = ApplyOrientation(new Bitmap(source), GetExifOrientation(source)))
                                        SaveAsJpeg(bmp, jpeg, 92);
                                    rotatedBytes = jpeg.ToArray();
                                }
                                imageStream = new MemoryStream(rotatedBytes, 0, rotatedBytes.Length, false, true);
                            }
                            else
                            {
                                imageStream = new MemoryStream(bytes, 0, bytes.Length, false, true);
                            }
                        }
                        streams.Add(imageStream);

                        XImage image = XImage.FromStream(imageStream);

                        // пиксельный размер переводим в пункты, исходя из 96 DPI
                        page.Width = XUnit.FromPoint(image.PointWidth);
                        page.Height = XUnit.FromPoint(image.PointHeight);
                        using (XGraphics gfx = XGraphics.FromPdfPage(page))
                            gfx.DrawImage(image, 0, 0, page.Width.Point, page.Height.Point);
                        progress?.Report((i + 1) * 100 / total);
                    }
                    document.Save(outputPath);
                }
            }
            finally { foreach (var s in streams) s.Dispose(); }
        }

        public static void PdfToImages(string pdfPath, string outputFolder, int dpi = 150, int jpegQuality = 90,
            IProgress<int> progress = null, CancellationToken cancellationToken = default)
        {
            Directory.CreateDirectory(outputFolder);
            double scale = dpi / 72.0;
            using (PdfiumDoc document = PdfDocumentCache.Get(pdfPath))
            {
                int total = document.PageCount;
                for (int i = 0; i < total; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var pageSize = document.PageSizes[i];
                    int renderWidth = Math.Max(1, (int)(pageSize.Width * scale));
                    int renderHeight = Math.Max(1, (int)(pageSize.Height * scale));
                    using (var image = document.Render(i, renderWidth, renderHeight, true))
                    {
                        string savePath = Path.Combine(outputFolder, $"Page_{i + 1}.jpg");
                        using (var fileStream = File.Create(savePath))
                            SaveAsJpeg(image, fileStream, jpegQuality);
                    }
                    progress?.Report((i + 1) * 100 / total);
                }
            }
        }

        /// <summary>Сжимает PDF. Возвращает число страниц, переведённых в растр.</summary>
        public static int CompressPdf(string inputPath, string outputPath, int jpegQuality = 75, int dpi = 150,
            CompressionMode mode = CompressionMode.Smart, IProgress<int> progress = null,
            CancellationToken cancellationToken = default)
        {
            return mode == CompressionMode.Full
                ? CompressFull(inputPath, outputPath, jpegQuality, dpi, progress, cancellationToken)
                : CompressSmart(inputPath, outputPath, jpegQuality, dpi, progress, cancellationToken);
        }

        /// <summary>
        /// Умное сжатие: страницы-сканы (только картинка, без текста) пережимает,
        /// текстовые переносит как есть — текст остаётся выделяемым и поисковым.
        /// </summary>
        private static int CompressSmart(string inputPath, string outputPath, int jpegQuality, int dpi,
            IProgress<int> progress, CancellationToken cancellationToken)
        {
            using (PdfiumDoc source = PdfDocumentCache.Get(inputPath))
            using (PdfSharpDoc input = PdfReader.Open(inputPath, PdfDocumentOpenMode.Import))
            using (PdfSharpDoc output = new PdfSharpDoc())
            {
                int total = input.PageCount;
                int rasterized = 0;

                for (int i = 0; i < total; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (IsScannedPage(input.Pages[i]))
                    {
                        RasterizePage(source, output, i, jpegQuality, dpi);
                        rasterized++;
                    }
                    else
                    {
                        output.AddPage(input.Pages[i]);
                    }
                    progress?.Report((i + 1) * 100 / total);
                }

                output.Save(outputPath);
                return rasterized;
            }
        }

        private static int CompressFull(string inputPath, string outputPath, int jpegQuality, int dpi,
            IProgress<int> progress, CancellationToken cancellationToken)
        {
            using (PdfiumDoc source = PdfDocumentCache.Get(inputPath))
            using (PdfSharpDoc output = new PdfSharpDoc())
            {
                int total = source.PageCount;
                for (int i = 0; i < total; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    RasterizePage(source, output, i, jpegQuality, dpi);
                    progress?.Report((i + 1) * 100 / total);
                }
                output.Save(outputPath);
                return total;
            }
        }

        private static void RasterizePage(PdfiumDoc source, PdfSharpDoc output, int index, int jpegQuality, int dpi)
        {
            var pageSize = source.PageSizes[index];
            double scale = dpi / 72.0;
            int renderWidth = Math.Max(1, (int)(pageSize.Width * scale));
            int renderHeight = Math.Max(1, (int)(pageSize.Height * scale));

            using (var rendered = source.Render(index, renderWidth, renderHeight, true))
            {
                byte[] jpegBytes;
                using (var jpgStream = new MemoryStream())
                {
                    SaveAsJpeg(rendered, jpgStream, jpegQuality);
                    jpegBytes = jpgStream.ToArray();
                }

                // PdfSharp требует доступ к буферу потока
                using (var jpgStream = new MemoryStream(jpegBytes, 0, jpegBytes.Length, false, true))
                {
                    PdfPage page = output.AddPage();
                    XImage xImage = XImage.FromStream(jpgStream);
                    page.Width = XUnit.FromPoint(xImage.PointWidth);
                    page.Height = XUnit.FromPoint(xImage.PointHeight);

                    using (XGraphics gfx = XGraphics.FromPdfPage(page))
                        gfx.DrawImage(xImage, 0, 0, page.Width.Point, page.Height.Point);
                }
            }
        }

        // Страница считается сканом, если на ней есть картинка и нет подключённых шрифтов
        private static bool IsScannedPage(PdfPage page)
        {
            try
            {
                PdfResources resources = page.Resources;
                if (resources == null) return false;
                if (HasFonts(resources)) return false;
                return HasImage(resources);
            }
            catch { return false; }
        }

        // PdfSharp хранит ключи ресурсов и значения имён с ведущим слэшем — сравниваем без него
        private static bool KeyMatches(string key, string name) =>
            string.Equals(key?.TrimStart('/'), name, StringComparison.Ordinal);

        private static bool HasFonts(PdfResources resources)
        {
            foreach (KeyValuePair<string, PdfItem> pair in resources.Elements)
            {
                if (!KeyMatches(pair.Key, "Font")) continue;
                if (Dereference(pair.Value) is PdfDictionary dict && dict.Elements.Count > 0)
                    return true;
            }
            return false;
        }

        private static bool HasImage(PdfResources resources)
        {
            foreach (KeyValuePair<string, PdfItem> pair in resources.Elements)
            {
                if (!KeyMatches(pair.Key, "XObject")) continue;
                if (!(Dereference(pair.Value) is PdfDictionary xObjects)) continue;

                foreach (KeyValuePair<string, PdfItem> xObject in xObjects.Elements)
                {
                    if (!(Dereference(xObject.Value) is PdfDictionary obj)) continue;
                    if (FindElement(obj, "Subtype") is PdfName subtype && KeyMatches(subtype.Value, "Image"))
                        return true;
                }
            }
            return false;
        }

        private static PdfItem FindElement(PdfDictionary dictionary, string key)
        {
            foreach (KeyValuePair<string, PdfItem> pair in dictionary.Elements)
                if (KeyMatches(pair.Key, key)) return pair.Value;
            return null;
        }

        private static PdfObject Dereference(PdfItem item)
        {
            if (item is PdfReference reference) return reference.Value;
            return item as PdfObject;
        }

        private const int ExifOrientationTag = 0x0112;

        private static int GetExifOrientation(Image image)
        {
            try
            {
                foreach (PropertyItem property in image.PropertyItems)
                {
                    if (property.Id != ExifOrientationTag || property.Value == null || property.Value.Length < 2)
                        continue;
                    return property.Value[0] | (property.Value[1] << 8);
                }
            }
            catch { }
            return 1;
        }

        private static Bitmap ApplyOrientation(Bitmap bitmap, int orientation)
        {
            switch (orientation)
            {
                case 3: bitmap.RotateFlip(RotateFlipType.Rotate180FlipNone); break;
                case 6: bitmap.RotateFlip(RotateFlipType.Rotate90FlipNone); break;
                case 8: bitmap.RotateFlip(RotateFlipType.Rotate270FlipNone); break;
            }
            return bitmap;
        }

        private static void SaveAsJpeg(Image image, Stream target, long quality)
        {
            ImageCodecInfo encoder = GetEncoder(ImageFormat.Jpeg);
            if (encoder == null) throw new InvalidOperationException("Кодек JPEG недоступен.");
            using (var parameters = new EncoderParameters(1))
            {
                parameters.Param[0] = new EncoderParameter(Encoder.Quality, quality);
                image.Save(target, encoder, parameters);
            }
        }

        private static ImageCodecInfo GetEncoder(ImageFormat format)
        {
            foreach (var codec in ImageCodecInfo.GetImageDecoders())
                if (codec.FormatID == format.Guid) return codec;
            return null;
        }
    }
}
