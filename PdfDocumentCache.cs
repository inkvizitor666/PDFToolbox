using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using PdfiumDoc = PdfiumViewer.PdfDocument;

namespace PdfToolbox
{
    /// <summary>
    /// Кэш открытых PDF-документов. Повторное открытие файла при каждом повороте
    /// или предпросмотре — самая дорогая операция, здесь она выполняется один раз.
    /// </summary>
    public static class PdfDocumentCache
    {
        private const int MaxDocuments = 8;

        private static readonly object Sync = new object();
        private static readonly Dictionary<string, Entry> Docs =
            new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        private sealed class Entry
        {
            public PdfiumDoc Document;
            public DateTime Modified;
            public DateTime LastUsed;
        }

        /// <summary>Возвращает открытый документ, переоткрывая его только если файл изменился.</summary>
        public static PdfiumDoc Get(string path)
        {
            lock (Sync)
            {
                DateTime modified = SafeWriteTime(path);

                if (Docs.TryGetValue(path, out var entry) && entry.Document != null)
                {
                    if (entry.Modified == modified)
                    {
                        entry.LastUsed = DateTime.UtcNow;
                        return entry.Document;
                    }
                    // файл перезаписан — перечитываем
                    DisposeQuietly(entry.Document);
                    Docs.Remove(path);
                }

                var doc = PdfiumDoc.Load(path);
                Docs[path] = new Entry { Document = doc, Modified = modified, LastUsed = DateTime.UtcNow };
                EvictIfNeeded();
                return doc;
            }
        }

        public static int GetPageCount(string path)
        {
            lock (Sync) return Get(path).PageCount;
        }

        public static SizeF GetPageSize(string path, int index)
        {
            lock (Sync) return Get(path).PageSizes[index];
        }

        /// <summary>Рендерит страницу. Вызывающий владеет возвращённым изображением.</summary>
        public static Image Render(string path, int index, int width, int height, int rotation = 0)
        {
            lock (Sync)
            {
                var doc = Get(path);
                var bmp = doc.Render(index, width, height, true);
                if (rotation != 0) bmp.RotateFlip(ToRotateFlip(rotation));
                return bmp;
            }
        }

        public static void Clear()
        {
            lock (Sync)
            {
                foreach (var entry in Docs.Values) DisposeQuietly(entry.Document);
                Docs.Clear();
            }
        }

        public static RotateFlipType ToRotateFlip(int rotation) => rotation switch
        {
            90 => RotateFlipType.Rotate90FlipNone,
            180 => RotateFlipType.Rotate180FlipNone,
            270 => RotateFlipType.Rotate270FlipNone,
            _ => RotateFlipType.RotateNoneFlipNone
        };

        // Вытесняем самый давно не использовавшийся документ
        private static void EvictIfNeeded()
        {
            while (Docs.Count > MaxDocuments)
            {
                string oldest = null;
                DateTime oldestTime = DateTime.MaxValue;
                foreach (var pair in Docs)
                {
                    if (pair.Value.LastUsed < oldestTime)
                    {
                        oldestTime = pair.Value.LastUsed;
                        oldest = pair.Key;
                    }
                }
                if (oldest == null) return;
                DisposeQuietly(Docs[oldest].Document);
                Docs.Remove(oldest);
            }
        }

        private static DateTime SafeWriteTime(string path)
        {
            try { return File.GetLastWriteTimeUtc(path); }
            catch { return DateTime.MinValue; }
        }

        private static void DisposeQuietly(IDisposable disposable)
        {
            try { disposable?.Dispose(); }
            catch { }
        }
    }
}