# Final Raporu

**Proje:** P06 – Akıllı Randevu ve Poliklinik Yönlendirme Asistanı
**Ders:** Bilgisayar Uygulamaları I – Bingöl Üniversitesi
**Öğrenci:** Meryem MAVİ (251161042)
**Sürüm:** `v1.1.0` · **Depo:** https://github.com/Mavimeryem/akilli-randevu-yonlendirme-asistani

## 1. Özet
Hasta belirtilerini seçer ya da yazar; sistem kural tabanlı bir motorla (isteğe bağlı olarak yapay zekâ ile) uygun polikliniği ve aciliyeti önerir. Hasta boş bir saate randevu alır; doktor randevuyu yönetir ve muayene notu yazar; yönetici istatistikleri izler. Bildirimler uygulama içinde, e-postayla ve telefon takvimi üzerinden verilir. Uygulama Docker imajı olarak dağıtıma hazırdır ve her değişiklik otomatik testlerden geçer.

## 2. Haftalara göre teslimler
| Hafta | Konu | Teslim edilen | Belge |
|---|---|---|---|
| 3 | Kurulum, mimari, veri modeli | Katmanlı çözüm, ER diyagramı | [mimari.md](mimari.md), [ER-diyagrami.md](ER-diyagrami.md) |
| 4 | Veritabanı ve veri erişimi | EF Core + SQLite, migration, sentetik veri, repository'ler | [veritabani.md](veritabani.md) |
| 5 | Kullanıcı yönetimi | Kayıt/giriş, PBKDF2, 3 rol, giriş kilidi; (H15) e-postaya kodla şifre sıfırlama | [guvenlik-notu.md](guvenlik-notu.md) |
| 6 | Randevu takvimi | Slot üretimi, çakışma kontrolü, durum makinesi | [randevu-modulu.md](randevu-modulu.md) |
| 7 | Belirti ve yönlendirme | Ağırlıklı puanla bölüm önerisi, acil kuralları | [belirti-yonlendirme.md](belirti-yonlendirme.md) |
| 8 | Ara sürüm | Entegrasyon, demo, `v0.8.0` | [ilerleme-raporu.md](ilerleme-raporu.md), [demo-senaryosu.md](demo-senaryosu.md) |
| 9 | Harici API: bildirim | Brevo e-posta (tekrar deneme, hız sınırı, zaman aşımı), hatırlatma, takvim (.ics) | [bildirim-entegrasyonu.md](bildirim-entegrasyonu.md) |
| 10 | Yapay zekâ | Claude ile bölüm önerisi, gerekçe, güven, çıktı doğrulama, maskeleme; (H15) sağ altta sohbet asistanı | [yapay-zeka-bileseni.md](yapay-zeka-bileseni.md) |
| 11 | Hasta geçmişi | Zaman çizelgesi, filtreler, rol/ilişki tabanlı erişim, erişim izi | [hasta-gecmisi.md](hasta-gecmisi.md) |
| 12 | İstatistik ve sıra panosu | Yoğunluk, doluluk, iptal/gelmeme, ısı haritası, CSV, maskeli pano | [istatistik-ve-sira-panosu.md](istatistik-ve-sira-panosu.md) |
| 13 | Test ve hata ayıklama | Birim, sınır, entegrasyon, uçtan uca testler; hata listesi | [test-raporu.md](test-raporu.md), [hata-listesi.md](hata-listesi.md) |
| 14 | Dokümantasyon ve dağıtım | README, teknik doküman, Docker, Render, erişilebilirlik | [teknik-dokumantasyon.md](teknik-dokumantasyon.md), [kurulum.md](kurulum.md), [dagitim.md](dagitim.md) |
| 15 | Final entegrasyon | Uçtan uca doğrulama, eksik tamamlama (takvim bildirimi), yeni arayüz tasarımı, demo, sunum anahattı, `v1.0.0` / `v1.0.1` | [uctan-uca-dogrulama.md](uctan-uca-dogrulama.md), [final-demo-senaryosu.md](final-demo-senaryosu.md) |

## 3. Sayılarla proje
| Ölçü | Değer |
|---|---|
| Uygulama kodu (C#, migration hariç) | ~5.500 satır |
| Arayüz (Razor) | ~1.800 satır |
| Test kodu | ~2.200 satır |
| Otomatik test | **193** (hepsi geçiyor) |
| Satır kapsamı | **%89,6** |
| Veritabanı tablosu / migration | 13 / 4 |
| Controller | 11 |
| Belge | 22 |

## 4. Kalite güvencesi
- **Sürekli entegrasyon:** Her push'ta GitHub Actions derler, migration'ların modelle uyumunu kontrol eder, testleri çalıştırır, kapsamı ölçer, Docker imajını derleyip canlı ayarlarla duman testinden geçirir.
- **Test piramidi:** Saf iş kuralları birim testleriyle; servisler gerçek SQLite ile; sayfalar ve yetkiler gerçek HTTP istekleriyle; ana akışlar uçtan uca test ediliyor.
- **Bulunan ve düzeltilen hatalar:** [hata-listesi.md](hata-listesi.md). En öğreticisi H-03: sunucunun saat dilimi UTC olunca saatlerin 3 saat kayması.

## 5. Güvenlik ve KVKK
Tuzlu PBKDF2 parola hash'i, giriş kilidi, güvenli şifre sıfırlama (tek kullanımlık, süreli, deneme sınırlı kod), anti-forgery, sunucu tarafında rol ve sahiplik kontrolü, başkasının kaydına 404, hasta geçmişi erişim izi, yöneticiden tıbbi içeriğin gizlenmesi, sıra panosunda ve CSV'de ad maskeleme, yapay zekâya giden metinde kişisel veri maskeleme ve açık onay, gizli anahtarların yalnızca ortam değişkeninde tutulması. Bütün veriler sentetiktir.

## 6. Bilinen sınırlar
- Yapay zekâ ve e-posta, anahtar girilmezse kapalıdır; sistem kural tabanlı öneri ve uygulama içi bildirimle çalışır.
- SMS kanalı yok: e-posta ve takvim bildirimi seçildi (ücretsiz, anahtar gerektirmeyen takvim seçeneği dahil).
- Ücretsiz barındırmada disk kalıcı değil; gerçek kullanım için yönetilen veritabanı gerekir.
- Yönlendirme ağırlıkları ve yapay zekâ önerisi klinik olarak doğrulanmamıştır; sistem tanı koymaz.

## 7. Gelecek çalışmalar
Kalıcı veritabanı (PostgreSQL) ve yedekleme · SMS kanalı · doktor izin/nöbet takvimi · mobil uyumlu PWA · yönlendirme ağırlıklarının gerçek verilerle ayarlanması · KVKK için veri saklama süresi ve silme talebi ekranı.
