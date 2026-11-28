using System.Text;
using AkilliRandevu.Business.Abstract;
using AkilliRandevu.Business.Bildirimler;
using AkilliRandevu.Web.Infrastructure;
using AkilliRandevu.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AkilliRandevu.Web.Controllers;

/// <summary>Yalnızca Hasta rolü. Giriş yapmamış -> giriş sayfası, başka rol -> erişim engellendi.</summary>
[Authorize(Roles = Roller.Hasta)]
public class HastaController : Controller
{
    private readonly IRandevuService _randevuService;
    private readonly ISaat _saat;

    public HastaController(IRandevuService randevuService, ISaat saat)
    {
        _randevuService = randevuService;
        _saat = saat;
    }

    public async Task<IActionResult> Randevularim()
    {
        // Hasta kimliği URL'den değil oturumdan alınır: başkasının randevuları görüntülenemez.
        if (User.GetHastaId() is not int hastaId)
            return Forbid();

        var kim = User.ToIslemci();
        var satirlar = (await _randevuService.HastaGecmisiAsync(hastaId))
            .Select(r => new RandevuSatiri(r, _randevuService.IzinVerilenDurumlar(r, kim)))
            .ToList();
        return View(satirlar);
    }

    /// <summary>
    /// Takvim bildirimi (Hafta 9): randevuyu .ics dosyası olarak indirir; telefon/bilgisayar takvimi randevudan
    /// 1 gün ve 1 saat önce hatırlatır. Yalnızca hastanın kendi randevusu; başkasınınki istenirse 404.
    /// </summary>
    public async Task<IActionResult> TakvimeEkle(int id)
    {
        if (User.GetHastaId() is not int hastaId)
            return Forbid();

        var r = (await _randevuService.HastaGecmisiAsync(hastaId)).FirstOrDefault(x => x.Id == id);
        if (r is null)
            return NotFound();

        var ics = TakvimDosyasi.Olustur(r, _saat.UtcyeCevir(r.BaslangicZamani), _saat.UtcyeCevir(r.BitisZamani), _saat.UtcSimdi);
        return File(new UTF8Encoding(false).GetBytes(ics), "text/calendar; charset=utf-8", TakvimDosyasi.DosyaAdi(r));
    }
}
