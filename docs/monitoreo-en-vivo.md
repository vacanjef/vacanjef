# Monitoreo en vivo (HU-007)

Cómo funciona la cámara en VacanJef y cómo prepararla para una demostración.
Historia: HU-007 · RF-007, RNF-004, RNF-006 · RN-004 · Depende de HU-014 (cámara asignada) y TT-001 (prueba de concepto y ADR-005).

## 1. Cómo funciona

```
Webcam ──FFmpeg──► MediaMTX (RTSP :8554, WebRTC :8889)
                         ▲  2. VacanJef reenvía la oferta (WHEP)
                         │
Navegador ──1. /Monitoreo/Ver/{reserva}──► VacanJef (autoriza, audita, token de 5 min)
    │      ──3. POST /Monitoreo/Senal?token=… (oferta SDP)──► VacanJef ──► MediaMTX
    ◄══════════ 4. video WebRTC directo desde MediaMTX ══════════
```

1. El dueño abre **Monitoreo** y elige la estadía. VacanJef revisa:
   - que la reserva sea suya;
   - que esté **Activa**;
   - que tenga una cámara activa asignada (HU-014).

   Cada acceso queda en **Auditoría** con la acción `AccesoCamara`, permitido o denegado.
2. VacanJef emite un **token temporal de 5 minutos** (Data Protection), válido solo para ese usuario y esa reserva (RN-004).
3. El navegador envía su oferta WebRTC a VacanJef con el token. VacanJef vuelve a validar y la reenvía al endpoint WHEP de MediaMTX (`{MediaMTX}/{ruta}/whep`).
4. El video viaja directo de MediaMTX al navegador.

La dirección de la cámara (`UrlStream`) **nunca llega al navegador**: VacanJef solo usa su ruta (`rtsp://localhost:8554/camara1` → `camara1`).

**Si la cámara no transmite**, MediaMTX no responde a la oferta o no llega el video en 10 s. La página muestra entonces el mensaje de indisponibilidad y la **última fotografía** de la mascota (CA-HU-007-02).

**Quién puede ver:**
- El dueño ve solo sus mascotas con estadía activa.
- El cuidador y el administrador ven todas las estadías activas, sin foto de respaldo, porque la foto solo se entrega al dueño (HU-004).

## 2. Configuración

| Clave | Por defecto | Para qué |
| --- | --- | --- |
| `Monitoreo__MediaMtxWebRtc` | `http://localhost:8889` | Dirección del servidor WebRTC de MediaMTX, vista **desde el servidor de VacanJef**. En producción, la dirección del túnel (sección 7) |
| `Monitoreo__MediaMtxUsuario` | (vacío) | Usuario de lectura de MediaMTX (TT-018). Si está vacío, no se envían credenciales |
| `Monitoreo__MediaMtxClave` | (vacío) | Clave de ese usuario. **Secreto:** solo en la configuración del App Service o en variables locales, nunca en el repositorio |
| `Monitoreo__IceServers` | `[]` | Servidores STUN/TURN en JSON para el navegador (TT-018), por ejemplo `[{"urls":"turn:global.relay.metered.ca:80","username":"…","credential":"…"}]` |

## 3. Preparar la demostración (PC con la webcam)

VacanJef y MediaMTX corren **en el mismo PC**, el que tiene la cámara.

1. **Ventana 1, MediaMTX:**

   ```bash
   cd herramientas/bin/mediamtx && ./mediamtx.exe
   ```

2. **Ventana 2, la cámara:**

   ```bash
   bash herramientas/streaming/iniciar-camara-prueba.sh webcam "USB Camera"
   ```

   Debe decir `is publishing to path 'camara1'`. Sin webcam, `bash herramientas/streaming/iniciar-camara-prueba.sh` publica un patrón de prueba.

3. **Ventana 3, VacanJef:**

   ```bash
   dotnet run --project src/VacanJef.Web --launch-profile https
   ```

4. Como administrador, en **Cámaras**, registrar "Patio 1" con `rtsp://localhost:8554/camara1`.
5. Como dueño, reservar desde hoy. Como cuidador o administrador, en **Estadías**, confirmar el ingreso con la cámara "Patio 1".
6. Como dueño, abrir **Monitoreo → Ver en vivo**. Debe aparecer "En vivo. La transmisión inició en X s".

**Desde un celular en la misma red Wi-Fi:** abrir `https://<IP-del-PC>:<puerto>` en lugar de `localhost` y aceptar el aviso del certificado de desarrollo. El video llega por WebRTC desde el mismo PC.

## 4. Seguridad recomendada en MediaMTX

Por defecto, MediaMTX deja leer las cámaras a cualquiera que llegue a su puerto. Como VacanJef hace la negociación desde el mismo PC, conviene permitir la lectura **solo desde ese equipo**. En `herramientas/bin/mediamtx/mediamtx.yml`, en `authInternalUsers`, cambiar `ips: []` del usuario `any` que tiene las acciones `publish`, `read` y `playback` por:

```yaml
  ips: ['127.0.0.1', '::1']
```

Después hay que reiniciar MediaMTX. Revisar el formato en el `mediamtx.yml` de la versión instalada (probado con v1.21.4).

## 5. Limitaciones conocidas

- **En Azure** el video necesita el túnel y el servidor TURN de la sección 7, y el PC de la cámara encendido y con internet. Si alguno falla, la página muestra el respaldo (mensaje y foto).
- La "última fotografía" es la foto de la mascota (HU-004). Tomar fotos periódicas desde la cámara queda para V1.1.
- La lista de estadías no se actualiza sola; hay que recargar.

## 6. Pruebas

`tests/VacanJef.Tests/Web/MonitoreoTests.cs` cubre:
- autorización del dueño, de otro dueño, de una reserva no activa, sin cámara y del personal;
- auditoría permitida y denegada;
- token temporal (válido, de otro usuario y alterado);
- extracción de la ruta de MediaMTX;
- reenvío de la oferta a MediaMTX con un servidor simulado.
- credenciales de lectura de MediaMTX (Basic) y servidores STUN/TURN (TT-018).

## 7. Video en producción (TT-018)

En producción, VacanJef corre en Azure y MediaMTX en el PC de la guardería, detrás de su router. Para que el video llegue:

```
                 ┌─────────── túnel HTTPS (ngrok) ───────────┐
VacanJef (Azure) ──WHEP con usuario y clave──► MediaMTX (PC de la guardería)
                                                    │  ▲
Navegador del dueño ◄══ video por el servidor TURN ═╝  │ webcam (runOnDemand)
```

1. **Túnel HTTPS:** el PC abre una conexión de salida a ngrok, que publica `https://<dominio>.ngrok-free.app` hacia `localhost:8889`. Azure negocia por ahí; el router no necesita puertos abiertos. Por el túnel solo pasa la negociación (SDP), no el video.
2. **Credenciales de lectura:** MediaMTX deja publicar solo desde el propio PC (FFmpeg) y exige usuario y clave para leer. VacanJef las envía en la negociación (`Monitoreo__MediaMtxUsuario` y `Monitoreo__MediaMtxClave`). Sin ellas, cualquiera con la dirección del túnel podría ver la cámara.
3. **Servidor TURN:** MediaMTX y el navegador se encuentran en un servidor TURN (por ejemplo, metered.ca) para que el video cruce los routers. MediaMTX lo usa con `webrtcICEServers2` y el navegador con `Monitoreo__IceServers`.

**Configuración en el App Service** (Variables de entorno, nunca en el repositorio):

| Variable | Valor |
| --- | --- |
| `Monitoreo__MediaMtxWebRtc` | `https://<dominio>.ngrok-free.app` |
| `Monitoreo__MediaMtxUsuario` | `vacanjef` |
| `Monitoreo__MediaMtxClave` | La clave generada en el PC de la cámara |
| `Monitoreo__IceServers` | El JSON de servidores STUN/TURN |

**En el PC de la cámara**, el script local `configurar-camara-produccion.ps1` (fuera del repositorio) escribe `mediamtx-vacanjef.yml` con las credenciales y el TURN, deja ngrok y MediaMTX arrancando al iniciar sesión y genera los valores para Azure.

**Requisitos:** el PC encendido, con la webcam conectada e internet (1 a 2 Mbps de subida para 640×480). Los planes gratuitos de ngrok y del TURN tienen límites mensuales de datos, suficientes para demostraciones.

**Seguridad:** el acceso sigue pasando por VacanJef (estadía activa, token de 5 minutos y auditoría). Las credenciales del TURN llegan solo a la página de video de un usuario autorizado; para operación real se recomiendan credenciales TURN temporales.
