using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AkilliRandevu.Business.YapayZeka;
using AkilliRandevu.DataAccess.Concrete;
using AkilliRandevu.Entities.Concrete;
using AkilliRandevu.Tests.Entegrasyon;
using AkilliRandevu.Tests.Yardimcilar;
using Microsoft.Extensions.Caching.Memory;

namespace AkilliRandevu.Tests.YapayZeka;

/// <summary>Sohbet asistanı: acil durum, yapay zekâ çıktısı doğrulama, geri dönüş, maskeleme, hız sınırı.</summary>
public class SohbetAsistaniTestleri : IDisposable
{
    private readonly TestVeritabani _vt = new();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly AyarlanabilirZaman _zaman = new(new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero));

    public void Dispose()
    {
        _cache.Dispose();
        _vt.Dispose();
    }

    private SohbetAsistani Asistan(BolumOneriAsistaniTestleri.SahteIstemci istemci) =>
        new(istemci, new EfRepository<Bolum>(_vt.YeniContext()), _cache, _zaman);

    private static BolumOneriAsistaniTestleri.SahteIstemci Istemci(string? json, bool yapilandirildi = true) =>
        new() { Yapilandirildi = yapilandirildi, Yanit = () => new YzHamYanit(json, false, "sahte-model", "end_turn") };

    [Theory]
    [InlineData("Annem bayıldı ne yapmalıyım")]
    [InlineData("NEFES ALAMIYORUM")]
    [InlineData("kendime zarar vermek istiyorum")]
    public async Task Acil_ifadede_yapay_zeka_cagrilmadan_112_denir(string soru)
    {
        var istemci = Istemci("""{"cevap":"x","sayfa":"","acil":false}""");

        var y = await Asistan(istemci).YanitlaAsync([], soru, "t");

        Assert.True(y.Acil);
        Assert.Contains("112", y.Metin);
        Assert.Equal(0, istemci.CagriSayisi);
    }

    [Fact]
    public async Task Yapay_zeka_cevabi_ve_izinli_sayfa_dondurulur()
    {
        var istemci = Istemci("""{"cevap":"Belirti gir sayfasında belirtilerinizi seçin.","sayfa":"belirti","acil":false}""");

        var y = await Asistan(istemci).YanitlaAsync([new("kullanici", "merhaba"), new("asistan", "Merhaba!")], "Midem bulanıyor, nereye gideyim?", "t");

        Assert.True(y.YapayZeka);
        Assert.Equal("belirti", y.Sayfa);
        Assert.Contains("Belirti gir", y.Metin);
        Assert.Contains("Kardiyoloji", istemci.SonSistem);           // bölüm listesi veritabanından
        Assert.Contains("Asistan: Merhaba!", istemci.SonKullanici);  // geçmiş gönderiliyor
        Assert.Contains("sayfa", istemci.SonSema!["properties"].GetRawText());
    }

    [Fact]
    public async Task Izin_listesinde_olmayan_sayfa_gosterilmez()
    {
        var y = await Asistan(Istemci("""{"cevap":"Şuraya bakın.","sayfa":"https://kotu.example","acil":false}""")).YanitlaAsync([], "soru", "t");

        Assert.Null(y.Sayfa);
        Assert.Equal("Şuraya bakın.", y.Metin);
    }

    [Fact]
    public async Task Yapay_zeka_acil_derse_112_eklenir()
    {
        var y = await Asistan(Istemci("""{"cevap":"Hemen bir sağlık kuruluşuna başvurun.","sayfa":"","acil":true}""")).YanitlaAsync([], "kolum uyuşuyor ve konuşmam bozuldu", "t");

        Assert.True(y.Acil);
        Assert.Contains("112", y.Metin);
    }

    [Theory]
    [InlineData("bozuk json")]
    [InlineData("""{"cevap":"","sayfa":"","acil":false}""")]
    [InlineData(null)]
    public async Task Gecersiz_yapay_zeka_ciktisinda_kural_tabanli_cevap_verilir(string? json)
    {
        var y = await Asistan(Istemci(json)).YanitlaAsync([], "Randevumu nasıl iptal ederim?", "t");

        Assert.False(y.YapayZeka);
        Assert.Equal("randevularim", y.Sayfa);
    }

    [Fact]
    public async Task Servis_hatasinda_kural_tabanli_cevap_verilir()
    {
        var istemci = new BolumOneriAsistaniTestleri.SahteIstemci { Yanit = () => throw new YzIstemciHatasi("429") };

        var y = await Asistan(istemci).YanitlaAsync([], "şifremi unuttum", "t");

        Assert.False(y.YapayZeka);
        Assert.Equal("sifremi_unuttum", y.Sayfa);
    }

    [Theory]
    [InlineData("Nasıl randevu alırım?", "randevu")]
    [InlineData("Randevumu nasıl iptal ederim?", "randevularim")]
    [InlineData("Hangi bölüme gitmeliyim?", "belirti")]
    [InlineData("Başım ağrıyor", "belirti")]
    [InlineData("Şifremi unuttum", "sifremi_unuttum")]
    [InlineData("Hatırlatma geliyor mu?", "randevularim")]
    [InlineData("KVKK", "gizlilik")]
    public async Task Yapay_zeka_kapaliyken_sik_sorulan_sorular_dogru_sayfaya_yonlendirir(string soru, string sayfa)
    {
        var istemci = Istemci(null, yapilandirildi: false);

        var y = await Asistan(istemci).YanitlaAsync([], soru, "t");

        Assert.Equal(sayfa, y.Sayfa);
        Assert.Equal(0, istemci.CagriSayisi);
    }

    [Fact]
    public async Task Kisisel_veriler_maskelenerek_gonderilir()
    {
        var istemci = Istemci("""{"cevap":"Tamam.","sayfa":"","acil":false}""");

        await Asistan(istemci).YanitlaAsync([], "TC'm 12345678950, telefonum 0532 123 45 67, randevu alamıyorum", "t");

        Assert.DoesNotContain("12345678950", istemci.SonKullanici);
        Assert.DoesNotContain("123 45 67", istemci.SonKullanici);
    }

    [Fact]
    public async Task On_dakikada_yirmi_mesajdan_sonra_sinirlanir_sure_dolunca_acilir()
    {
        var istemci = Istemci("""{"cevap":"Tamam.","sayfa":"","acil":false}""");
        var asistan = Asistan(istemci);

        for (int i = 0; i < SohbetAsistani.PencereBasinaMesaj; i++)
            await asistan.YanitlaAsync([], "soru", "ayni-kisi");
        var sinirli = await asistan.YanitlaAsync([], "soru", "ayni-kisi");
        var baskasi = await asistan.YanitlaAsync([], "soru", "baska-kisi");

        Assert.Contains("çok fazla mesaj", sinirli.Metin);
        Assert.Equal(SohbetAsistani.PencereBasinaMesaj + 1, istemci.CagriSayisi);
        Assert.True(baskasi.YapayZeka);

        _zaman.IleriAl(SohbetAsistani.HizPenceresi);
        Assert.True((await asistan.YanitlaAsync([], "soru", "ayni-kisi")).YapayZeka);
    }

    [Fact]
    public async Task Bos_soru_yapay_zekaya_gitmez()
    {
        var istemci = Istemci("""{"cevap":"x","sayfa":"","acil":false}""");

        var y = await Asistan(istemci).YanitlaAsync([], "   ", "t");

        Assert.Equal(0, istemci.CagriSayisi);
        Assert.False(y.Acil);
    }
}

/// <summary>Sohbet uç noktası ve balon (gerçek HTTP).</summary>
public class SohbetWebTestleri : IClassFixture<WebFabrikasi>
{
    private readonly WebFabrikasi _f;

    public SohbetWebTestleri(WebFabrikasi f)
    {
        _f = f;
    }

    private static async Task<HttpResponseMessage> SorAsync(HttpClient c, string soru, bool tokenli = true)
    {
        var html = await (await c.GetAsync("/")).Content.ReadAsStringAsync();
        var token = System.Text.RegularExpressions.Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var istek = new HttpRequestMessage(HttpMethod.Post, "/Sohbet/Mesaj") { Content = JsonContent.Create(new { gecmis = Array.Empty<object>(), soru }) };
        if (tokenli)
            istek.Headers.Add("RequestVerificationToken", token);
        return await c.SendAsync(istek);
    }

    [Fact]
    public async Task Her_sayfada_sag_altta_sohbet_balonu_var()
    {
        var metin = await (await _f.Istemci().GetAsync("/")).MetinAsync();

        Assert.Contains("id=\"arSohbetDugme\"", metin);
        Assert.Contains("sohbet.js", metin);
    }

    [Fact]
    public async Task Soru_JSON_cevap_ve_site_ici_baglanti_dondurur()
    {
        var y = await SorAsync(_f.Istemci(), "Randevumu nasıl iptal ederim?");

        Assert.Equal(HttpStatusCode.OK, y.StatusCode);
        var j = await y.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("2 saat", j.GetProperty("metin").GetString());
        Assert.Equal("/Hasta/Randevularim", j.GetProperty("baglantiAdresi").GetString());
        Assert.Equal("Randevularım", j.GetProperty("baglantiAdi").GetString());
    }

    [Fact]
    public async Task Acil_soru_acil_isaretli_doner()
    {
        var j = await (await SorAsync(_f.Istemci(), "babam bayıldı")).Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(j.GetProperty("acil").GetBoolean());
    }

    [Fact]
    public async Task Tokensiz_istek_reddedilir()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await SorAsync(_f.Istemci(), "merhaba", tokenli: false)).StatusCode);
    }
}
