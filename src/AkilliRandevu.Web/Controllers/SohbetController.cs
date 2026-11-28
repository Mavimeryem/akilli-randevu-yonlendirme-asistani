using System.Security.Claims;
using AkilliRandevu.Business.YapayZeka;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AkilliRandevu.Web.Controllers;

public record SohbetMesajiGirdisi(string? Rol, string? Metin);

public record SohbetIstegi(List<SohbetMesajiGirdisi>? Gecmis, string? Soru);

public record SohbetCevabi(string Metin, bool Acil, string? BaglantiAdi, string? BaglantiAdresi, bool YapayZeka);

/// <summary>
/// Sohbet asistanı uç noktası (JSON). Her sayfadaki sohbet balonu buraya istek atar.
/// Anti-forgery token istek başlığında gelir (genel AutoValidateAntiforgeryToken filtresi denetler).
/// Sohbet geçmişi tarayıcıda tutulur; sunucu saklamaz.
/// </summary>
[AllowAnonymous]
public class SohbetController : Controller
{
    private readonly ISohbetAsistani _asistan;

    public SohbetController(ISohbetAsistani asistan)
    {
        _asistan = asistan;
    }

    [HttpPost]
    public async Task<IActionResult> Mesaj([FromBody] SohbetIstegi istek, CancellationToken ct)
    {
        var gecmis = (istek.Gecmis ?? [])
            .Where(m => !string.IsNullOrWhiteSpace(m.Metin))
            .TakeLast(SohbetAsistani.GecmisMesajSayisi)
            .Select(m => new SohbetMesaji(m.Rol == "asistan" ? "asistan" : "kullanici", m.Metin!))
            .ToList();

        // Hız sınırı anahtarı: giriş yapmışsa kullanıcı, değilse IP (proxy arkasında X-Forwarded-For'dan).
        var anahtar = User.FindFirstValue(ClaimTypes.NameIdentifier) is { } id
            ? "k:" + id
            : "ip:" + (HttpContext.Connection.RemoteIpAddress?.ToString() ?? "bilinmiyor");

        var y = await _asistan.YanitlaAsync(gecmis, istek.Soru ?? "", anahtar, ct);

        string? adres = y.Sayfa switch
        {
            "belirti" => Url.Action("Giris", "Belirti"),
            "randevu" => Url.Action("Al", "Randevu"),
            "randevularim" => Url.Action("Randevularim", "Hasta"),
            "gecmis" => Url.Action("Index", "Gecmis"),
            "bildirimler" => Url.Action("Index", "Bildirim"),
            "sifremi_unuttum" => Url.Action("SifremiUnuttum", "Hesap"),
            "kayit" => Url.Action("Kayit", "Hesap"),
            "giris" => Url.Action("Giris", "Hesap"),
            "gizlilik" => Url.Action("Gizlilik", "Home"),
            _ => null
        };
        var ad = y.Sayfa is not null && adres is not null ? SohbetAsistani.Sayfalar[y.Sayfa] : null;

        return Json(new SohbetCevabi(y.Metin, y.Acil, ad, adres, y.YapayZeka));
    }
}
