using AkilliRandevu.Business.Abstract;
using AkilliRandevu.Business.Concrete;
using AkilliRandevu.Business.Dtos;
using AkilliRandevu.Entities.Enums;
using AkilliRandevu.Web.Infrastructure;
using AkilliRandevu.Web.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AkilliRandevu.Web.Controllers;

public class HesapController : Controller
{
    private readonly IKullaniciService _kullaniciService;
    private readonly ISifreSifirlamaService _sifreSifirlama;
    private readonly UygulamaBilgisi _uygulama;

    public HesapController(IKullaniciService kullaniciService, ISifreSifirlamaService sifreSifirlama, UygulamaBilgisi uygulama)
    {
        _kullaniciService = kullaniciService;
        _sifreSifirlama = sifreSifirlama;
        _uygulama = uygulama;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Giris(string? returnUrl = null, Rol? rol = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");
        return View(new GirisViewModel { ReturnUrl = returnUrl, Rol = rol ?? Rol.Hasta });
    }

    private static string RolGirisAdi(Rol r) => r switch
    {
        Rol.Hasta => "Hasta girişi",
        Rol.Doktor => "Doktor girişi",
        _ => "Yönetici girişi"
    };

    private static string RolHesapAdi(Rol r) => r switch
    {
        Rol.Hasta => "hasta",
        Rol.Doktor => "doktor",
        _ => "sistem yöneticisi"
    };

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> Giris(GirisViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var sonuc = await _kullaniciService.GirisYapAsync(model.Eposta, model.Sifre);
        switch (sonuc.Durum)
        {
            case GirisDurumu.Basarili when model.Rol is Rol secilen && sonuc.Kullanici!.Rol != secilen:
                // Şifre doğru ama yanlış sekme: oturum açılmaz, doğru sekme söylenir.
                ModelState.AddModelError("",
                    $"Bu hesap bir {RolHesapAdi(sonuc.Kullanici.Rol)} hesabı. Lütfen \"{RolGirisAdi(sonuc.Kullanici.Rol)}\" sekmesini seçin.");
                break;

            case GirisDurumu.Basarili:
                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    KullaniciClaimleri.Olustur(sonuc.Kullanici!));

                // Açık yönlendirme (open redirect) koruması: yalnızca site içi adreslere dönülür.
                if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                    return LocalRedirect(model.ReturnUrl);
                return RedirectToAction("Index", "Home");

            case GirisDurumu.Kilitli:
                var dk = (int)Math.Ceiling(sonuc.KalanKilitSuresi!.Value.TotalMinutes);
                ModelState.AddModelError("", $"Çok fazla başarısız deneme. {dk} dakika sonra tekrar deneyin.");
                break;

            case GirisDurumu.HesapPasif:
                ModelState.AddModelError("", "Hesabınız pasif durumda. Yönetici ile iletişime geçin.");
                break;

            default:
                // E-postanın mı şifrenin mi yanlış olduğu söylenmez.
                ModelState.AddModelError("", "E-posta veya şifre hatalı.");
                break;
        }

        model.Sifre = "";
        return View(model);
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Kayit()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");
        return View(new KayitViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> Kayit(KayitViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var sonuc = await _kullaniciService.HastaKaydetAsync(new KayitIstegi(
            model.Ad, model.Soyad, model.Eposta, model.Sifre, model.Telefon,
            model.TcKimlikNo, DateOnly.FromDateTime(model.DogumTarihi!.Value), model.Cinsiyet));

        if (!sonuc.Basarili)
        {
            foreach (var hata in sonuc.Hatalar)
                ModelState.AddModelError("", hata);
            model.Sifre = model.SifreTekrar = "";
            return View(model);
        }

        TempData["Mesaj"] = "Kaydınız oluşturuldu. Şimdi giriş yapabilirsiniz.";
        return RedirectToAction(nameof(Giris));
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Cikis()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ErisimEngellendi() => View();

    // ---------------- Şifremi unuttum: e-postaya kod → yeni şifre ----------------

    [HttpGet]
    [AllowAnonymous]
    public IActionResult SifremiUnuttum(string? eposta = null) =>
        View(new SifremiUnuttumViewModel { Eposta = eposta ?? "" });

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> SifremiUnuttum(SifremiUnuttumViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);

        var sonuc = await _sifreSifirlama.KodGonderAsync(model.Eposta, ct);
        if (sonuc.BeklemeSaniye is int sn)
        {
            ModelState.AddModelError("", $"Kısa süre önce kod istendi. {sn} saniye sonra tekrar deneyin.");
            return View(model);
        }

        // Mesaj e-posta kayıtlı olsun olmasın aynıdır (hangi e-postaların kayıtlı olduğu anlaşılmasın).
        TempData["Mesaj"] = "Bu e-posta adresi kayıtlıysa 6 haneli doğrulama kodu gönderildi. Kod 15 dakika geçerlidir.";

        // E-posta servisi kapalıyken kod yalnızca DEMO sürümünde ekranda gösterilir; gerçek kullanımda asla.
        if (sonuc.EpostaKapali && _uygulama.DemoModu && sonuc.DemoKodu is not null)
            TempData["DemoKod"] = sonuc.DemoKodu;

        return RedirectToAction(nameof(SifreSifirla), new { eposta = model.Eposta });
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult SifreSifirla(string? eposta = null) =>
        View(new SifreSifirlaViewModel { Eposta = eposta ?? "" });

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> SifreSifirla(SifreSifirlaViewModel model)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await _sifreSifirlama.SifreyiSifirlaAsync(model.Eposta, model.Kod, model.YeniSifre);
            if (sonuc.Basarili)
            {
                TempData["Mesaj"] = "Şifreniz güncellendi. Yeni şifrenizle giriş yapabilirsiniz.";
                return RedirectToAction(nameof(Giris));
            }
            ModelState.AddModelError("", sonuc.Hata!);
        }

        model.YeniSifre = model.YeniSifreTekrar = "";
        return View(model);
    }
}
