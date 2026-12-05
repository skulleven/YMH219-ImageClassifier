using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Vision;

namespace ImageClassifier
{
    public partial class Form1 : Form
    {
        private readonly ImageClassifierService _classifier = new ImageClassifierService();
        public Form1()
        {
            InitializeComponent();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            try
            {
                _classifier.LoadModel("model.zip");
                label1.Text = "Durum: Model (model.zip) yüklendi.";
            }
            catch (FileNotFoundException ex)
            {
                MessageBox.Show($"Model dosyası bulunamadı: {ex.FileName}. Lütfen modeli eğitip kaydedin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Bir hata oluştu: {ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async void button3_Click(object sender, EventArgs e) // Train Model
        {
            using FolderBrowserDialog fbd = new FolderBrowserDialog
            {
                Description = "Select the dataset folder"
            };
            if (fbd.ShowDialog() != DialogResult.OK)
                return;

            button3.Enabled = false;
            button1.Enabled = false;
            label1.MaximumSize = new Size(279, 30);

            var progress = new Progress<string>(status =>
            {
                label1.Text = $"Durum: {status}";
            });

            try
            {
                await _classifier.TrainAndSaveModelAsync(fbd.SelectedPath, "model.zip", progress);
            }
            catch (Exception ex)
            {
                label1.Text = $"Durum: Hata - {ex.Message}";
                MessageBox.Show($"Model eğitilirken hata oluştu: {ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                button3.Enabled = true;
                button1.Enabled = true;
            }
        }

        private void button1_Click(object sender, EventArgs e) // Select File
        {
            using OpenFileDialog ofd = new OpenFileDialog
            {
                Title = "Select an image file",
                Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp;*.gif|All Files|*.*"
            };
            if (ofd.ShowDialog() != DialogResult.OK)
                return;

            try
            {
                // 1. Modelden tahmini ve tüm skorları al
                var (label, confidence, allScores) = _classifier.Predict(ofd.FileName);

                // 2. Çerçeveli ve yazılı yeni görseli oluştur
                Bitmap framedImage = ImageAnnotator.DrawPredictionOverlay(ofd.FileName, label, confidence);

                // 3. Önceki görseli bellekten temizleyip yenisini PictureBox'a ata
                pictureBox1.Image?.Dispose();
                pictureBox1.Image = framedImage;

                // 4. Arayüz etiketlerini güncelle
                label1.Text = $"Tahmin: {label} (Emin Olma Oranı: %{confidence * 100:F2})";

                listBox1.Items.Clear();
                foreach (var item in allScores.OrderByDescending(x => x.Value))
                {
                    listBox1.Items.Add($"{item.Key}: %{item.Value * 100:F2}");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Görüntü işlenirken hata oluştu: {ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
