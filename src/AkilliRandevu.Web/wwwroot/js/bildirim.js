// Ekranın ortasında açılan pencereler: önce işlem mesajları (TempData), sonra yeni bildirimler.
(function () {
    "use strict";

    var etkin = null;      // açık pencere
    var oncekiOdak = null;

    function kapat(zemin) {
        if (!zemin || zemin.hidden) return;
        zemin.hidden = true;
        zemin.classList.remove("acik");
        document.body.classList.remove("ar-orta-acik");
        etkin = null;
        if (oncekiOdak && oncekiOdak.focus) oncekiOdak.focus();
        sonraki();
    }

    function ac(zemin) {
        oncekiOdak = document.activeElement;
        zemin.hidden = false;
        etkin = zemin;
        document.body.classList.add("ar-orta-acik");
        requestAnimationFrame(function () { zemin.classList.add("acik"); });
        var odak = zemin.querySelector("[data-kapat], button, a");
        if (odak) odak.focus();
        zemin.addEventListener("click", function (e) {
            if (e.target === zemin || e.target.closest("[data-kapat]")) kapat(zemin);
        });
    }

    // İşlem mesajları (JS yoksa sayfa akışında görünür; JS varsa sırayla ortada açılır)
    var mesajlar = Array.prototype.slice.call(document.querySelectorAll(".ar-mesaj-penceresi"));
    mesajlar.forEach(function (m) { m.hidden = true; m.classList.add("js"); });

    // Yeni bildirimler: aynı bildirim tekrar gösterilmez
    var bildirim = document.getElementById("arBildirimPenceresi");
    var bildirimAnahtari = null, sonId = 0;
    if (bildirim) {
        bildirimAnahtari = "arBildirimGosterilen:" + bildirim.getAttribute("data-kullanici");
        sonId = parseInt(bildirim.getAttribute("data-son-id"), 10) || 0;
        var gosterilen = 0;
        try { gosterilen = parseInt(localStorage.getItem(bildirimAnahtari), 10) || 0; } catch (e) { /* depolama kapalı */ }
        if (sonId <= gosterilen) bildirim = null;
    }

    function bildirimiKaydet() {
        try { localStorage.setItem(bildirimAnahtari, String(sonId)); } catch (e) { /* depolama kapalı */ }
    }

    function sonraki() {
        if (etkin) return;
        var m = mesajlar.shift();
        if (m) {
            ac(m);
            if (m.getAttribute("data-tur") === "basari") {
                setTimeout(function () { if (etkin === m) kapat(m); }, 4500);
            }
            return;
        }
        if (bildirim) {
            var b = bildirim;
            bildirim = null;
            ac(b);
            bildirimiKaydet(); // bir kez gösterildi: kapatılsa da tekrar açılmaz
        }
    }

    document.addEventListener("keydown", function (e) {
        if (e.key === "Escape" && etkin) kapat(etkin);
    });

    sonraki();
})();
