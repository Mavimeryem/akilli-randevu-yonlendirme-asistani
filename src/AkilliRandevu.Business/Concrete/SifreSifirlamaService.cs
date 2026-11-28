using System.Security.Cryptography;
using System.Text;
using AkilliRandevu.Business.Abstract;
using AkilliRandevu.Business.Bildirimler;
using AkilliRandevu.Business.Dtos;
using AkilliRandevu.DataAccess.Abstract;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AkilliRandevu.Business.Concrete;

/// <param name="EpostaKapali">E-posta servisi yapılandırılmamış; kod gönderilemedi.</param>
/// <param name="DemoKodu">Yalnızca e-posta kapalıyken dolar. Web katmanı bunu YALNIZCA demo modunda gösterir.</param>
/// <param name="BeklemeSaniye">Aynı e-posta için çok sık istek yapıldıysa kalan bekleme süresi.</param>
public record SifreKoduSonucu(bool EpostaKapali = false, string? DemoKodu = null, int? BeklemeSaniye = null);

public interface ISifreSifirlamaService
{
    /// <summary>
    /// E-posta kayıtlı ve aktifse 6 haneli kodu e-postayla gönderir. Kayıtlı olmasa da sonuç aynı görünür
    /// (hangi e-postaların kayıtlı olduğu dışarıdan anlaşılmasın).
    /// </summary>
    Task<SifreKoduSonucu> KodGonderAsync(string eposta, CancellationToken ct = default);

    /// <summary>Kod doğruysa şifreyi değiştirir; kod tek kullanımlıktır.</summary>
    Task<IslemSonucu> SifreyiSifirlaAsync(string eposta, string kod, string yeniSifre);
}

/// <summary>
/// "Şifremi unuttum": e-postaya gelen kodla şifre yenileme.
/// <list type="bullet">
/// <item>Kod kriptografik rastgele, 6 hane; bellekte yalnızca SHA-256 özeti tutulur (düz kod saklanmaz).</item>
/// <item>15 dakika geçerli, en fazla 5 hatalı deneme, tek kullanımlık; yeni kod istenince eskisi geçersiz olur.</item>
/// <item>Aynı e-posta için dakikada en fazla 1 kod (e-posta bombardımanı ve kaba kuvvete karşı).</item>
/// <item>Şifre değişince kullanıcıya bildirim/e-posta gider, giriş kilidi sıfırlanır.</item>
/// </list>
/// Kodlar bellekte tutulur (giriş kilidiyle aynı yaklaşım); uygulama yeniden başlarsa yeni kod istenir.
/// </summary>
public sealed class SifreSifirlamaService : ISifreSifirlamaService
{
    public const int KodHaneSayisi = 6;
    public const int EnFazlaDeneme = 5;
    public static readonly TimeSpan KodSuresi = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan IstekAraligi = TimeSpan.FromMinutes(1);

    private readonly IKullaniciRepository _kullanicilar;
    private readonly ISifreHasher _hasher;
    private readonly IGirisDenemeTakipcisi _girisDenemeleri;
    private readonly IEpostaGonderici _gonderici;
    private readonly IBildirimService _bildirim;
    private readonly IMemoryCache _cache;
    private readonly TimeProvider _zaman;
    private readonly EpostaAyarlari _eposta;
    // Servis istek başına oluşur (scoped); kilit bütün istekler arasında ortak olmalı.
    private static readonly object _kilit = new();

    public SifreSifirlamaService(
        IKullaniciRepository kullanicilar,
        ISifreHasher hasher,
        IGirisDenemeTakipcisi girisDenemeleri,
        IEpostaGonderici gonderici,
        IBildirimService bildirim,
        IMemoryCache cache,
        TimeProvider zaman,
        IOptions<EpostaAyarlari> eposta)
    {
        _kullanicilar = kullanicilar;
        _hasher = hasher;
        _girisDenemeleri = girisDenemeleri;
        _gonderici = gonderici;
        _bildirim = bildirim;
        _cache = cache;
        _zaman = zaman;
        _eposta = eposta.Value;
    }

    private sealed class KodKaydi
    {
        public required int KullaniciId { get; init; }
        public required byte[] KodOzeti { get; init; }
        public required DateTimeOffset SonGecerlilik { get; init; }
        public int HataliDeneme { get; set; }
    }

    private static string KodAnahtari(string eposta) => "sifre-kod:" + eposta;
    private static string IstekAnahtari(string eposta) => "sifre-kod-istek:" + eposta;

    public async Task<SifreKoduSonucu> KodGonderAsync(string eposta, CancellationToken ct = default)
    {
        eposta = KullaniciService.EpostaNormallestir(eposta);
        var simdi = _zaman.GetUtcNow();

        // Hız sınırı e-posta kayıtlı olsun olmasın uygulanır; yanıt farkından bilgi sızmasın.
        lock (_kilit)
        {
            if (_cache.TryGetValue(IstekAnahtari(eposta), out DateTimeOffset sonIstek) && simdi - sonIstek < IstekAraligi)
                return new SifreKoduSonucu(BeklemeSaniye: (int)Math.Ceiling((IstekAraligi - (simdi - sonIstek)).TotalSeconds));
            _cache.Set(IstekAnahtari(eposta), simdi, IstekAraligi);
        }

        var kullanici = await _kullanicilar.GetByEpostaAsync(eposta);
        if (kullanici is null || !kullanici.AktifMi)
            return new SifreKoduSonucu();

        var kod = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        _cache.Set(KodAnahtari(eposta), new KodKaydi
        {
            KullaniciId = kullanici.Id,
            KodOzeti = Ozet(eposta, kod),
            SonGecerlilik = simdi + KodSuresi
        }, KodSuresi);

        if (!_eposta.Yapilandirildi)
            return new SifreKoduSonucu(EpostaKapali: true, DemoKodu: kod);

        var alici = string.IsNullOrWhiteSpace(_eposta.YonlendirmeAdresi) ? kullanici.Eposta : _eposta.YonlendirmeAdresi!;
        var metin =
            $"Merhaba {kullanici.Ad},\n\n" +
            $"Şifre sıfırlama kodunuz: {kod}\n\n" +
            $"Kod {(int)KodSuresi.TotalMinutes} dakika geçerlidir ve yalnızca bir kez kullanılabilir. " +
            "Kodu kimseyle paylaşmayın; çalışanlarımız sizden kod istemez.\n\n" +
            "Bu isteği siz yapmadıysanız bu e-postayı dikkate almayın; şifreniz değişmez.";
        if (alici != kullanici.Eposta)
            metin += $"\n\n[Demo yönlendirmesi – asıl alıcı: {kullanici.Eposta}]";

        await _gonderici.GonderAsync(new EpostaMesaji(alici, "Şifre sıfırlama kodunuz", metin), ct);
        return new SifreKoduSonucu();
    }

    public async Task<IslemSonucu> SifreyiSifirlaAsync(string eposta, string kod, string yeniSifre)
    {
        eposta = KullaniciService.EpostaNormallestir(eposta);
        kod = (kod ?? "").Trim();
        const string gecersiz = "Kod geçersiz ya da süresi dolmuş. Yeni kod isteyin.";

        KodKaydi? kayit;
        lock (_kilit)
        {
            if (!_cache.TryGetValue(KodAnahtari(eposta), out kayit) || kayit is null || _zaman.GetUtcNow() > kayit.SonGecerlilik)
            {
                _cache.Remove(KodAnahtari(eposta));
                return IslemSonucu.Hatali(gecersiz);
            }

            var dogru = kod.Length == KodHaneSayisi && kod.All(char.IsAsciiDigit)
                        && CryptographicOperations.FixedTimeEquals(Ozet(eposta, kod), kayit.KodOzeti);
            if (!dogru)
            {
                kayit.HataliDeneme++;
                if (kayit.HataliDeneme >= EnFazlaDeneme)
                {
                    _cache.Remove(KodAnahtari(eposta));
                    return IslemSonucu.Hatali("Çok fazla hatalı deneme. Güvenliğiniz için kod iptal edildi; yeni kod isteyin.");
                }
                return IslemSonucu.Hatali($"Kod hatalı. Kalan deneme hakkı: {EnFazlaDeneme - kayit.HataliDeneme}.");
            }
        }

        var hatalar = KullaniciService.SifreKurallariniDenetle(yeniSifre ?? "");
        if (hatalar.Count > 0)
            return IslemSonucu.Hatali(string.Join(" ", hatalar)); // kod harcanmaz, kullanıcı yeni şifreyle tekrar dener

        var kullanici = await _kullanicilar.GetByIdAsync(kayit.KullaniciId);
        if (kullanici is null || !kullanici.AktifMi)
        {
            _cache.Remove(KodAnahtari(eposta));
            return IslemSonucu.Hatali(gecersiz);
        }

        kullanici.SifreHash = _hasher.Hashle(yeniSifre!);
        await _kullanicilar.UpdateAsync(kullanici);

        _cache.Remove(KodAnahtari(eposta)); // tek kullanımlık
        _girisDenemeleri.Sifirla(eposta);
        await _bildirim.OlusturAsync(kullanici.Id, "Şifreniz değiştirildi",
            "Hesabınızın şifresi e-posta doğrulama koduyla değiştirildi. Bu işlemi siz yapmadıysanız hemen yöneticiyle iletişime geçin.");
        return IslemSonucu.Tamam();
    }

    /// <summary>Kodun e-postaya bağlı SHA-256 özeti: bellekte düz kod tutulmaz, başka hesabın kodu işe yaramaz.</summary>
    private static byte[] Ozet(string eposta, string kod) => SHA256.HashData(Encoding.UTF8.GetBytes(eposta + ":" + kod));
}
