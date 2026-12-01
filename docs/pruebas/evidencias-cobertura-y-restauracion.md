# Evidencias de pruebas: cobertura y restauración (TT-013)

Registro para el Manual Técnico y el Plan de Pruebas. La cobertura se volvió a medir el 30/11/2026 sobre `dev` (versión 0.4.1), después de corregir la configuración de coverlet.

## Resultado de las pruebas automatizadas

| Dato | Valor |
| --- | --- |
| Fecha | 30/11/2026 - 9:11:18 p. m. |
| Quién | Laura Vanessa Henao López |
| Comando | `bash herramientas/cobertura/medir-cobertura.sh` |
| Pruebas | **290 en total, 290 correctas, 0 con errores, 0 omitidas** |
| Tipos | Unitarias (servicios, seguridad, navegación, datos) y de integración por HTTP de la aplicación completa (TT-012) |

## Cobertura de código (coverlet + ReportGenerator)

| Métrica | Valor |
| --- | --- |
| **Líneas** | **72,8 %** (1781 de 2444 líneas medibles) |
| **Ramas** | **55,2 % (437 de 791)** |
| **Métodos** | **71,6 % (205 de 286)** |
| Métodos cubiertos por completo | 57,6 % (165 de 286) |

| Proyecto | Líneas |
| --- | --- |
| VacanJef.Infrastructure | 91,1 % |
| VacanJef.Web | 71,8 % |
| VacanJef.Core | Sin líneas medibles: solo tiene entidades con propiedades automáticas, que no se cuentan (`SkipAutoProps`) |

Configuración en `coverlet.runsettings`: se excluyen las migraciones, el código de los generadores (`GeneratedCodeAttribute`, por ejemplo las vistas Razor compiladas) y el propio proyecto de pruebas.

### Corrección del 30/11: el código async no se medía

- **La medición anterior (27/11: 79,6 % de líneas, 57,9 % de ramas, 74,6 % de métodos) no era válida.** `coverlet.runsettings` excluía `CompilerGeneratedAttribute`, y C# marca así la máquina de estados de cada método `async` y las clases de las lambdas.
- Por eso coverlet ignoraba el cuerpo de todos los métodos `async`, donde está casi toda la lógica: reservas, estadías, notificaciones, observaciones.
- Solo contaba 829 líneas medibles; ahora cuenta 2444.
- Así se detectó: `ServicioGestionReservas` salía con 0 % aunque sus 13 pruebas pasaban. En el reporte solo aparecía su método no asíncrono (`ObtenerAsync`); `ListarAsync`, `CancelarAsync` y `OcupacionAsync` no figuraban.
- Corrección: se quitó `CompilerGeneratedAttribute` de `ExcludeByAttribute`. Con eso `ServicioGestionReservas` pasó de 0 % a 90,1 %.

### Lectura de los resultados

- **Lo que más importa está cubierto.** Los servicios con las reglas de negocio están entre el 90 % y el 100 %: reservas, gestión de reservas, estadías, observaciones, historial, notificaciones, usuarios, contraseñas, cámaras, auditoría e inicio.
- **Controladores con poca o ninguna cobertura** (Auditoria, Contrasena, DatosPersonales, Historial, Observaciones, Usuarios, entre otros): sus pruebas verifican directamente el servicio. TT-012 cubre por HTTP la autorización de esas rutas, pero no el cuerpo de cada acción.
- **Ramas (55,2 % (437 de 791)):** las ramas sin cubrir son sobre todo mensajes de error de formularios y validaciones de presentación.

### Cómo reproducir
1. `dotnet tool install --global dotnet-reportgenerator-globaltool` (una sola vez).
2. `bash herramientas/cobertura/medir-cobertura.sh`
3. Abrir el reporte HTML en `coverage/reporte/index.html`. La carpeta `coverage/` no se sube al repositorio.

En cada PR, el CI ("Compilar y probar") publica la tabla de cobertura en el resumen del run y el artefacto `reporte-cobertura`.

## Prueba de restauración (TT-011)

| Dato | Valor |
| --- | --- |
| Fecha | 26/11/2026 |
| Quién | Laura Vanessa Henao López |
| Ambiente | Local (base `VacanJefDB`) |
| Comandos | `dotnet run herramientas/respaldo/respaldo.cs -- respaldar` y `-- probar` |
| Respaldo | `VacanJefDB_20261126_143825.bak` (COPY_ONLY, CHECKSUM, RESTORE VERIFYONLY) |
| Restauración | En una base aparte (`VacanJefDB_PruebaRestauracion`); la base de trabajo no se modifica |
| Integridad | `DBCC CHECKDB` sin errores |
| Contenido | 15 tablas; última migración `20261126165209_HU009Notificaciones` |
| **Tiempo de recuperación medido** | **49,5 s** |
| Resultado | **Correcto** |

Frente a los objetivos de la Arquitectura (sección 8.11), **RPO ≤ 24 h y RTO ≤ 4 h**:
- **Local:** la restauración tardó 49,5 s, muy por debajo del RTO. El RPO se cumple si se respalda al menos una vez al día mientras se desarrolla, o antes de cada migración.
- **Producción (Azure SQL):** los respaldos automáticos de Azure permiten restaurar a un punto en el tiempo, con una pérdida de minutos, dentro del RPO. La restauración en Azure no se probó, porque crea una base que no es gratuita (ver `docs/respaldo-y-restauracion.md`).

Procedimiento completo: `docs/respaldo-y-restauracion.md`.
