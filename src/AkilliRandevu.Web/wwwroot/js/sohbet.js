// Sohbet asistanı balonu. Geçmiş yalnızca bu sekmede (sessionStorage) tutulur; sunucu saklamaz.
(function () {
    "use strict";

    var kok = document.getElementById("arSohbet");
    if (!kok) return;

    var panel = document.getElementById("arSohbetPanel");
    var dugme = document.getElementById("arSohbetDugme");
    var kapat = document.getElementById("arSohbetKapat");
    var liste = document.getElementById("arSohbetMesajlar");
    var form = document.getElementById("arSohbetForm");
    var girdi = document.getElementById("arSohbetGirdi");
    var oneriler = document.getElementById("arSohbetOneriler");
    var adres = kok.getAttribute("data-adres");
    var token = kok.querySelector("input[name='__RequestVerificationToken']").value;
    var ANAHTAR = "arSohbetGecmis";
    var gecmis = [];
    var bekliyor = false;

    function oku() {
        try { gecmis = JSON.parse(sessionStorage.getItem(ANAHTAR) || "[]"); } catch (e) { gecmis = []; }
        if (!Array.isArray(gecmis)) gecmis = [];
    }

    function yaz() {
        try { sessionStorage.setItem(ANAHTAR, JSON.stringify(gecmis.slice(-20))); } catch (e) { /* özel pencere vb. */ }
    }

    function mesajEkle(rol, metin, ek) {
        var d = document.createElement("div");
        d.className = "ar-mesaj " + rol + (ek && ek.acil ? " acil" : "");
        d.textContent = metin; // HTML olarak değil düz metin olarak: XSS'e kapalı
        if (ek && ek.baglantiAdresi && ek.baglantiAdi) {
            var a = document.createElement("a");
            a.href = ek.baglantiAdresi; // yalnızca sunucunun izin listesinden gelen site içi adres
            a.className = "ar-mesaj-baglanti";
            a.textContent = ek.baglantiAdi + " →";
            d.appendChild(document.createElement("br"));
            d.appendChild(a);
        }
        if (ek && ek.acil) {
            var tel = document.createElement("a");
            tel.href = "tel:112";
            tel.className = "btn btn-danger btn-sm mt-2 d-inline-block";
            tel.textContent = "112'yi ara";
            d.appendChild(document.createElement("br"));
            d.appendChild(tel);
        }
        liste.appendChild(d);
        liste.scrollTop = liste.scrollHeight;
        return d;
    }

    function ac() {
        panel.hidden = false;
        dugme.setAttribute("aria-expanded", "true");
        kok.classList.add("acik");
        girdi.focus();
        liste.scrollTop = liste.scrollHeight;
    }

    function kapa() {
        panel.hidden = true;
        dugme.setAttribute("aria-expanded", "false");
        kok.classList.remove("acik");
        dugme.focus();
    }

    function gonder(soru) {
        soru = (soru || "").trim();
        if (!soru || bekliyor) return;
        bekliyor = true;
        oneriler.hidden = true;
        mesajEkle("kullanici", soru);
        var yaziyor = mesajEkle("asistan yaziyor", "Yazıyor…");
        var onceki = gecmis.slice(-6);
        gecmis.push({ rol: "kullanici", metin: soru });
        yaz();

        fetch(adres, {
            method: "POST",
            headers: { "Content-Type": "application/json", "RequestVerificationToken": token },
            credentials: "same-origin",
            body: JSON.stringify({ gecmis: onceki, soru: soru })
        })
            .then(function (r) {
                if (!r.ok) throw new Error("HTTP " + r.status);
                return r.json();
            })
            .then(function (y) {
                yaziyor.remove();
                mesajEkle("asistan", y.metin, y);
                gecmis.push({ rol: "asistan", metin: y.metin });
                yaz();
            })
            .catch(function () {
                yaziyor.remove();
                mesajEkle("asistan", "Şu anda cevap veremiyorum. Lütfen sayfayı yenileyip tekrar deneyin.");
            })
            .finally(function () {
                bekliyor = false;
                girdi.focus();
            });
    }

    oku();
    gecmis.forEach(function (m) { mesajEkle(m.rol === "asistan" ? "asistan" : "kullanici", m.metin); });
    if (gecmis.length > 0) oneriler.hidden = true;

    dugme.addEventListener("click", function () { panel.hidden ? ac() : kapa(); });
    kapat.addEventListener("click", kapa);
    panel.addEventListener("keydown", function (e) { if (e.key === "Escape") kapa(); });
    form.addEventListener("submit", function (e) {
        e.preventDefault();
        var s = girdi.value;
        girdi.value = "";
        gonder(s);
    });
    oneriler.addEventListener("click", function (e) {
        if (e.target.classList.contains("ar-oneri")) gonder(e.target.textContent);
    });
})();
