# DrapeForge • Türkçe

[English](../README.md) · [Test notları](TESTING.md)

[**DrapeForge.exe indir**](https://github.com/GoldbergLeon-design/DrapeForge/releases/download/v0.9.5-beta/DrapeForge.exe)

## FBX çıkarma

TPAC dosyasını aç, bir veya birkaç modeli işaretle ve **FBX çıkar** düğmesine bas. Çıktı klasörü otomatik açılır. Her modelin klasöründe FBX dosyası, bulunabilen DDS dokuları ve malzeme bilgileri yer alır. FBX dosyasını taşırken Dokular klasörünü de yanına al.

Bu işlem düzenleme için en yüksek ayrıntıdaki modeli iskeletsiz ve kemik ağırlıkları olmadan çıkarır. Blender kurman veya hedef mod seçmen gerekmez. Ekipmanı orijinal iskelet bağlantılarıyla oyuna aktarmak için doğrudan **Ekle** düğmesini kullan.

## Otomatik doku arama

Model önizlemede görünmesine rağmen aktarımda eksik doku hatası aldıysan yeni sürümde **Ekle** düğmesine tekrar bas. DrapeForge, dokuyu kimliğine göre kaynak paketin yakınında, Native paketlerinde, yüklü modlarda ve algıladığı Steam kütüphanelerindeki Workshop klasörlerinde arar. Aynı dokunun hem boş hem de tam kaydı varsa tam kaydı kullanır.

Arama bilgisayarında yapılır. Doku bulunamazsa sonuçlarda malzeme, doku yuvası ve doku kimliği görünür. Kaynak TPAC başka bir yerdeyse **Paket ekle** ile gösterebilirsin.

## Toplu seçim

<img src="select-tr.png" width="215" align="right" alt="Üç ekipman seçili">

Model adlarının yanındaki kutuları işaretle. Seçili sayısını kontrol edip **Ekle** düğmesine bas. **Tümünü seç** görünen sonuçları işaretler. **Temizle** işaretleri kaldırır.

### Kaldırma ve geri yükleme

Oyunu ve editörü kapat. Hedef modunu seçip **Ekipmanlar** bölümünü aç. Eşyaları işaretle, **Moddan kaldır** düğmesine bas ve listeyi kontrol ederek onayla. Kaldırma işlemi kayıtlı oyunları etkileyebilir.

Geri almak için **Ekipmanlar → Kaldırılanlar → Geri yükle** yolunu kullan. Araç doğrulayamadığı kayıtları salt okunur gösterir. Yedekleri modun DemirhaneYedek klasöründe tutar.

<br clear="right"/>

## Kurulum ve kullanım

1. Windows x64 bilgisayarında DrapeForge.exe dosyasını aç. .NET ve TPAC okuyucu uygulamaya dahil. İlk açılış birkaç saniye sürebilir.
2. Oyun ve Modding Kit kapalıyken hedef modu seç. Listede yoksa üç noktadan SubModule.xml içeren klasörü göster.
3. Aynı moda ait TPAC dosyalarını aynı klasörde tut. **TPAC aç** ile modeli içeren paketi seç. Ayrı klasördeki bağımlılıklar için **Paket ekle** düğmesini kullan.
4. Modeli seçip tahmin edilen türü kontrol et. **Ekle** düğmesine veya Enter tuşuna bas. Birden çok model için kutuları işaretle.
5. Sonuç panelinde eşya kimliğini ve arama adını kontrol et. Modu etkinleştirip tek oyunculu kampanyada dene. Araç envantere otomatik eşya vermez.

## Kumaş ve yedekler

Araç, özel çarpışma profili hedef modda bulunmazsa oyundaki uyumlu profili arar. Fizik verisi olmayan model için aynı geometri ve malzemeye sahip bir alternatif bulursa adını sonuçta gösterir. Alternatifin kemik ağırlıkları ve alt detay seviyeleri değişebilir. Uyumlu bir eşleşme yoksa hatalı modeli atlar.

Toplu aktarımdan önce modun bir kopyasını al. **Ekipmanlar → Modu tara** önceki aktarımlardaki eksik XML kayıtlarını ve desteklenen kumaş bağlantılarını denetler. Değiştirilen dosyaların yedekleri DemirhaneYedek içindedir. Yalnızca kullanım iznin olan içerikleri aktar. Oyun dosyaları dağıtıma dahil değildir.

Sürüm beta aşamasındadır. Eşya türü ada göre tahmin edilir. Silah parçaları tek başına tam eşya değildir. Çarpışmaların her animasyonda düzgün çalıştığını oyun içinde kontrol et.

Gövde zırhı, eldiven ve botlarda ilgili vücut bölgesi otomatik gizlenir. Önceki aktarımlar için Modu tara düğmesini kullan. Açık modellerde boşluk oluşabilir.


