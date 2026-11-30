// HU-018: chat flotante del dueño (abajo a la derecha).
// - Al abrirlo trae la consulta abierta más reciente (/Mensajes/Widget) o muestra el formulario para abrir una.
// - Envía con fetch (incluye el token antifalsificación de cada formulario).
// - Tiempo real con la conexión de notificaciones.js (window.vjConexion), sin abrir otra.
// - Textos con textContent (nunca innerHTML) y sin estilos en línea (CSP).
(function () {
    "use strict";

    const raiz = document.querySelector(".vj-chat-flotante");
    if (!raiz) {
        return;
    }

    const boton = document.getElementById("vj-cf-boton");
    const panel = document.getElementById("vj-cf-panel");
    const cerrar = document.getElementById("vj-cf-cerrar");
    const cargando = document.getElementById("vj-cf-cargando");
    const asunto = document.getElementById("vj-cf-asunto");
    const lista = document.getElementById("vj-cf-mensajes");
    const cuerpo = panel.querySelector(".vj-cf-cuerpo");
    const formularioNueva = document.getElementById("vj-cf-nueva");
    const formularioEnviar = document.getElementById("vj-cf-enviar");
    const cajaError = document.getElementById("vj-cf-error");
    const aviso = document.getElementById("vj-cf-aviso");

    let conversacionId = null;
    const vistos = new Set();

    function mostrar(elemento, visible) {
        elemento.classList.toggle("d-none", !visible);
    }

    function mostrarError(texto) {
        cajaError.textContent = texto || "";
        mostrar(cajaError, Boolean(texto));
    }

    function bajar() {
        cuerpo.scrollTop = cuerpo.scrollHeight;
    }

    function burbuja(mensaje) {
        const propio = !mensaje.delPersonal;
        const li = document.createElement("li");
        li.className = "d-flex mb-2 " + (propio ? "justify-content-end" : "justify-content-start");

        const caja = document.createElement("div");
        caja.className = "vj-cf-burbuja p-2 rounded small " + (propio ? "bg-primary-subtle" : "bg-light border");

        const cabecera = document.createElement("div");
        cabecera.className = "vj-texto-suave";
        cabecera.textContent = mensaje.autor + " · " + mensaje.hora;

        const parrafo = document.createElement("p");
        parrafo.className = "mb-0 text-break";
        String(mensaje.texto).split("\n").forEach(function (linea, indice) {
            if (indice > 0) {
                parrafo.appendChild(document.createElement("br"));
            }
            parrafo.appendChild(document.createTextNode(linea.replace(/\r$/, "")));
        });

        caja.append(cabecera, parrafo);
        li.appendChild(caja);
        return li;
    }

    function agregar(mensaje) {
        if (!mensaje || mensaje.conversacionId !== conversacionId || vistos.has(mensaje.id)) {
            return;
        }
        vistos.add(mensaje.id);
        lista.appendChild(burbuja(mensaje));
        bajar();
    }

    function mostrarConversacion(conversacion) {
        conversacionId = conversacion.id;
        raiz.dataset.conversacionVisible = String(conversacion.id);
        vistos.clear();
        lista.replaceChildren();
        asunto.textContent = conversacion.asunto;
        mostrar(asunto, true);
        mostrar(formularioNueva, false);
        conversacion.mensajes.forEach(agregar);
        formularioEnviar.action = "/Mensajes/Enviar/" + conversacion.id;
        mostrar(formularioEnviar, true);
        bajar();
    }

    function mostrarFormularioNueva() {
        conversacionId = null;
        delete raiz.dataset.conversacionVisible;
        vistos.clear();
        lista.replaceChildren();
        mostrar(asunto, false);
        mostrar(formularioEnviar, false);
        mostrar(formularioNueva, true);
    }

    function pedir(url, opciones) {
        return fetch(url, Object.assign({
            credentials: "same-origin",
            headers: { "X-Requested-With": "fetch" },
        }, opciones)).then(function (respuesta) {
            return respuesta.json().catch(function () { return null; }).then(function (cuerpo) {
                if (!respuesta.ok) {
                    throw new Error((cuerpo && cuerpo.error) || "No se pudo completar la acción. Intente de nuevo.");
                }
                return cuerpo;
            });
        });
    }

    function cargar() {
        mostrar(cargando, true);
        mostrarError("");
        return pedir("/Mensajes/Widget")
            .then(function (datos) {
                if (datos && datos.conversacion) {
                    mostrarConversacion(datos.conversacion);
                } else {
                    mostrarFormularioNueva();
                }
            })
            .catch(function (error) { mostrarError(error.message); })
            .finally(function () {
                mostrar(cargando, false);
                if (window.vjMensajes) {
                    window.vjMensajes.actualizar(); // al abrir, la consulta queda leída
                }
            });
    }

    function abrir() {
        mostrar(panel, true);
        boton.setAttribute("aria-expanded", "true");
        mostrar(aviso, false);
        cargar();
    }

    function cerrarPanel() {
        mostrar(panel, false);
        delete raiz.dataset.conversacionVisible;
        boton.setAttribute("aria-expanded", "false");
        boton.focus();
    }

    function enviar(formulario, alTerminar) {
        const botonEnviar = formulario.querySelector("button[type=submit]");
        if (botonEnviar) {
            botonEnviar.disabled = true;
        }
        mostrarError("");
        pedir(formulario.action, { method: "POST", body: new FormData(formulario) })
            .then(function (cuerpo) {
                formulario.reset();
                alTerminar(cuerpo);
            })
            .catch(function (error) { mostrarError(error.message); })
            .finally(function () {
                if (botonEnviar) {
                    botonEnviar.disabled = false;
                }
            });
    }

    boton.addEventListener("click", function () {
        if (panel.classList.contains("d-none")) {
            abrir();
        } else {
            cerrarPanel();
        }
    });

    cerrar.addEventListener("click", cerrarPanel);

    document.addEventListener("keydown", function (evento) {
        if (evento.key === "Escape" && !panel.classList.contains("d-none")) {
            cerrarPanel();
        }
    });

    formularioNueva.addEventListener("submit", function (evento) {
        evento.preventDefault();
        enviar(formularioNueva, function () { cargar(); });
    });

    formularioEnviar.addEventListener("submit", function (evento) {
        evento.preventDefault();
        if (!String(new FormData(formularioEnviar).get("Texto") || "").trim()) {
            mostrarError("Escriba un mensaje.");
            return;
        }
        enviar(formularioEnviar, agregar);
    });

    if (window.vjConexion) {
        window.vjConexion.on("mensajeChat", function (mensaje) {
            if (panel.classList.contains("d-none")) {
                if (mensaje && mensaje.delPersonal) {
                    // el número del botón lo sube mensajes-contador.js
                }
            } else {
                agregar(mensaje);
            }
        });
    }
})();
