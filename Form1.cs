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

        private void button3_Click(object sender, EventArgs e) // Train Model
        {

        }

        private void button1_Click(object sender, EventArgs e) // Select File
        {

        }
    }
}
