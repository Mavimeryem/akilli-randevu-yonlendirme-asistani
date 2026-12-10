using System.Security.Claims;
using AkilliRandevu.Business.Bildirimler;
using AkilliRandevu.Entities.Concrete;
using Microsoft.AspNetCore.Mvc;

namespace AkilliRandevu.Web.ViewComponents;

public record YeniBildirimlerModeli(int KullaniciId, int ToplamOkunmamis, List<Bildirim> SonOkunmamislar);

/// <summary>
/// Okunmamış bildirim varsa sayfanın ortasında açılan pencere. Aynı bildirimler tekrar tekrar gösterilmez:
/// gösterilen en yeni bildirimin numarası tarayıcıda saklanır (bildirim.js).
/// </summary>
public class YeniBildirimlerViewComponent : ViewComponent
{
    public const int GosterilecekAdet = 3;

    private readonly IBildirimService _bildirim;

    public YeniBildirimlerViewComponent(IBildirimService bildirim)
    {
        _bildirim = bildirim;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier) is not string id || !int.TryParse(id, out var kullaniciId))
            return Content("");

        var okunmamislar = (await _bildirim.KullaniciBildirimleriAsync(kullaniciId)).Where(b => !b.OkunduMu).ToList();
        if (okunmamislar.Count == 0)
            return Content("");

        return View(new YeniBildirimlerModeli(kullaniciId, okunmamislar.Count,
            okunmamislar.OrderByDescending(b => b.Id).Take(GosterilecekAdet).ToList()));
    }
}
