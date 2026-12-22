using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Nayt1
{
    /// <summary>
    /// ONNX Runtime tabanlı glyph/rakam tanıyıcı.
    /// 6x9 boyutundaki glyph bitmap'lerini alır ve 0-9 arası döndürür.
    /// </summary>
    public class MlGlyphRecognizer : IGlyphRecognizer
    {
        private readonly InferenceSession _session;
        private readonly string _inputName;
        private readonly string _outputName;
        private readonly float[][] _inputShape;

        // Eğitilmiş model tensörü için sabit giriş boyutu
        // Model: SqueezeCNN-like, input: (1, 1, 28, 28) gri normalized
        // 6x9 glyph → 28x28 resize with bilinear interpolation + padding

        /// <summary>
        /// Yeni bir MlGlyphRecognizer örnekletir.
        /// </summary>
        /// <param name="modelPath">ONNX model dosyası yolu</param>
        /// <param name="inputName">Modelin giriş tensörü adı (örn: "input")</param>
        /// <param name="outputName">Modelin çıkış tensörü adı (örn: "output")</param>
        public MlGlyphRecognizer(string modelPath, string inputName = "input", string outputName = "output")
        {
            _inputName = inputName;
            _outputName = outputName;

            // Model dosyasının çözümleme içermesi gerekir
            var assembly = System.Reflection.Assembly.GetExecutingAssembly();
            string resourceName = "Nayt1.Models.digit_recognizer.onnx";

            // Dosya sisteminden de yüklemeye çalış
            using (var stream = System.IO.File.OpenRead(modelPath))
            using (var stream2 = assembly.GetManifestResourceStream(resourceName))
            {
                // Önce dosya sisteminden, yoksa embedded resource olarak
                _session = new InferenceSession(stream, new SessionOptions());
            }

            // Giriş şeklini bil (ORT model typically specifies this)
            _inputShape = new float[][]
            {
                new float[] { 1, 1, 28, 28 } // batch=1, channels=1, height=28, width=28
            };
        }

        /// <summary>
        /// Glyph bitmap'i tanıyarak rakamı (0-9) döndürür.
        /// Belirtilirse karar güveni birlikte döndürülür.
        /// </summary>
        /// <param name="glyphBitmap">6x9 boyutundaki glyph bitmap'i</param>
        /// <returns>Tahmin edilen rakam (0-9), garantisizse -1</returns>
        public int? Recognize(Bitmap glyphBitmap)
        {
            try
            {
                // 1. Glyph'i 28x28'e resize + normalize et
                var inputTensor = Preprocess(glyphBitmap);

                // 2. ONNX Runtime inference
                var outputs = _session.Run(
                    new[] { _session.LoadTensor(inputTensor, "float", new[] { 1, 1, 28, 28 }) },
                    new[] { _outputName }
                );

                // 3. Sonuçları parse et
                var outputTensor = outputs[0];
                var scores = outputTensor.AsSpan<float>().ToArray();

                // En yüksek skorlu sınıfı bul
                int bestClass = 0;
                float bestScore = scores[0];
                for (int i = 1; i < scores.Length; i++)
                {
                    if (scores[i] > bestScore)
                    {
                        bestScore = scores[i];
                        bestClass = i;
                    }
                }

                // Güven eşik değerine göre karar
                // (Model dependent: genellikle 0.5+ yeterli)
                if (bestScore > 0.5)
                    return bestClass;
                return -1; // Güven yetersiz
            }
            catch (Exception ex)
            {
                // Model yükleme/çalıştırma hatası - geleneksel yola dön
                Console.WriteLine($"ML recognition error: {ex.Message}");
                return -1;
            }
        }

        /// <summary>
        /// 6x9 glyph bitmap'ini 28x28 gri normalized tensöre dönüştürür.
        </summary>
        private float[] Preprocess(Bitmap glyphBitmap)
        {
            // 6x9'ı 28x28'e bilinear resize
            var resized = new Bitmap(28, 28, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(resized))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                g.DrawImage(glyphBitmap, new Rectangle(0, 0, 28, 28), new Rectangle(0, 0, glyphBitmap.Width, glyphBitmap.Height), GraphicsUnit.Pixel);
            }

            // Gri tonlamaya çevir ve normalize et
            float[] pixels = new float[28 * 28];
            for (int y = 0; y < 28; y++)
            {
                for (int x = 0; x < 28; x++)
                {
                    Color c = resized.GetPixel(x, y);
                    // Gri ortalaması, 0-1 arasına normalize
                    float gray = (c.R + c.G + c.B) / 3.0f / 255.0f;
                    // Invert: game has black on white, we want white on dark
                    // Glyph ink = white on black -> invert to 0=black, 1=white
                    pixels[y * 28 + x] = 1.0f - gray;
                }
            }

            return pixels;
        }
    }

    /// <summary>
    /// Glyph tanıyıcı arayüzü - geleneksel ve ML implementasyonları arasında paylaşım.
    /// </summary>
    public interface IGlyphRecognizer
    {
        /// <summary>
        /// Glyph bitmap'inden rakamı tanır. Güvandsızsa null döndürür.
        /// </summary>
        /// <param name="glyphBitmap">Tanınacak glyph bitmap'i</param>
        /// <returns>Tahmin edilen rakam (0-9) veya null (güven yetersiz)</returns>
        int? Recognize(Bitmap glyphBitmap);
    }
}