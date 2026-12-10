using System.Net;
using System.Text.RegularExpressions;
using AkilliRandevu.Tests.Yardimcilar;
using Microsoft.EntityFrameworkCore;

namespace AkilliRandevu.Tests.Entegrasyon;

/// <summary>
/// Aralık eklemeleri: randevuda il seçimi, şiddetin yazılarak girilmesi, ortada açılan bildirimler,
/// rol sekmeli giriş.
/// </summary>
public class ArayuzYenilikleriTestleri : IClassFixture<WebFabrikasi>
{
    private readonly WebFabrikasi _f;

    public ArayuzYenilikleriTestleri(WebFabrikasi f)
    {
        _f = f;
    }

    private async Task<HttpClient> HastaAsync(string eposta = "hasta2@ornek.test")
    {
        var c = _f.Istemci();
        await c.GirisYapAsync(eposta);
        return c;
    }

    private static string Il(string il) => Uri.EscapeDataString(il);

    // ---------------- İl seçimi ----------------

    [Fact]
    public async Task Randevu_sayfasinda_il_secimi_ilk_adimdir_ve_iller_listelenir()
    {
        var c = await HastaAsync();

        var metin = await (await c.GetAsync("/Randevu/Al")).MetinAsync();

        Assert.Contains("1. İl", metin);
        Assert.Contains("value=\"Bingöl\"", metin);
        Assert.Contains("value=\"Elazığ\"", metin);
        Assert.Contains("value=\"Diyarbakır\"", metin);
        Assert.Contains("Önce il seçin", metin);
    }

    [Fact]
    public async Task Secilen_ildeki_doktorlar_hastane_adiyla_listelenir_baska_ildekiler_listelenmez()
    {
        var c = await HastaAsync();

        var metin = await (await c.GetAsync($"/Randevu/Al?il={Il("Elazığ")}&bolumId=2")).MetinAsync();

        Assert.Contains("Ali Şahin · Elazığ Şehir Polikliniği", metin);   // doktor4, Elazığ, Kardiyoloji
        Assert.DoesNotContain("Zeynep Çelik", metin);                      // doktor3, Bingöl
        Assert.DoesNotContain(">Dermatoloji<", metin);                     // Elazığ'da dermatoloji yok
    }

    [Fact]
    public async Task Ilde_olmayan_bolum_icin_uyari_gosterilir()
    {
        var c = await HastaAsync();

        var metin = await (await c.GetAsync($"/Randevu/Al?il={Il("Diyarbakır")}&bolumId=1")).MetinAsync();

        Assert.Contains("Dahiliye", metin);
        Assert.Contains("bölümünde doktor bulunmuyor", metin);
    }

    [Fact]
    public async Task Doktor_dogrudan_secilirse_il_hastanesinden_cikarilir()
    {
        var c = await HastaAsync();

        var metin = await (await c.GetAsync("/Randevu/Al?bolumId=2&doktorId=4")).MetinAsync();

        Assert.Contains("<option value=\"Elazığ\" selected=\"selected\">", metin);
        Assert.Contains("5. Saat seçin", metin);
        Assert.Contains("Elazığ Şehir Polikliniği, Elazığ", metin);
    }

    [Fact]
    public async Task Ornek_veride_her_doktorun_hastanesi_ve_ili_var()
    {
        using var vt = new TestVeritabani();
        await using var db = vt.YeniContext();

        var doktorlar = await db.Doktorlar.Include(d => d.Hastane).ToListAsync();

        Assert.Equal(10, doktorlar.Count);
        Assert.All(doktorlar, d => Assert.False(string.IsNullOrWhiteSpace(d.Hastane.Il)));
        Assert.Equal(["Bingöl", "Diyarbakır", "Elazığ"], doktorlar.Select(d => d.Hastane.Il).Distinct().Order().ToArray());
    }

    // ---------------- Şiddet yazılarak girilir ----------------

    [Fact]
    public async Task Siddet_sayi_kutusuyla_gonderilir_kaydirici_yalnizca_yardimcidir()
    {
        var c = await HastaAsync();

        var metin = await (await c.GetAsync("/Belirti/Giris")).MetinAsync();

        Assert.Single(Regex.Matches(metin, "name=\"Belirtiler\\[0\\]\\.Siddet\""));
        Assert.Matches("<input[^>]*type=\"number\"[^>]*name=\"Belirtiler\\[0\\]\\.Siddet\"", metin);
        Assert.Contains("siddet-kaydirici", metin);
    }

    // ---------------- Ortada açılan bildirimler ----------------

    [Fact]
    public async Task Islem_mesaji_ortadaki_pencerede_gosterilir()
    {
        var c = await HastaAsync("hasta6@ornek.test");

        var y = await c.FormGonderAsync("/Randevu/Al", "/Randevu/Al",
            [new("doktorId", "9"), new("baslangic", "2020-01-01T09:00")]); // geçmiş saat → hata mesajı
        var metin = await (await c.GetAsync(y.Headers.Location!.OriginalString)).MetinAsync();

        Assert.Contains("ar-mesaj-penceresi", metin);
        Assert.Contains("data-tur=\"hata\"", metin);
        Assert.Contains("bildirim.js", metin);
    }

    [Fact]
    public async Task Okunmamis_bildirim_varsa_ortada_pencere_cikar_okundu_sayinca_kalkar_ve_ayni_sayfada_kalinir()
    {
        using var f = new WebFabrikasi();
        var c = f.Istemci();
        await c.GirisYapAsync("hasta1@ornek.test"); // örnek veride okunmamış bildirimi var

        var once = await (await c.GetAsync("/Hasta/Randevularim")).MetinAsync();
        Assert.Contains("id=\"arBildirimPenceresi\"", once);
        Assert.Contains("Yeni bildirimleriniz", once);

        var y = await c.FormGonderAsync("/Hasta/Randevularim", "/Bildirim/OkunduYap", [new("returnUrl", "/Hasta/Randevularim")]);
        Assert.Equal(HttpStatusCode.Redirect, y.StatusCode);
        Assert.Equal("/Hasta/Randevularim", y.Headers.Location!.OriginalString);

        var sonra = await (await c.GetAsync("/Hasta/Randevularim")).MetinAsync();
        Assert.DoesNotContain("id=\"arBildirimPenceresi\"", sonra);
    }

    [Fact]
    public async Task Okundu_yap_dis_adrese_yonlendirmez()
    {
        var c = await HastaAsync("hasta7@ornek.test");

        var y = await c.FormGonderAsync("/Bildirim", "/Bildirim/OkunduYap", [new("returnUrl", "https://kotu.example/")]);

        Assert.Equal("/Bildirim", y.Headers.Location!.OriginalString);
    }

    // ---------------- Rol sekmeli giriş ----------------

    [Fact]
    public async Task Giris_sayfasinda_uc_rol_sekmesi_var_ve_baglantiyla_secilebilir()
    {
        var metin = await (await _f.Istemci().GetAsync("/Hesap/Giris?rol=Doktor")).MetinAsync();

        Assert.Contains("Hasta girişi", metin);
        Assert.Contains("Doktor girişi", metin);
        Assert.Contains("Yönetici girişi", metin);
        Assert.Matches("id=\"rol-Doktor\"[^>]*checked=\"checked\"", metin);
    }

    [Theory]
    [InlineData("hasta1@ornek.test", "Hasta")]
    [InlineData("doktor3@ornek.test", "Doktor")]
    [InlineData("yonetici@ornek.test", "Yonetici")]
    public async Task Dogru_sekmeden_giris_yapilir(string eposta, string rol)
    {
        var y = await _f.Istemci().FormGonderAsync("/Hesap/Giris", "/Hesap/Giris",
            [new("Eposta", eposta), new("Sifre", "Demo1234"), new("Rol", rol)]);

        Assert.Equal(HttpStatusCode.Redirect, y.StatusCode);
    }

    [Theory]
    [InlineData("doktor3@ornek.test", "Hasta", "Doktor girişi")]
    [InlineData("hasta1@ornek.test", "Yonetici", "Hasta girişi")]
    [InlineData("yonetici@ornek.test", "Doktor", "Yönetici girişi")]
    public async Task Yanlis_sekmeden_giris_yapilmaz_dogru_sekme_soylenir(string eposta, string rol, string dogruSekme)
    {
        var c = _f.Istemci();
        var y = await c.FormGonderAsync("/Hesap/Giris", "/Hesap/Giris",
            [new("Eposta", eposta), new("Sifre", "Demo1234"), new("Rol", rol)]);

        Assert.Equal(HttpStatusCode.OK, y.StatusCode);
        Assert.Contains($"\"{dogruSekme}\" sekmesini seçin", await y.MetinAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await c.GetAsync("/Bildirim")).StatusCode); // oturum açılmadı
    }
}
