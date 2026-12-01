// Portada pública (TT-014): con "reducir movimiento" activado, los carruseles quedan en pausa.
(function () {
    "use strict";

    var reducir = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    if (reducir && window.bootstrap) {
        document.querySelectorAll("[data-vj-carrusel]").forEach(function (carrusel) {
            window.bootstrap.Carousel.getOrCreateInstance(carrusel, { ride: false }).pause();
        });
    }
})();
