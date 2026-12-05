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

        // Veri seti klasöründen modeli eğitip .zip olarak kaydeder
        public void TrainAndSaveModel(string datasetFolderPath, string modelSavePath)
        {
            var images = LoadImagesFromDirectory(datasetFolderPath);
            IDataView fullData = _mlContext.Data.LoadFromEnumerable(images);
            var shuffledData = _mlContext.Data.ShuffleRows(fullData);

            // %80 Eğitim, %20 Doğrulama olarak ayır
            var trainTestSplit = _mlContext.Data.TrainTestSplit(shuffledData, testFraction: 0.2);

            var preprocessingPipeline = _mlContext.Transforms.Conversion
                .MapValueToKey(
                    inputColumnName: "Label",
                    outputColumnName: "LabelAsKey");

            IDataView trainData = preprocessingPipeline.Fit(trainTestSplit.TrainSet).Transform(trainTestSplit.TrainSet);
            IDataView validationData = preprocessingPipeline.Fit(trainTestSplit.TestSet).Transform(trainTestSplit.TestSet);

            var options = new ImageClassificationTrainer.Options()
            {
                FeatureColumnName = "Image",
                LabelColumnName = "LabelAsKey",
                Arch = ImageClassificationTrainer.Architecture.MobilenetV2,
                Epoch = 30,
                BatchSize = 10,
                LearningRate = 0.01f,
                ValidationSet = validationData
            };

            var trainingPipeline = _mlContext.MulticlassClassification.Trainers.ImageClassification(options)
                .Append(_mlContext.Transforms.Conversion.MapKeyToValue("PredictedLabel"));

            _trainedModel = trainingPipeline.Fit(trainData);
            _mlContext.Model.Save(_trainedModel, trainData.Schema, modelSavePath);
            _predictionEngine = _mlContext.Model.CreatePredictionEngine<ImageData, ImagePrediction>(_trainedModel);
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
