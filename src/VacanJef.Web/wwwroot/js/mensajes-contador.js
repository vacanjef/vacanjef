// HU-018: número amarillo de mensajes sin leer en el botón "💬 Chat" (abajo a la derecha). Solo dueños.
// - Usa la conexión de SignalR de notificaciones.js (window.vjConexion), sin abrir otra.
// - Si la respuesta llega a la consulta que el dueño tiene abierta en el chat, se marca como leída y no sube el número.
// - Sin innerHTML ni estilos en línea (CSP).
(function () {
    "use strict";

    const boton = document.getElementById("vj-cf-boton");
    const contador = document.getElementById("vj-cf-aviso");
    if (!boton || !contador) {
        return;
    }

    let espera = null;

    function fijar(noLeidos) {
        const total = Number(noLeidos) || 0;
        contador.textContent = total > 99 ? "99+" : String(total);
        contador.classList.toggle("d-none", total === 0);
        boton.setAttribute("aria-label", "Chat, mensajes sin leer: " + total);
    }

    function pedir(url, opciones) {
        return fetch(url, Object.assign({
            credentials: "same-origin",
            headers: { "X-Requested-With": "fetch" },
        }, opciones))
            .then(function (respuesta) { return respuesta.ok ? respuesta.json() : null; })
            .then(function (datos) {
                if (datos && typeof datos.noLeidos === "number") {
                    fijar(datos.noLeidos);
                }
            })
            .catch(function () {
                // Sin conexión: el número se corrige al recargar la página
            });
    }

    // Agrupa varios eventos seguidos en una sola consulta al servidor
    function actualizar() {
        clearTimeout(espera);
        espera = setTimeout(function () { pedir("/Mensajes/NoLeidos"); }, 300);
    }

    function leer(conversacionId) {
        const token = document.querySelector("input[name='__RequestVerificationToken']");
        const datos = new FormData();
        if (token) {
            datos.append("__RequestVerificationToken", token.value);
        }
        pedir("/Mensajes/Leer/" + conversacionId, { method: "POST", body: datos });
    }

    function estaALaVista(conversacionId) {
        const flotante = document.querySelector(".vj-chat-flotante");
        return Boolean(flotante && flotante.dataset.conversacionVisible === String(conversacionId));
    }

    window.vjMensajes = { actualizar: actualizar };

    if (window.vjConexion) {
        window.vjConexion.on("mensajeChat", function (mensaje) {
            if (!mensaje || !mensaje.delPersonal) {
                return; // mensaje propio
            }
            if (estaALaVista(mensaje.conversacionId)) {
                leer(mensaje.conversacionId);
            } else {
                actualizar();
            }
        });
    }
})();
