// Portada pública (TT-014): aparición suave de las secciones al desplazarse.
// Respeta "reducir movimiento": sin animaciones y con el carrusel en pausa.
(function () {
    "use strict";

    var reducir = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    var carrusel = document.getElementById("carruselPortada");

    if (reducir) {
        if (carrusel && window.bootstrap) {
            window.bootstrap.Carousel.getOrCreateInstance(carrusel).pause();
        }
        return;
    }

    var elementos = document.querySelectorAll(".vj-revelar");
    if (!("IntersectionObserver" in window) || elementos.length === 0) {
        return;
    }

    document.documentElement.classList.add("vj-animar");
    var observador = new IntersectionObserver(function (entradas) {
        entradas.forEach(function (entrada) {
            if (entrada.isIntersecting) {
                entrada.target.classList.add("vj-visible");
                observador.unobserve(entrada.target);
            }
        });
    }, { rootMargin: "0px 0px -10% 0px", threshold: 0.1 });

    elementos.forEach(function (elemento) { observador.observe(elemento); });
})();
