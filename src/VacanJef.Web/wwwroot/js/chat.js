// HU-018: chat de consultas en tiempo real.
// - Reutiliza la conexión de SignalR de notificaciones.js (window.vjConexion): una sola conexión por usuario.
// - Envía con fetch (incluye el token antifalsificación del formulario); si fetch falla, el formulario se envía normal.
// - Los textos se ponen con textContent (nunca innerHTML) y sin estilos en línea (CSP).
(function () {
    "use strict";

    const chat = document.getElementById("vj-chat");
    if (!chat) {
        return;
    }

    const conversacionId = Number(chat.dataset.conversacion);
    const vistaPersonal = chat.dataset.personal === "true";
    const lista = document.getElementById("vj-chat-mensajes");
    const formulario = document.getElementById("vj-chat-formulario");
    const cajaError = document.getElementById("vj-chat-error");
    const vistos = new Set();

    lista.querySelectorAll("[data-mensaje]").forEach(function (li) {
        vistos.add(Number(li.dataset.mensaje));
    });

    function bajar() {
        const ultimo = lista.lastElementChild;
        if (ultimo) {
            ultimo.scrollIntoView({ block: "end" });
        }
    }

    function mostrarError(texto) {
        if (!cajaError) {
            return;
        }
        cajaError.textContent = texto || "";
        cajaError.classList.toggle("d-none", !texto);
    }

    function agregar(mensaje) {
        if (!mensaje || mensaje.conversacionId !== conversacionId || vistos.has(mensaje.id)) {
            return;
        }
        vistos.add(mensaje.id);

        const propio = mensaje.delPersonal === vistaPersonal;
        const li = document.createElement("li");
        li.className = "d-flex mb-2 " + (propio ? "justify-content-end" : "justify-content-start");
        li.dataset.mensaje = String(mensaje.id);

        const burbuja = document.createElement("div");
        burbuja.className = "p-2 rounded col-10 col-md-8 " + (propio ? "bg-primary-subtle" : "bg-light border");

        const cabecera = document.createElement("div");
        cabecera.className = "small vj-texto-suave";
        cabecera.textContent = mensaje.autor + " · " + mensaje.hora;

        const parrafo = document.createElement("p");
        parrafo.className = "mb-0 text-break";
        String(mensaje.texto).split("\n").forEach(function (linea, indice) {
            if (indice > 0) {
                parrafo.appendChild(document.createElement("br"));
            }
            parrafo.appendChild(document.createTextNode(linea.replace(/\r$/, "")));
        });

        burbuja.append(cabecera, parrafo);
        li.appendChild(burbuja);
        lista.appendChild(li);
        bajar();
    }

    bajar();

    if (window.vjConexion) {
        window.vjConexion.on("mensajeChat", agregar);
    }

    if (formulario) {
        formulario.addEventListener("submit", function (evento) {
            evento.preventDefault();
            const datos = new FormData(formulario);
            const texto = String(datos.get("Texto") || "").trim();
            if (!texto) {
                mostrarError("Escriba un mensaje.");
                return;
            }

            const boton = formulario.querySelector("button[type=submit]");
            if (boton) {
                boton.disabled = true;
            }

            fetch(formulario.action, {
                method: "POST",
                body: datos,
                headers: { "X-Requested-With": "fetch" },
                credentials: "same-origin",
            })
                .then(function (respuesta) {
                    return respuesta.json().catch(function () { return null; }).then(function (cuerpo) {
                        if (respuesta.ok && cuerpo) {
                            agregar(cuerpo);
                            formulario.reset();
                            mostrarError("");
                        } else {
                            mostrarError((cuerpo && cuerpo.error) || "No se pudo enviar el mensaje.");
                        }
                    });
                })
                .catch(function () {
                    formulario.submit();
                })
                .finally(function () {
                    if (boton) {
                        boton.disabled = false;
                    }
                });
        });
    }
})();
