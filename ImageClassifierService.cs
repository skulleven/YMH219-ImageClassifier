using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Vision;
using System;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Text;

namespace ImageClassifier
{
    public static class ImageAnnotator
    {
        public static Bitmap DrawPredictionOverlay(string imagePath, string label, float confidence)
        {
            // Dosya kilidini önlemek için görseli bellek üzerinden kopyalayarak aç
            using var original = new Bitmap(imagePath);
            var annotated = new Bitmap(original.Width, original.Height);

            using (Graphics g = Graphics.FromImage(annotated))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

                // Orijinal görseli yeni Bitmap'e çiz
                g.DrawImage(original, 0, 0, original.Width, original.Height);

                // Güven oranına göre çerçeve rengi seç (%80 üstü yeşil, %50-80 turuncu, altı kırmızı)
                Color frameColor = confidence >= 0.80f ? Color.FromArgb(46, 204, 113)
                                 : confidence >= 0.50f ? Color.FromArgb(243, 156, 18)
                                 : Color.FromArgb(231, 76, 60);

                // Görsel boyutuna orantılı çerçeve kalınlığı ve yazı boyutu
                int borderWidth = Math.Max(4, Math.Min(original.Width, original.Height) / 60);
                float fontSize = Math.Max(12f, Math.Min(original.Width, original.Height) / 22f);

                // 1. Dış Çerçeveyi Çiz
                using (Pen borderPen = new Pen(frameColor, borderWidth))
                {
                    borderPen.Alignment = PenAlignment.Inset;
                    g.DrawRectangle(borderPen, 0, 0, original.Width, original.Height);
                }

                // 2. Etiket ve Yüzde Metnini Hazırla
                string badgeText = $"{label.ToUpper()}  %{confidence * 100:F1}";
                using Font font = new Font("Segoe UI", fontSize, FontStyle.Bold);
                SizeF textSize = g.MeasureString(badgeText, font);

                int padding = borderWidth + 6;
                RectangleF badgeRect = new RectangleF(
                    borderWidth,
                    borderWidth,
                    textSize.Width + padding * 2,
                    textSize.Height + padding
                );

                // 3. Sol Üst Köşeye Etiket Arka Plan Kutusu ve Yazıyı Çiz
                using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(220, frameColor)))
                {
                    g.FillRectangle(bgBrush, badgeRect);
                }

                using (SolidBrush textBrush = new SolidBrush(Color.White))
                {
                    g.DrawString(badgeText, font, textBrush, badgeRect.X + padding, badgeRect.Y + (padding / 2f));
                }
            }

            return annotated;
        }
    }
    public class ImageData
    {
        public string ImagePath { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
    }

    public class ImagePrediction
    {
        [ColumnName("PredictedLabel")]
        public string PredictedLabel { get; set; } = string.Empty;

        [ColumnName("Score")]
        public float[] Score { get; set; } = Array.Empty<float>();
    }
    public class ImageClassifierService
    {
        private readonly MLContext _mlContext;
        private ITransformer? _trainedModel;
        private PredictionEngine<ImageData, ImagePrediction>? _predictionEngine;

        public ImageClassifierService()
        {
            _mlContext = new MLContext(seed: 1);
        }

        // Veri seti klasöründen modeli asenkron olarak eğitip .zip olarak kaydeder
        public Task TrainAndSaveModelAsync(
            string datasetFolderPath,
            string modelSavePath,
            IProgress<string>? progress = null,
            CancellationToken cancellationToken = default)
        {
            return Task.Run(() => TrainAndSaveModel(datasetFolderPath, modelSavePath, progress, cancellationToken), cancellationToken);
        }

        // Veri seti klasöründen modeli eğitip .zip olarak kaydeder
        public void TrainAndSaveModel(
            string datasetFolderPath,
            string modelSavePath,
            IProgress<string>? progress = null,
            CancellationToken cancellationToken = default)
        {
            progress?.Report("Görseller klasörden taranıyor...");
            cancellationToken.ThrowIfCancellationRequested();

            var images = LoadImagesFromDirectory(datasetFolderPath).ToList();
            if (images.Count == 0)
                throw new InvalidOperationException("Seçilen klasörde desteklenen bir görsel (.jpg, .jpeg, .png) bulunamadı.");

            int classCount = images.Select(i => i.Label).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            progress?.Report($"{images.Count} görsel ({classCount} sınıf) bulundu. Veri seti oluşturuluyor...");
            cancellationToken.ThrowIfCancellationRequested();

            IDataView fullData = _mlContext.Data.LoadFromEnumerable(images);

            progress?.Report("Veri seti karıştırılıyor...");
            IDataView shuffledData = _mlContext.Data.ShuffleRows(fullData);
            cancellationToken.ThrowIfCancellationRequested();

            // Görsel dosyalarını ham byte dizisi olarak "Image" sütununa yükle
            progress?.Report("Görseller yükleme hattına ekleniyor...");
            var imageLoaderTransformer = _mlContext.Transforms
                .LoadRawImageBytes(
                    outputColumnName: "Image",
                    imageFolder: null,
                    inputColumnName: nameof(ImageData.ImagePath))
                .Fit(shuffledData);

            IDataView dataWithImages = imageLoaderTransformer.Transform(shuffledData);
            cancellationToken.ThrowIfCancellationRequested();

            // Etiketleri tek bir eşleme ile anahtara dönüştür (eğitim ve doğrulama setleri aynı anahtarları paylaşsın)
            progress?.Report("Sınıf etiketleri anahtarlara dönüştürülüyor...");
            var labelKeyTransformer = _mlContext.Transforms.Conversion
                .MapValueToKey(
                    inputColumnName: nameof(ImageData.Label),
                    outputColumnName: "LabelAsKey")
                .Fit(dataWithImages);

            IDataView preprocessedData = labelKeyTransformer.Transform(dataWithImages);
            cancellationToken.ThrowIfCancellationRequested();

            // %80 Eğitim, %20 Doğrulama olarak ayır
            progress?.Report("Veri seti %80 eğitim / %20 doğrulama olarak ayrılıyor...");
            var trainTestSplit = _mlContext.Data.TrainTestSplit(preprocessedData, testFraction: 0.2);
            IDataView trainData = trainTestSplit.TrainSet;
            IDataView validationData = trainTestSplit.TestSet;
            cancellationToken.ThrowIfCancellationRequested();

            const int totalEpochs = 30;
            var options = new ImageClassificationTrainer.Options()
            {
                FeatureColumnName = "Image",
                LabelColumnName = "LabelAsKey",
                Arch = ImageClassificationTrainer.Architecture.MobilenetV2,
                Epoch = totalEpochs,
                BatchSize = 10,
                LearningRate = 0.01f,
                ValidationSet = validationData,
                MetricsCallback = metrics =>
                {
                    if (metrics.Bottleneck != null)
                    {
                        progress?.Report($"Özellik çıkarımı ({metrics.Bottleneck.DatasetUsed}): Görsel #{metrics.Bottleneck.Index}");
                    }
                    else if (metrics.Train != null)
                    {
                        progress?.Report($"Eğitim ({metrics.Train.DatasetUsed}) - Epoch {metrics.Train.Epoch}/{totalEpochs} | Doğruluk: %{metrics.Train.Accuracy * 100:F1} | Kayıp: {metrics.Train.CrossEntropy:F4}");
                    }
                }
            };

            var trainingPipeline = _mlContext.MulticlassClassification.Trainers.ImageClassification(options)
                .Append(_mlContext.Transforms.Conversion.MapKeyToValue("PredictedLabel"));

            progress?.Report("Model eğitimi başlatılıyor (MobilenetV2)...");
            ITransformer trainedClassifier = trainingPipeline.Fit(trainData);
            cancellationToken.ThrowIfCancellationRequested();

            // Kaydedilen model doğrudan ImagePath ile tahmin yapabilsin diye görsel yükleyiciyi modele ekle
            progress?.Report("Model diske kaydediliyor...");
            _trainedModel = imageLoaderTransformer.Append(trainedClassifier);
            _mlContext.Model.Save(_trainedModel, shuffledData.Schema, modelSavePath);

            progress?.Report("Tahmin motoru hazırlanıyor...");
            _predictionEngine = _mlContext.Model.CreatePredictionEngine<ImageData, ImagePrediction>(_trainedModel);

            progress?.Report($"Eğitim tamamlandı! ({images.Count} görsel, {classCount} sınıf)");
        }

        // Kaydedilmiş .zip modelini yükler
        public void LoadModel(string modelPath)
        {
            if (!File.Exists(modelPath))
                throw new FileNotFoundException("Eğitilmiş model dosyası bulunamadı.", modelPath);

            _trainedModel = _mlContext.Model.Load(modelPath, out _);
            _predictionEngine = _mlContext.Model.CreatePredictionEngine<ImageData, ImagePrediction>(_trainedModel);
        }

        // Tek bir görsel için tahmin ve güven skorunu döndürür
        public (string Label, float Confidence, Dictionary<string, float> AllScores) Predict(string imagePath)
        {
            if (_predictionEngine == null)
                throw new InvalidOperationException("Model henüz yüklenmedi veya eğitilmedi.");

            if (!File.Exists(imagePath))
                throw new FileNotFoundException("Seçilen görüntü dosyası bulunamadı.", imagePath);

            var input = new ImageData { ImagePath = imagePath };
            var prediction = _predictionEngine.Predict(input);

            // Sınıf isimlerini model şemasından çek
            var labelNames = GetSlotNames();
            var allScores = new Dictionary<string, float>();

            for (int i = 0; i < prediction.Score.Length; i++)
            {
                string className = i < labelNames.Length ? labelNames[i] : $"Sınıf {i}";
                allScores[className] = prediction.Score[i];
            }

            float maxConfidence = prediction.Score.Length > 0 ? prediction.Score.Max() : 0f;
            return (prediction.PredictedLabel, maxConfidence, allScores);
        }

        private string[] GetSlotNames()
        {
            if (_trainedModel == null) return Array.Empty<string>();
            var schema = _predictionEngine!.OutputSchema;
            var column = schema.GetColumnOrNull("Score");
            if (column.HasValue && column.Value.HasSlotNames())
            {
                VBuffer<ReadOnlyMemory<char>> slotNames = default;
                column.Value.GetSlotNames(ref slotNames);
                return slotNames.DenseValues().Select(x => x.ToString()).ToArray();
            }
            return Array.Empty<string>();
        }

        private static IEnumerable<ImageData> LoadImagesFromDirectory(string folder)
        {
            var files = Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".png", StringComparison.OrdinalIgnoreCase));

            foreach (var file in files)
            {
                var label = Directory.GetParent(file)?.Name ?? "Bilinmeyen";
                yield return new ImageData { ImagePath = file, Label = label };
            }
        }
    }
}
