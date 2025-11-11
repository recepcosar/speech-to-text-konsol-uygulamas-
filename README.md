# Speech to Text Konsol Uygulaması

Bu proje, Windows üzerinde varsayılan mikrofondan alınan konuşmayı `System.Speech.Recognition` kullanarak metne çevirir ve `SendKeys` yardımıyla aktif pencerede klavye girişi gibi yazdırır.

## Gereksinimler
- Windows 10/11
- .NET 8 SDK
- Windows Speech Recognition desteği (örn. English – United States konuşma paketi)

## Kurulum
git clone https://github.com/recepcosar/speech-to-text-konsol-uygulamasi-.git
cd speech-to-text-konsol-uygulamasi-
dotnet restore## Çalıştırma
dotnet runUygulama arka planda varsayılan mikrofonu dinler. Tanıdığı metin aktif pencerede yazılır. `Ctrl + C` ile durdurabilirsiniz.

## Notlar
- Türkçe konuşma tanıyıcısı Windows’ta bulunmadığından English (US) gibi desteklenen bir dil paketi yüklenmelidir.
- Tanınan metin, SendKeys’in özel karakter kuralları uyarınca kaçışlanır.
