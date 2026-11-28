using System.Net;
using System.Text.RegularExpressions;
using AkilliRandevu.Business.Bildirimler;
using AkilliRandevu.Business.Concrete;
using AkilliRandevu.Business.Dtos;
using AkilliRandevu.DataAccess.Concrete;
using AkilliRandevu.Entities.Concrete;
using AkilliRandevu.Tests.Entegrasyon;
using AkilliRandevu.Tests.Yardimcilar;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AkilliRandevu.Tests.Kurallar;

/// <summary>"Şifremi unuttum": e-postaya kod → yeni şifre (gerçek veritabanıyla).</summary>
public class SifreSifirlamaTestleri : IDisposable
{
    private const string Eposta = "hasta1@ornek.test"; // kullanıcı 12
    private readonly TestVeritabani _vt = new();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly AyarlanabilirZaman _zaman = new(new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero));
    private readonly YakalayanGonderici _gonderici = new();

    public void Dispose()
    {
        _cache.Dispose();
        _vt.Dispose();
    }

    private sealed class YakalayanGonderici : IEpostaGonderici
    {
        public List<EpostaMesaji> Gidenler { get; } = [];

        public Task<EpostaSonucu> GonderAsync(EpostaMesaji mesaj, CancellationToken ct = default)
        {
            Gidenler.Add(mesaj);
            return Task.FromResult(new EpostaSonucu(EpostaSonucTuru.Gonderildi, 1, "test-id"));
        }
    }

    private (SifreSifirlamaService Servis, KullaniciService Kullanici) Servisler(bool epostaAcik = true)
    {
        var db = _vt.YeniContext();
        var ayar = epostaAcik ? new EpostaAyarlari { ApiAnahtari = "test", GondericiAdres = "noreply@ornek.test" } : new EpostaAyarlari();
        var kullanicilar = new EfKullaniciRepository(db);
        var hasher = new Pbkdf2SifreHasher();
        var denemeler = new BellekGirisDenemeTakipcisi(_cache, _zaman);
        var bildirim = new BildirimService(new EfBildirimRepository(db), kullanicilar, Options.Create(ayar));
        return (
            new SifreSifirlamaService(kullanicilar, hasher, denemeler, _gonderici, bildirim, _cache, _zaman, Options.Create(ayar)),
            new KullaniciService(kullanicilar, new EfRepository<Hasta>(db), hasher, denemeler));
    }

    private string SonKod()
    {
        var m = Regex.Match(_gonderici.Gidenler.Last().Metin, @"kodunuz: (\d{6})");
        Assert.True(m.Success, "E-postada kod bulunamadı.");
        return m.Groups[1].Value;
    }

    private static string YanlisKod(string dogru) => dogru == "000000" ? "111111" : "000000";

    [Fact]
    public async Task Kod_eposta_ile_gelir_dogru_kodla_sifre_degisir_ve_yeni_sifreyle_giris_yapilir()
    {
        var (servis, kullanici) = Servisler();

        var istek = await servis.KodGonderAsync("  HASTA1@ornek.test ");
        Assert.Null(istek.BeklemeSaniye);
        Assert.Null(istek.DemoKodu);                      // e-posta açıkken kod asla dışarı verilmez
        var mesaj = Assert.Single(_gonderici.Gidenler);
        Assert.Equal(Eposta, mesaj.Alici);
        Assert.Contains("15 dakika", mesaj.Metin);

        var sonuc = await servis.SifreyiSifirlaAsync(Eposta, SonKod(), "YeniSifre42");

        Assert.True(sonuc.Basarili, sonuc.Hata);
        Assert.Equal(GirisDurumu.Basarili, (await kullanici.GirisYapAsync(Eposta, "YeniSifre42")).Durum);
        await using var db = _vt.YeniContext();
        Assert.True(await db.Bildirimler.AnyAsync(b => b.KullaniciId == 12 && b.Baslik == "Şifreniz değiştirildi"));
    }

    [Fact]
    public async Task Kod_tek_kullanimliktir()
    {
        var (servis, _) = Servisler();
        await servis.KodGonderAsync(Eposta);
        var kod = SonKod();

        Assert.True((await servis.SifreyiSifirlaAsync(Eposta, kod, "YeniSifre42")).Basarili);
        Assert.False((await servis.SifreyiSifirlaAsync(Eposta, kod, "BaskaSifre42")).Basarili);
    }

    [Fact]
    public async Task Kayitli_olmayan_epostaya_eposta_gitmez_ama_sonuc_ayni_gorunur()
    {
        var (servis, _) = Servisler();

        var sonuc = await servis.KodGonderAsync("yok@ornek.test");

        Assert.Equal(new SifreKoduSonucu(), sonuc);
        Assert.Empty(_gonderici.Gidenler);
    }

    [Fact]
    public async Task On_bes_dakika_sonra_kod_gecersizdir()
    {
        var (servis, _) = Servisler();
        await servis.KodGonderAsync(Eposta);
        var kod = SonKod();

        _zaman.IleriAl(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));

        var sonuc = await servis.SifreyiSifirlaAsync(Eposta, kod, "YeniSifre42");
        Assert.False(sonuc.Basarili);
        Assert.Contains("süresi dolmuş", sonuc.Hata);
    }

    [Fact]
    public async Task Bes_hatali_denemede_kod_iptal_olur_dogru_kod_da_artik_calismaz()
    {
        var (servis, _) = Servisler();
        await servis.KodGonderAsync(Eposta);
        var kod = SonKod();

        for (int i = 1; i <= 4; i++)
            Assert.Contains($"Kalan deneme hakkı: {5 - i}", (await servis.SifreyiSifirlaAsync(Eposta, YanlisKod(kod), "YeniSifre42")).Hata);
        Assert.Contains("iptal edildi", (await servis.SifreyiSifirlaAsync(Eposta, YanlisKod(kod), "YeniSifre42")).Hata);

        Assert.False((await servis.SifreyiSifirlaAsync(Eposta, kod, "YeniSifre42")).Basarili);
    }

    [Fact]
    public async Task Dakikada_bir_kod_istenebilir_yeni_kod_eskisini_gecersiz_kilar()
    {
        var (servis, _) = Servisler();
        await servis.KodGonderAsync(Eposta);
        var eskiKod = SonKod();

        var hemen = await servis.KodGonderAsync(Eposta);
        Assert.NotNull(hemen.BeklemeSaniye);
        Assert.Single(_gonderici.Gidenler);

        _zaman.IleriAl(TimeSpan.FromMinutes(1));
        await servis.KodGonderAsync(Eposta);
        var yeniKod = SonKod();
        Assert.Equal(2, _gonderici.Gidenler.Count);

        if (eskiKod != yeniKod)
            Assert.False((await servis.SifreyiSifirlaAsync(Eposta, eskiKod, "YeniSifre42")).Basarili);
        Assert.True((await servis.SifreyiSifirlaAsync(Eposta, yeniKod, "YeniSifre42")).Basarili);
    }

    [Theory]
    [InlineData("kisa1")]
    [InlineData("sadeceharf")]
    [InlineData("12345678")]
    public async Task Zayif_sifre_reddedilir_kod_harcanmaz(string zayif)
    {
        var (servis, _) = Servisler();
        await servis.KodGonderAsync(Eposta);
        var kod = SonKod();

        Assert.False((await servis.SifreyiSifirlaAsync(Eposta, kod, zayif)).Basarili);
        Assert.True((await servis.SifreyiSifirlaAsync(Eposta, kod, "YeniSifre42")).Basarili);
    }

    [Fact]
    public async Task Eposta_servisi_kapaliysa_kod_demo_icin_dondurulur()
    {
        var (servis, _) = Servisler(epostaAcik: false);

        var sonuc = await servis.KodGonderAsync(Eposta);

        Assert.True(sonuc.EpostaKapali);
        Assert.Matches(@"^\d{6}$", sonuc.DemoKodu!);
        Assert.Empty(_gonderici.Gidenler);
        Assert.True((await servis.SifreyiSifirlaAsync(Eposta, sonuc.DemoKodu!, "YeniSifre42")).Basarili);
    }
}

/// <summary>Şifremi unuttum: gerçek HTTP ile uçtan uca (demo modunda kod ekranda gösterilir).</summary>
public class SifreSifirlamaWebTestleri
{
    [Fact]
    public async Task Sifremi_unuttum_kod_yeni_sifre_ve_yeni_sifreyle_giris()
    {
        using var f = new WebFabrikasi();
        var c = f.Istemci();

        Assert.Contains("/Hesap/SifremiUnuttum", await (await c.GetAsync("/Hesap/Giris")).MetinAsync());

        var istek = await c.FormGonderAsync("/Hesap/SifremiUnuttum", "/Hesap/SifremiUnuttum", [new("Eposta", "hasta3@ornek.test")]);
        Assert.Equal(HttpStatusCode.Redirect, istek.StatusCode);
        Assert.StartsWith("/Hesap/SifreSifirla", istek.Headers.Location!.OriginalString);

        var sayfa = await (await c.GetAsync(istek.Headers.Location!.OriginalString)).MetinAsync();
        Assert.Contains("kayıtlıysa 6 haneli doğrulama kodu gönderildi", sayfa);
        var kod = Regex.Match(sayfa, "id=\"demoKod\">(\\d{6})<").Groups[1].Value;
        Assert.Matches(@"^\d{6}$", kod);

        var sifirla = await c.FormGonderAsync("/Hesap/SifreSifirla", "/Hesap/SifreSifirla",
        [
            new("Eposta", "hasta3@ornek.test"), new("Kod", kod), new("YeniSifre", "YeniSifre42"), new("YeniSifreTekrar", "YeniSifre42")
        ]);
        Assert.Equal(HttpStatusCode.Redirect, sifirla.StatusCode);
        Assert.StartsWith("/Hesap/Giris", sifirla.Headers.Location!.OriginalString);

        var yeni = f.Istemci();
        await yeni.GirisYapAsync("hasta3@ornek.test", "YeniSifre42");
        var eski = await f.Istemci().FormGonderAsync("/Hesap/Giris", "/Hesap/Giris",
            [new("Eposta", "hasta3@ornek.test"), new("Sifre", "Demo1234")]);
        Assert.Equal(HttpStatusCode.OK, eski.StatusCode); // eski şifre artık çalışmaz: form hatayla geri döner
    }

    [Fact]
    public async Task Kayitli_olmayan_epostada_da_ayni_mesaj_ve_kod_gosterilmez()
    {
        using var f = new WebFabrikasi();
        var c = f.Istemci();

        var istek = await c.FormGonderAsync("/Hesap/SifremiUnuttum", "/Hesap/SifremiUnuttum", [new("Eposta", "yok@ornek.test")]);
        var sayfa = await (await c.GetAsync(istek.Headers.Location!.OriginalString)).MetinAsync();

        Assert.Contains("kayıtlıysa 6 haneli doğrulama kodu gönderildi", sayfa);
        Assert.DoesNotContain("demoKod", sayfa);
    }

    [Fact]
    public async Task Yanlis_kod_hata_mesajiyla_reddedilir()
    {
        using var f = new WebFabrikasi();
        var c = f.Istemci();
        await c.FormGonderAsync("/Hesap/SifremiUnuttum", "/Hesap/SifremiUnuttum", [new("Eposta", "hasta4@ornek.test")]);
        var sayfa = await (await c.GetAsync("/Hesap/SifreSifirla?eposta=hasta4%40ornek.test")).MetinAsync();
        var kod = Regex.Match(sayfa, "id=\"demoKod\">(\\d{6})<").Groups[1].Value;
        var yanlis = kod == "000000" ? "111111" : "000000";

        var y = await c.FormGonderAsync("/Hesap/SifreSifirla", "/Hesap/SifreSifirla",
        [
            new("Eposta", "hasta4@ornek.test"), new("Kod", yanlis), new("YeniSifre", "YeniSifre42"), new("YeniSifreTekrar", "YeniSifre42")
        ]);

        Assert.Equal(HttpStatusCode.OK, y.StatusCode);
        Assert.Contains("Kod hatalı", await y.MetinAsync());
    }
}
