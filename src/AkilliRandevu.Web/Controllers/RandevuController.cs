using AkilliRandevu.Business.Abstract;
using AkilliRandevu.Entities.Enums;
using AkilliRandevu.Web.Infrastructure;
using AkilliRandevu.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AkilliRandevu.Web.Controllers;

[Authorize]
public class RandevuController : Controller
{
    private readonly IRandevuService _randevuService;

    public RandevuController(IRandevuService randevuService)
    {
        _randevuService = randevuService;
    }

    /// <summary>Randevu alma: il → bölüm → doktor → gün seçilir, o günün boş slotları listelenir.</summary>
    [HttpGet]
    [Authorize(Roles = Roller.Hasta)]
    public async Task<IActionResult> Al(string? il, int? bolumId, int? doktorId, DateOnly? gun, int? belirtiKaydiId)
    {
        var bugun = DateOnly.FromDateTime(_randevuService.Simdi);
        var tumu = await _randevuService.BolumleriDoktorlariylaAsync();
        var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
        var iller = tumu.SelectMany(b => b.Doktorlar).Select(d => d.Hastane.Il).Distinct()
            .OrderBy(x => x, StringComparer.Create(tr, false)).ToList();

        // Doktor doğrudan seçilmişse (ör. bağlantıdan) il onun hastanesinden çıkarılır.
        if (string.IsNullOrWhiteSpace(il) && doktorId is int dId)
            il = tumu.SelectMany(b => b.Doktorlar).FirstOrDefault(d => d.Id == dId)?.Hastane.Il;
        if (il is not null && !iller.Contains(il))
            il = null;

        var bolumler = il is null
            ? tumu
            : tumu.Select(b => { b.Doktorlar = b.Doktorlar.Where(d => d.Hastane.Il == il).ToList(); return b; })
                  .Where(b => b.Doktorlar.Count > 0).ToList();

        var model = new RandevuAlViewModel
        {
            Iller = iller,
            Il = il,
            Bolumler = bolumler,
            BolumId = bolumId,
            DoktorId = doktorId,
            BelirtiKaydiId = belirtiKaydiId,
            EnErkenGun = bugun,
            EnGecGun = bugun.AddDays(_randevuService.Ayarlar.EnFazlaIleriGun),
        };
        model.Gun = gun is { } g && g >= model.EnErkenGun && g <= model.EnGecGun ? g : bugun;
        if (il is not null && bolumId is int bId && model.SeciliBolum is null)
            model.IldeOlmayanBolum = tumu.FirstOrDefault(b => b.Id == bId)?.Ad;

        if (model.SeciliDoktor is { } doktor)
            model.Slotlar = await _randevuService.SlotlariGetirAsync(doktor.Id, model.Gun);

        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = Roller.Hasta)]
    public async Task<IActionResult> Al(int doktorId, DateTime baslangic, int? bolumId, int? belirtiKaydiId, string? il)
    {
        // Hasta kimliği formdan değil oturumdan: başkası adına randevu alınamaz.
        if (User.GetHastaId() is not int hastaId)
            return Forbid();

        // Belirti kaydının bu hastaya ait olduğu iş katmanında denetlenir.
        var sonuc = await _randevuService.OlusturAsync(hastaId, doktorId, baslangic, belirtiKaydiId);
        if (!sonuc.Basarili)
        {
            TempData["Hata"] = sonuc.Hata;
            return RedirectToAction(nameof(Al), new { il, bolumId, doktorId, gun = DateOnly.FromDateTime(baslangic).ToString("yyyy-MM-dd"), belirtiKaydiId });
        }

        TempData["Mesaj"] = $"{baslangic:dd.MM.yyyy HH:mm} randevu talebiniz alındı. Doktor onayı bekleniyor.";
        return RedirectToAction("Randevularim", "Hasta");
    }

    /// <summary>
    /// Onay / iptal / tamamlandı / gelmedi. Tek uç noktası var; kimin neyi yapabileceğine
    /// iş katmanı (RandevuDurumKurallari) karar verir.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> DurumDegistir(int id, RandevuDurumu durum, string? returnUrl)
    {
        var sonuc = await _randevuService.DurumDegistirAsync(id, durum, User.ToIslemci());
        if (sonuc.Basarili)
            TempData["Mesaj"] = "Randevu güncellendi.";
        else
            TempData["Hata"] = sonuc.Hata;

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);
        return RedirectToAction("Index", "Home");
    }
}
