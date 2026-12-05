# YMH219 - ImageClassifier (ML.NET ile Görüntü Sınıflandırma)

**C#**, **.NET Windows Forms** ve **ML.NET** kullanarak bilgisayar donanım ve çevre birimlerine ait görselleri sınıflandıran masaüstü uygulamasıdır.

---

## Öğrenci Bilgileri

- Ad Soyad: `Melik Buğra Kara`
- Öğrenci Numarası: `250541110`

---

## Kullanılan Teknolojiler ve NuGet Paketleri

- **Dil & Çatı:** C# / .NET (`net10.0-windows`, Windows Forms)
- **IDE:** Visual Studio
- **NuGet Paketleri:**
  - `Microsoft.ML` (`6.0.0`)
  - `Microsoft.ML.Vision` (`6.0.0`)
  - `Microsoft.ML.ImageAnalytics` (`6.0.0`)
  - `SciSharp.TensorFlow.Redist` (`2.10.0`) — CPU tabanlı TensorFlow çalışma zamanı
  - `Microsoft.OData.ModelBuilder` (`3.0.0`)

---

## Veri Seti ve Eğitim Ortamı

- **Veri Seti Kaynağı:** [PC Parts Images Dataset [Classification]](https://www.kaggle.com/datasets/asaniczka/pc-parts-images-dataset-classification) — **asaniczka** (Kaggle)
- **Veri Seti Lisansı ve Telif Hakkı (Copyright):**
  - Veri seti **Open Data Commons Attribution License (ODC-By v1.0)** lisansı altında yayımlanmıştır.
  - ODC-By koşulları uyarınca veri seti paylaşılabilir ve uyarlanabilir; ancak oluşturucuya (`asaniczka`) ve Kaggle veri seti sayfasına atıf yapılması zorunludur.
  - Görseller Google Görseller üzerinden derlendiği için bireysel görsellere ait üçüncü taraf telif hakları saklı kalabilir; veri seti bu projede yalnızca eğitim/akademik amaçlı kullanılmıştır.
- Veri Seti Klasörü (`data/`): 14 farklı bilgisayar donanımı / çevre birimi kategorisinde toplam **3.279** görsel (~34,71 MB) içerir
- Veri Bölünmesi: %80 Eğitim / %20 Doğrulama (`TrainTestSplit`)
- Model Mimarisi: `MobilenetV2` (30 Epoch, Batch Size: 10, Learning Rate: `0.01`)
- Eğitim Ortamı: CPU (`SciSharp.TensorFlow.Redist` 2.10.0)

---

## Uygulamanın Temel Özellikleri

- Asenkron Model Eğitimi ve Canlı İlerleme Takibi
- `Select File` butonu ile `.jpg`, `.jpeg`, `.png`, `.bmp`, `.gif` formatlarında görsel seçilebilir.
- Görsel İşaretleme (`ImageAnnotator`)

---

## Kurulum ve Çalıştırma Adımları

1. Depoyu klonlayın:
   ```bash
   git clone https://github.com/<kullanici-adi>/YMH219-ImageClassifier.git
   cd YMH219-ImageClassifier
   ```
2. Projeyi **Visual Studio** ile `ImageClassifier.slnx` dosyasından açın (veya terminalden `dotnet restore` çalıştırın).
3. Uygulamayı derleyip başlatın (`F5` veya `dotnet run`).
4. İlk çalıştırmada henüz `model.zip` yoksa hata uyarısı kapatıldıktan sonra **Train Model** butonuna tıklayıp `data` klasörünü seçerek modeli eğitin.
5. Eğitim tamamlandıktan sonra **Select File** butonuna tıklayarak test etmek istediğiniz görseli seçin.

---

## Ekran Görüntüleri
<img width="661" height="429" alt="image" src="https://github.com/user-attachments/assets/e0f895e0-29e3-4869-b374-92ccee007376" />
<img width="697" height="416" alt="image" src="https://github.com/user-attachments/assets/c884376a-355f-4fa3-a532-85c347e4287a" />

---

## Bilinen Sınırlamalar ve Geliştirme Notları

Eğitim işlemi `SciSharp.TensorFlow.Redist` üzerinden CPU üzerinde çalıştığı için büyük veri setlerinde ve yüksek epoch değerlerinde eğitim süresi donanıma bağlı olarak uzayabilir.

