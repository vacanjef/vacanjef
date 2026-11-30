// Portada pública (TT-014): reloj del chip "En vivo" en hora de Colombia.
// Con "reducir movimiento" activado, los carruseles quedan en pausa.
(function () {
    "use strict";

    var reducir = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    if (reducir && window.bootstrap) {
        document.querySelectorAll("[data-vj-carrusel]").forEach(function (carrusel) {
            window.bootstrap.Carousel.getOrCreateInstance(carrusel, { ride: false }).pause();
        });
    }

    var relojes = document.querySelectorAll("[data-vj-reloj]");
    if (relojes.length === 0 || !window.Intl) {
        return;
    }

    var formato = new Intl.DateTimeFormat("es-CO", {
        hour: "2-digit", minute: "2-digit", second: "2-digit", hour12: false, timeZone: "America/Bogota"
    });

    function actualizar() {
        var hora = formato.format(new Date());
        relojes.forEach(function (reloj) {
            reloj.textContent = hora;
            reloj.hidden = false;
        });
    }

    actualizar();
    window.setInterval(actualizar, 1000);
})();
