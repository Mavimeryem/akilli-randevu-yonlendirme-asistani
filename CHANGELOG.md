# Değişiklik Günlüğü

Sürüm numaraları [Anlamsal Sürümleme](https://semver.org/lang/tr/) kurallarına uyar.

## [1.2.0] – 2026-12-10 · İl seçimi, rol sekmeli giriş, ortada bildirimler
### Eklendi
- **Randevuda il seçimi:** İl → bölüm → doktor → gün. Yeni `Hastaneler` tablosu (ad, il) ve `Doktorlar.HastaneId` (migration `IlVeHastane`); örnek veride 3 il (Bingöl, Elazığ, Diyarbakır). Doktor listesinde hastane adı; seçilen ilde olmayan bölüm için uyarı.
- **Rol sekmeli giriş:** Hasta / Doktor / Yönetici girişi sekmeleri; sekme hesabın rolüyle uyuşmazsa oturum açılmaz ve doğru sekme söylenir. Ana sayfada üç giriş kartı.
- **Ortada açılan bildirimler:** işlem mesajları ve okunmamış yeni bildirimler ekranın ortasında pencere olarak; aynı bildirim tekrar gösterilmez, "Okundu say" bulunulan sayfada kalır.

### Değişti
- **Belirti şiddeti yazılarak da girilir:** kaydırıcının yanındaki 1–10 sayı kutusu forma giden değerdir; ikisi birbirini günceller, şiddet değişince belirti otomatik işaretlenir.

## [1.1.0] – 2026-11-28 · Sohbet asistanı
### Eklendi
- **Sohbet asistanı:** her sayfanın sağ alt köşesinde "Asistan" balonu; site kullanımıyla ilgili soruları cevaplar, ilgili sayfaya bağlantı verir. Acil ifadelerde yapay zekâ çağrılmadan 112 uyarısı; yapay zekâ yoksa ya da hata verirse kural tabanlı cevap; kişisel veri maskeleme; izinli sayfa listesi; 10 dakikada 20 mesaj sınırı; sohbet sunucuda saklanmaz. 24 test. Toplam 217 test, satır kapsamı %89,7.

## [1.0.1] – 2026-11-28 · Teslim öncesi tamamlama
### Eklendi
- **Takvim bildirimi (H9 "Takvim Bildirim"):** Randevularım sayfasında "Takvime ekle"; randevu `.ics` (RFC 5545) dosyası olarak iner, telefon takvimi 1 gün ve 1 saat önce hatırlatır. 9 test.
- **Yeni arayüz tasarımı:** petrol mavisi/turkuaz tema, sabit üst menü, karşılama alanı, ikonlu kartlar, giriş/kayıt panelleri, yumuşak durum rozetleri.
- **Şifremi unuttum:** e-postaya 6 haneli kod (özeti saklanır, 15 dk, 5 deneme, tek kullanımlık, dakikada 1 istek); kodla yeni şifre; şifre değişince bildirim. 13 test.
- **Final raporu:** [docs/final-rapor.md](docs/final-rapor.md).

### Değişti
- Yerel canlı demo verisi (`veri/`) `.gitignore` ile depo dışında tutuluyor.
- Test sayısı 193, satır kapsamı %89,6.

## [1.0.0] – 2026-11-17 · Final sürüm
### Eklendi
- **H9 – Bildirim:** uygulama içi bildirimler; Brevo REST API ile e-posta (giden kutusu deseni, tekrar deneme, 429/5xx yönetimi); randevudan 24 saat önce hatırlatma; arka plan servisi; anahtar ortam değişkeninde.
- **H10 – Yapay zekâ:** Claude API ile serbest metinden bölüm önerisi, gerekçe ve güven düzeyi; JSON şeması ve sunucu tarafı doğrulama; kişisel veri maskeleme; açık onay; kural tabanlı öneriye geri dönüş; her çağrının kaydı.
- **H11 – Hasta geçmişi:** randevu, belirti ve not zaman çizelgesi; rol ve ilişkiye göre erişim; tarih/tür/durum/bölüm filtreleri; erişim izi; doktor muayene notu.
- **H12 – İstatistik ve sıra panosu:** bölüm yoğunluğu, doluluk, iptal ve gelmeme oranları, gün/saat ısı haritası, bekleme süresi; CSV dışa aktarma; maskeli adlarla canlı sıra panosu.
- **H13 – Test:** 164 test (birim, sınır, bileşen, web, uçtan uca); kapsam raporu; hata listesi.
- **H14 – Dağıtım ve belgeler:** Dockerfile, Render Blueprint, `/saglik`, proxy arkasında HTTPS, kalıcı oturum anahtarları, demo modu; erişilebilirlik iyileştirmeleri; Türkçe hata ve gizlilik sayfaları; README ve teknik dokümantasyon.
- **H15 – Final:** uçtan uca doğrulama listesi, final demo senaryosu, sunum taslağı, `v1.0.0` etiketi.

### Düzeltildi
- H-03: Hasta belirti kayıtlarında saat, sunucunun saat dilimine göre gösteriliyordu (bulutta 3 saat kayma). Ayrıntılar: [docs/hata-listesi.md](docs/hata-listesi.md).
- Hafta 8 belgelerindeki yüzde hesabı ve şifre algoritması adı düzeltildi.

## [0.8.0] – 2026-11-12 · Ara sürüm (vize)
### Eklendi
- **H3–H4:** katmanlı mimari, EF Core + SQLite veri modeli, migration'lar, sentetik veri.
- **H5:** kayıt, giriş, PBKDF2 şifre hash'i, rol tabanlı yetki, giriş kilidi.
- **H6:** çalışma saatlerine göre slot üretimi, çakışma kontrolü, randevu durum makinesi.
- **H7:** belirti girişi, ağırlıklı puanla bölüm önerisi, acil durum uyarısı.
- **H8:** modüllerin entegrasyonu, demo senaryosu, ilerleme raporu.
