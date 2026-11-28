using System.Text;
using AkilliRandevu.Entities.Concrete;
using AkilliRandevu.Entities.Enums;

namespace AkilliRandevu.Business.Bildirimler;

/// <summary>
/// Takvim bildirimi (Hafta 9): randevuyu iCalendar (.ics, RFC 5545) dosyası olarak üretir. Dosya telefon ya da
/// bilgisayar takvimine (Google, Apple, Outlook) eklenince takvim uygulaması randevudan 1 gün ve 1 saat önce
/// kendi bildirimini gösterir. Dış servis ya da API anahtarı gerektirmez.
/// </summary>
public static class TakvimDosyasi
{
    private const string Satir = "\r\n"; // RFC 5545: satır sonu CRLF olmalı

    /// <param name="baslangicUtc">Randevu başlangıcı, UTC (poliklinik saatinden <c>ISaat.UtcyeCevir</c> ile).</param>
    /// <param name="bitisUtc">Randevu bitişi, UTC.</param>
    /// <param name="olusturmaUtc">Dosyanın üretildiği an, UTC (DTSTAMP).</param>
    public static string Olustur(Randevu r, DateTime baslangicUtc, DateTime bitisUtc, DateTime olusturmaUtc)
    {
        var doktor = $"{r.Doktor.Unvan} {r.Doktor.Kullanici.Ad} {r.Doktor.Kullanici.Soyad}".Trim();
        var bolum = r.Doktor.Bolum.Ad;
        var iptal = r.Durum == RandevuDurumu.IptalEdildi;

        var sb = new StringBuilder();
        void Ekle(string s) => sb.Append(Katla(s)).Append(Satir);

        Ekle("BEGIN:VCALENDAR");
        Ekle("VERSION:2.0");
        Ekle("PRODID:-//Akilli Randevu Asistani//TR");
        Ekle("CALSCALE:GREGORIAN");
        Ekle(iptal ? "METHOD:CANCEL" : "METHOD:PUBLISH");
        Ekle("BEGIN:VEVENT");
        Ekle($"UID:randevu-{r.Id}@akilli-randevu");
        Ekle($"DTSTAMP:{Utc(olusturmaUtc)}");
        Ekle($"DTSTART:{Utc(baslangicUtc)}");
        Ekle($"DTEND:{Utc(bitisUtc)}");
        Ekle($"SUMMARY:{Kacis($"{bolum} randevusu")}");
        Ekle($"LOCATION:{Kacis($"{bolum} Polikliniği")}");
        Ekle($"DESCRIPTION:{Kacis($"Doktor: {doktor}\nDurum: {DurumAdi(r.Durum)}\nRandevunuza 10 dakika önce gelmeniz önerilir. İptal için Randevularım sayfasını kullanın.")}");
        Ekle($"STATUS:{r.Durum switch
        {
            RandevuDurumu.IptalEdildi => "CANCELLED",
            RandevuDurumu.Beklemede => "TENTATIVE",
            _ => "CONFIRMED"
        }}");

        if (!iptal)
        {
            foreach (var (once, metin) in new[] { ("-P1D", "Yarın"), ("-PT1H", "1 saat sonra") })
            {
                Ekle("BEGIN:VALARM");
                Ekle("ACTION:DISPLAY");
                Ekle($"TRIGGER:{once}");
                Ekle($"DESCRIPTION:{Kacis($"{metin} {bolum} randevunuz var.")}");
                Ekle("END:VALARM");
            }
        }

        Ekle("END:VEVENT");
        Ekle("END:VCALENDAR");
        return sb.ToString();
    }

    public static string DosyaAdi(Randevu r) => $"randevu-{r.Id}.ics";

    private static string Utc(DateTime t) => t.ToString("yyyyMMdd'T'HHmmss'Z'");

    /// <summary>RFC 5545 metin kaçışı: ters bölü, noktalı virgül, virgül ve satır sonu.</summary>
    public static string Kacis(string s) => s
        .Replace("\\", "\\\\")
        .Replace(";", "\\;")
        .Replace(",", "\\,")
        .Replace("\r\n", "\\n")
        .Replace("\n", "\\n");

    /// <summary>RFC 5545: 75 bayttan uzun satırlar bölünür, devam satırı bir boşlukla başlar (UTF-8 karakter bölünmez).</summary>
    public static string Katla(string satir)
    {
        if (Encoding.UTF8.GetByteCount(satir) <= 75)
            return satir;

        var sb = new StringBuilder();
        var bayt = 0;
        var sinir = 75;
        foreach (var ch in satir.EnumerateRunes())
        {
            var n = ch.Utf8SequenceLength;
            if (bayt + n > sinir)
            {
                sb.Append(Satir).Append(' ');
                bayt = 0;
                sinir = 74; // devam satırındaki boşluk da sayılır
            }
            sb.Append(ch.ToString());
            bayt += n;
        }
        return sb.ToString();
    }

    private static string DurumAdi(RandevuDurumu d) => d switch
    {
        RandevuDurumu.Beklemede => "Doktor onayı bekleniyor",
        RandevuDurumu.Onaylandi => "Onaylandı",
        RandevuDurumu.IptalEdildi => "İptal edildi",
        RandevuDurumu.Tamamlandi => "Tamamlandı",
        RandevuDurumu.Gelmedi => "Gelmedi",
        _ => d.ToString()
    };
}
