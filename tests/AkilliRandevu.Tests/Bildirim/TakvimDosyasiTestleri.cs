using System.Net;
using System.Text;
using AkilliRandevu.Business.Bildirimler;
using AkilliRandevu.Entities.Concrete;
using AkilliRandevu.Entities.Enums;
using AkilliRandevu.Tests.Entegrasyon;

namespace AkilliRandevu.Tests.Bildirim;

/// <summary>Hafta 9 – takvim bildirimi: randevunun .ics (RFC 5545) dosyası.</summary>
public class TakvimDosyasiTestleri
{
    private static Randevu OrnekRandevu(RandevuDurumu durum = RandevuDurumu.Onaylandi) => new()
    {
        Id = 42,
        BaslangicZamani = new DateTime(2026, 12, 1, 9, 0, 0),
        BitisZamani = new DateTime(2026, 12, 1, 9, 20, 0),
        Durum = durum,
        Doktor = new Doktor
        {
            Unvan = "Uzm. Dr.",
            Kullanici = new Kullanici { Ad = "Zeynep", Soyad = "Çelik" },
            Bolum = new Bolum { Ad = "Kardiyoloji" }
        }
    };

    // İstanbul UTC+3: 09:00 yerel = 06:00 UTC
    private static string Uret(RandevuDurumu durum = RandevuDurumu.Onaylandi) =>
        TakvimDosyasi.Olustur(OrnekRandevu(durum),
            new DateTime(2026, 12, 1, 6, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 1, 6, 20, 0, DateTimeKind.Utc),
            new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc));

    [Fact]
    public void Saatler_UTC_ve_zorunlu_alanlar_var()
    {
        var ics = Uret();

        Assert.StartsWith("BEGIN:VCALENDAR\r\n", ics);
        Assert.EndsWith("END:VCALENDAR\r\n", ics);
        Assert.Contains("DTSTART:20261201T060000Z\r\n", ics);
        Assert.Contains("DTEND:20261201T062000Z\r\n", ics);
        Assert.Contains("DTSTAMP:20261128T120000Z\r\n", ics);
        Assert.Contains("UID:randevu-42@akilli-randevu\r\n", ics);
        Assert.Contains("SUMMARY:Kardiyoloji randevusu\r\n", ics);
        Assert.Contains("STATUS:CONFIRMED", ics);
    }

    [Fact]
    public void Bir_gun_ve_bir_saat_once_iki_hatirlatma_var()
    {
        var ics = Uret();

        Assert.Equal(2, ics.Split("BEGIN:VALARM").Length - 1);
        Assert.Contains("TRIGGER:-P1D", ics);
        Assert.Contains("TRIGGER:-PT1H", ics);
    }

    [Fact]
    public void Iptal_edilen_randevu_iptal_olarak_isaretlenir_hatirlatma_icermez()
    {
        var ics = Uret(RandevuDurumu.IptalEdildi);

        Assert.Contains("METHOD:CANCEL", ics);
        Assert.Contains("STATUS:CANCELLED", ics);
        Assert.DoesNotContain("VALARM", ics);
    }

    [Fact]
    public void Beklemedeki_randevu_kesinlesmemis_olarak_isaretlenir()
    {
        Assert.Contains("STATUS:TENTATIVE", Uret(RandevuDurumu.Beklemede));
    }

    [Fact]
    public void Ozel_karakterler_kacislanir()
    {
        Assert.Equal(@"a\, b\; c\\d\ne", TakvimDosyasi.Kacis("a, b; c\\d\ne"));
    }

    [Fact]
    public void Uzun_satirlar_75_bayti_asmaz_ve_Turkce_karakter_bolunmez()
    {
        var uzun = "DESCRIPTION:" + string.Concat(Enumerable.Repeat("İşçi ğüşıöç ", 20));

        var katli = TakvimDosyasi.Katla(uzun);
        var satirlar = katli.Split("\r\n");

        Assert.True(satirlar.Length > 1);
        Assert.All(satirlar, s => Assert.True(Encoding.UTF8.GetByteCount(s) <= 75));
        Assert.All(satirlar.Skip(1), s => Assert.StartsWith(" ", s));
        Assert.Equal(uzun, string.Concat(satirlar.Select((s, i) => i == 0 ? s : s[1..])));
        Assert.All(Uret().Split("\r\n"), s => Assert.True(Encoding.UTF8.GetByteCount(s) <= 75));
    }
}

/// <summary>Takvime ekle indirmesi: yalnızca kendi randevusu.</summary>
public class TakvimeEkleWebTestleri : IClassFixture<WebFabrikasi>
{
    private readonly WebFabrikasi _f;

    public TakvimeEkleWebTestleri(WebFabrikasi f)
    {
        _f = f;
    }

    [Fact]
    public async Task Hasta_kendi_randevusunu_ics_olarak_indirir()
    {
        var c = _f.Istemci();
        await c.GirisYapAsync("hasta1@ornek.test");

        var y = await c.GetAsync("/Hasta/TakvimeEkle/7"); // hasta1, doktor1, 20.10.2026 09:00 (İstanbul)

        Assert.Equal(HttpStatusCode.OK, y.StatusCode);
        Assert.Equal("text/calendar", y.Content.Headers.ContentType!.MediaType);
        Assert.Contains("randevu-7.ics", y.Content.Headers.ContentDisposition!.ToString());
        var ics = await y.MetinAsync();
        Assert.Contains("DTSTART:20261020T060000Z", ics);
        Assert.Contains("Dahiliye", ics);
    }

    [Fact]
    public async Task Baskasinin_randevusu_404()
    {
        var c = _f.Istemci();
        await c.GirisYapAsync("hasta2@ornek.test");

        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync("/Hasta/TakvimeEkle/7")).StatusCode);
    }

    [Fact]
    public async Task Randevularim_sayfasinda_takvime_ekle_baglantisi_var()
    {
        var c = _f.Istemci();
        await c.GirisYapAsync("hasta1@ornek.test");

        var metin = await (await c.GetAsync("/Hasta/Randevularim")).MetinAsync();

        Assert.Contains("/Hasta/TakvimeEkle/7", metin);
    }
}
