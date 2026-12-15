using System;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using PdfiumViewer;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

using PdfSharpDoc = PdfSharp.Pdf.PdfDocument;
using PdfiumDoc = PdfiumViewer.PdfDocument;

namespace PdfToolbox
{
    public static class PdfHelper
    {
        public static void MergePagesByOrder(List<PageItem> pages, string outputPath, IProgress<int> progress = null)
        {
            var docs = new Dictionary<string, PdfSharpDoc>();
            try
            {
                using (PdfSharpDoc output = new PdfSharpDoc())
                {
                    int total = pages.Count;
                    for (int i = 0; i < total; i++)
                    {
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

        public static void MergePdfs(List<string> inputFiles, string outputPath)
        {
            using (PdfSharpDoc outputDocument = new PdfSharpDoc())
            {
                foreach (string file in inputFiles)
                    using (PdfSharpDoc inputDocument = PdfReader.Open(file, PdfDocumentOpenMode.Import))
                        for (int i = 0; i < inputDocument.PageCount; i++)
                            outputDocument.AddPage(inputDocument.Pages[i]);
                outputDocument.Save(outputPath);
            }
        }

        public static void SplitPdf(string inputPath, string outputFolder, IProgress<int> progress = null)
        {
            Directory.CreateDirectory(outputFolder);
            using (PdfSharpDoc inputDocument = PdfReader.Open(inputPath, PdfDocumentOpenMode.Import))
            {
                int total = inputDocument.PageCount;
                for (int i = 0; i < total; i++)
                {
                    using (PdfSharpDoc outputDocument = new PdfSharpDoc())
                    {
                        outputDocument.AddPage(inputDocument.Pages[i]);
                        outputDocument.Save(Path.Combine(outputFolder, $"Page_{i + 1}.pdf"));
                    }
                    progress?.Report((i + 1) * 100 / total);
                }
            }
        }

        public static void ImagesToPdf(List<string> imageFiles, string outputPath)
        {
            var streams = new List<Stream>();
            try
            {
                using (PdfSharpDoc document = new PdfSharpDoc())
                {
                    foreach (string imgFile in imageFiles)
                    {
                        PdfPage page = document.AddPage();
                        byte[] bytes = File.ReadAllBytes(imgFile);
                        var ms = new MemoryStream(bytes, 0, bytes.Length, false, true);
                        streams.Add(ms);
                        XImage image = XImage.FromStream(ms);
                        page.Width = XUnit.FromPoint(image.PointWidth);
                        page.Height = XUnit.FromPoint(image.PointHeight);
                        using (XGraphics gfx = XGraphics.FromPdfPage(page))
                            gfx.DrawImage(image, 0, 0, page.Width.Point, page.Height.Point);
                    }
                    document.Save(outputPath);
                }
            }
            finally { foreach (var s in streams) s.Dispose(); }
        }

        public static void PdfToImages(string pdfPath, string outputFolder, int dpi = 150, int jpegQuality = 90, IProgress<int> progress = null)
        {
            Directory.CreateDirectory(outputFolder);
            double scale = dpi / 72.0;
            using (PdfiumDoc document = PdfiumDoc.Load(pdfPath))
            {
                int total = document.PageCount;
                for (int i = 0; i < total; i++)
                {
                    var pageSize = document.PageSizes[i];
                    int renderWidth = Math.Max(1, (int)(pageSize.Width * scale));
                    int renderHeight = Math.Max(1, (int)(pageSize.Height * scale));
                    using (var image = document.Render(i, renderWidth, renderHeight, true))
                    {
                        string savePath = Path.Combine(outputFolder, $"Page_{i + 1}.jpg");
                        var encoder = GetEncoder(ImageFormat.Jpeg);
                        var ep = new EncoderParameters(1);
                        ep.Param[0] = new EncoderParameter(Encoder.Quality, (long)jpegQuality);
                        image.Save(savePath, encoder, ep);
                    }
                    progress?.Report((i + 1) * 100 / total);
                }
            }
        }

        public static void CompressPdf(string inputPath, string outputPath, int jpegQuality = 75, int dpi = 150, IProgress<int> progress = null)
        {
            using (PdfiumDoc sourceDoc = PdfiumDoc.Load(inputPath))
            using (PdfSharpDoc outputDoc = new PdfSharpDoc())
            {
                double scale = dpi / 72.0;
                int total = sourceDoc.PageCount;

                for (int i = 0; i < total; i++)
                {
                    var pageSize = sourceDoc.PageSizes[i];
                    int renderWidth = Math.Max(1, (int)(pageSize.Width * scale));
                    int renderHeight = Math.Max(1, (int)(pageSize.Height * scale));

                    using (var renderedImage = sourceDoc.Render(i, renderWidth, renderHeight, true))
                    {
                        using (var jpgStream = new MemoryStream())
                        {
                            var encoder = GetEncoder(ImageFormat.Jpeg);
                            var ep = new EncoderParameters(1);
                            ep.Param[0] = new EncoderParameter(Encoder.Quality, (long)jpegQuality);
                            renderedImage.Save(jpgStream, encoder, ep);
                            jpgStream.Position = 0;

                            PdfPage page = outputDoc.AddPage();
                            XImage xImage = XImage.FromStream(jpgStream);
                            page.Width = XUnit.FromPoint(xImage.PointWidth);
                            page.Height = XUnit.FromPoint(xImage.PointHeight);

                            using (XGraphics gfx = XGraphics.FromPdfPage(page))
                                gfx.DrawImage(xImage, 0, 0, page.Width.Point, page.Height.Point);
                        }
                    }
                    progress?.Report((i + 1) * 100 / total);
                }

                outputDoc.Save(outputPath);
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
