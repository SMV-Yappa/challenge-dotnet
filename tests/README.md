# Pruebas del backend

La suite usa xUnit y `WebApplicationFactory` para enviar solicitudes HTTP a los endpoints reales del backend. Cada caso inicia la aplicación con una base SQLite nueva en memoria, aplica su esquema y carga los datos iniciales. Las pruebas no requieren levantar un servidor aparte ni modificar `backend/consultas.db`.

## Cobertura prevista

| Área | Qué comprueba |
|---|---|
| Inicio y catálogos | Swagger disponible, sedes cargadas, profesionales y su sede asociada. |
| Afiliados | Alta, listado, detalle, edición y baja. Verifica que el nombre quede guardado, que las operaciones sobre identificadores inexistentes devuelvan 404 y que las consultas se conserven al borrar un afiliado. |
| Alta y lectura de consultas | Alta en `Pendiente`, fecha de creación, ruta del recurso creado, relaciones en listado y detalle, modalidad válida y restricciones de afiliado, profesional y horario. |
| Cambios de estado | Liberación del horario, cancelación repetida, cancelación antes del turno en ambas rutas, validaciones de fecha, estados finales sin retrocesos, opciones que recibe Vue, destinos inválidos y respuestas 404. |
| Advertencias por cancelación | Umbral de 24 horas, atribución al afiliado, confirmación por enlace, no duplicación, bloqueo al llegar a tres y vencimiento un mes después. |
| Motivos de cancelación | Guarda las tres opciones, rechaza motivos inválidos o ausentes, preserva el primer motivo al reintentar y actualiza un esquema anterior sin perder el historial. |
| Agenda | Semana de lunes a viernes, grilla de 30 minutos, horarios vencidos, disponibilidad por profesional y afiliado y rechazo de altas fuera de grilla. |
| Cupo de Nutrición | Un turno presencial por mes y seis por año calendario. Comprueba el año solicitado, los estados, las modalidades, las especialidades y la recuperación de cupo al cancelar. |
| Correos simulados | Recordatorio del día anterior, datos del turno, avisos de cancelación, reintentos sin duplicados y validación del enlace, afiliado y plazo. |
| Entrega de correos | Redirección exclusiva de testing, destinatario del afiliado en producción, separación de colas y registro de errores. La prueba usa un transporte falso. |

## Comandos para cuando se autorice la ejecución

Ejecutalos desde la raíz del proyecto con el SDK de .NET 8 o uno compatible con `net8.0`. La primera ejecución restaura las dependencias declaradas en el proyecto de pruebas. `dotnet test` también compila el proyecto.

Para ejecutar la suite completa:

```powershell
dotnet test tests/ConsultasPlan.Tests/ConsultasPlan.Tests.csproj
```

Para ejecutar solo los casos de cupo anual:

```powershell
dotnet test tests/ConsultasPlan.Tests/ConsultasPlan.Tests.csproj --filter 'FullyQualifiedName~CupoAnualTests'
```

La matriz de aceptación del cupo está en el [análisis del challenge](../docs/analisis-challenge.md#casos-de-aceptación-para-la-implementación).
