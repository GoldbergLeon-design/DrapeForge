# DrapeForge • Türkçe

[English](../README.md) · [Test notları](TESTING.md)

![DrapeForge Türkçe arayüz](tr.png)

## Kurulum ve kullanım

1. Windows x64 için .NET 11 Desktop Runtime kur. TpacTool_0.42.zip dosyasını uygulamanın yanına koy veya açılışta seç.
2. Oyun ve Modding Kit kapalıyken hedef modu seç. Listede yoksa üç noktadan SubModule.xml içeren klasörü göster.
3. Aynı moda ait TPAC dosyalarını aynı klasörde tut. **TPAC aç** ile modeli içeren paketi seç. Ayrı klasördeki bağımlılıklar için **Paket ekle** düğmesini kullan.
4. Modeli seçip tahmin edilen türü kontrol et. **Ekle** düğmesine veya Enter tuşuna bas. Birden çok model için Ctrl veya Shift kullan.
5. Sonuç panelinde eşya kimliğini ve arama adını kontrol et. Modu etkinleştirip tek oyunculu kampanyada dene. Araç envantere otomatik eşya vermez.

## Kumaş ve yedekler

Araç, özel çarpışma profili hedef modda bulunmazsa oyundaki uyumlu profili arar. Fizik verisi olmayan model için aynı geometri ve malzemeye sahip bir alternatif bulursa adını sonuçta gösterir. Alternatifin kemik ağırlıkları ve alt detay seviyeleri değişebilir. Uyumlu bir eşleşme yoksa hatalı modeli atlar.

Toplu aktarımdan önce modun bir kopyasını al. **Modu tara** önceki aktarımlardaki eksik XML kayıtlarını ve desteklenen kumaş bağlantılarını denetler. Değiştirilen dosyaların yedekleri DemirhaneYedek içindedir. Yalnızca kullanım iznin olan içerikleri aktar. Oyun dosyaları ve üçüncü taraf bağımlılıklar dağıtıma dahil değildir.

Sürüm beta aşamasındadır. Eşya türü ada göre tahmin edilir. Silah parçaları tek başına tam eşya değildir. Çarpışmaların her animasyonda düzgün çalıştığını oyun içinde kontrol et.

Gövde zırhı, eldiven ve botlarda ilgili vücut bölgesi otomatik gizlenir. Önceki aktarımlar için Modu tara düğmesini kullan. Açık modellerde boşluk oluşabilir.
