# Análisis del challenge técnico

**Estado de este documento.** Revisión del enunciado y del código base. Se corrigieron los errores de compilación reportados y se implementaron las transiciones de estado. El [registro de cambios](cambios.md) indica la evidencia y el estado de verificación de cada intervención.

## Qué pide la consigna

1. Revisar el sistema existente de gestión de consultas médicas y corregir los problemas que se decida abordar.
2. Implementar un cupo de seis consultas de nutrición por año con un máximo de una por mes. Aplica a consultas presenciales y el cupo sin usar vence.
3. Entregar en Odoo, en el plazo de una semana desde la recepción, un PDF técnico que explique cambios, motivos, supuestos y exclusiones. El PDF lleva el enlace al repositorio o va acompañado por el proyecto comprimido. Si el trabajo queda parcial, se entrega igual y se documentan prioridades y pendientes. Si se elige un repositorio, el PDF pide subir primero la base, crear una rama según los lineamientos de la organización y conservar el acceso hasta recibir feedback. [Enunciado, págs. 1–3](../../Enunciado%20Challenge%20Desarrollador%20.NET.pdf)

## Cambios propuestos

### 1. Recuperar la compilación del backend

**Estado.** Implementado y verificado. El intento inicial de arranque se detuvo durante la compilación con dos diagnósticos `CS1061`. La primera línea de la salida informa qué perfil de arranque seleccionó `dotnet run`. Los diagnósticos apuntan a dos archivos C#.

- **Edición del afiliado.** `Update` intentaba leer `afiliado.Nombre`. Se corrigió la asignación para leer `afiliado.NombreCompleto`, que corresponde al campo existente `nombreCompleto`. [Controlador de afiliados](../backend/Controllers/AfiliadosController.cs), [modelo](../backend/Models/Afiliado.cs)
- **Registro de atención.** `IsInCurrentYear()` estaba declarado en un espacio de nombres que el controlador no importaba. Se agregó `using ConsultasPlan.Helpers;` para conservar la comprobación existente del año en curso. [Controlador de consultas](../backend/Controllers/ConsultasController.cs), [extensión](../backend/Helpers/DateTimeExtensions.cs)

### 2. Aplicar el cupo al agendar en la API

**Estado.** Se implementaron ambos límites. La comprobación con la suite de integración queda pendiente.

- **Qué cambió.** El alta de Nutrición presencial comprueba el mes y el año calendario de la fecha elegida. Muestra un mensaje distinto según cuál de los dos límites se alcanzó. También se aplica el control de agenda por afiliado. [Reglas de alta](../backend/Controllers/ConsultasController.cs)
- **Por qué funcional.** Dos turnos de nutrición en el mismo mes o siete en el mismo año exceden el plan, aunque se reserven con profesionales o sedes diferentes. Las consultas virtuales y las de otras especialidades no usan este cupo.
- **Por qué técnico.** El alta consulta el historial por `AfiliadoId`, `FechaHora`, modalidad, especialidad y estado. Evalúa el mes y el año completos dentro de la misma transacción que guarda el turno. `ConsultasUsadas` no contiene un período ni un desglose por especialidad, modalidad o estado. [Alta de consultas](../backend/Controllers/ConsultasController.cs), [modelo de consulta](../backend/Models/Consulta.cs), [modelo de profesional](../backend/Models/Profesional.cs)
- **Cómo comprobarlo.** Verificar los casos de la matriz, incluida una prueba de altas concurrentes con distintos profesionales para aislar el cupo del conflicto de agenda.

### 3. Aplicar las mismas reglas a todos los cambios de estado

**Estado.** Implementado, con compilación y ejecución pendientes.

- **Qué cambió.** Las acciones específicas y el selector general validan la misma tabla de estados y condiciones de fecha. `Cancelado`, `Atendido` e `Inasistencia` son finales. [Reglas del dominio](../backend/Models/ReglasEstadoConsulta.cs)
- **Por qué funcional.** Un turno que ya tiene un resultado conserva su estado y, cuando se implemente el cupo, una cancelación válida podrá liberar su lugar.
- **Por qué técnico.** Se reemplazó la asignación directa del `PUT` por el mismo flujo de validación y guardado de las otras rutas. Al incorporar el motivo, la cancelación pasó a `POST` para recibirlo en el cuerpo de la solicitud. [Controlador de consultas](../backend/Controllers/ConsultasController.cs)
- **Cómo comprobarlo.** Verificar cancelaciones antes y después del inicio, una cancelación repetida y los conflictos de estado final. Comprobar además que las cancelaciones del afiliado con menos de 24 horas sumen una advertencia y que la tercera impida agendar hasta el vencimiento. [Pruebas de transiciones](../tests/ConsultasPlan.Tests/TransicionesConsultaTests.cs), [pruebas de advertencias](../tests/ConsultasPlan.Tests/AdvertenciasCancelacionTests.cs)

### 4. Mostrar el resultado de cada operación en Vue

- **Qué se cambiaría.** Mostrar en el formulario el motivo de rechazo del turno y mantener los datos ingresados. Actualizar lista y detalle luego de cancelar o registrar una inasistencia, y mostrar un mensaje si la operación falla.
- **Por qué funcional.** Quien agenda puede saber si debe elegir otro mes o si agotó el cupo anual. Quien cambia un estado puede comprobar de inmediato el resultado.
- **Por qué técnico.** El alta oculta `mensaje` detrás de una alerta genérica. Los métodos de cancelación e inasistencia indicados esperan la llamada a la API sin manejar el error ni reflejar el nuevo estado. El detalle puede recargar la consulta por ID para conservar los datos de afiliado y profesional, porque los endpoints que modifican estados devuelven la entidad sin cargar esas relaciones. La columna existente `Consultas usadas` debe revisarse si puede interpretarse como saldo de nutrición. Su valor actual proviene de un campo sin período y cargado por el seeder. [Formulario de alta](../frontend/src/views/ConsultaNueva.vue), [detalle](../frontend/src/views/ConsultaDetalle.vue), [lista de consultas](../frontend/src/views/ConsultasList.vue), [lista de afiliados](../frontend/src/views/AfiliadosList.vue)
- **Cómo comprobarlo.** Desde Vue, provocar ambos rechazos de cupo, verificar que el formulario conserve lo ingresado y comprobar que lista y detalle reflejen una cancelación válida y muestren el rechazo de una inválida.

#### Hallazgos de la revisión estática del frontend

La compilación inicial exitosa fue informada por el usuario. Los siguientes comportamientos se identificaron al revisar las pantallas y las respuestas de la API. Las acciones de estado se corrigieron y siguen pendientes de verificar en el navegador. Los hallazgos del formulario y los errores de carga quedan pendientes de implementación.

| Prioridad | Problema observado | Cambio propuesto y verificación |
|---|---|---|
| Alta | Después de cancelar desde la lista o el detalle, o de marcar una inasistencia desde el detalle, Vue descarta la respuesta. El estado queda desactualizado y el rechazo de la API pasa sin mensaje para el usuario. | Refrescar el estado al confirmar la operación y mostrar el motivo si falla. Verificar una cancelación válida y una inválida, y una inasistencia en un turno pasado y en uno futuro. [Lista](../frontend/src/views/ConsultasList.vue), [detalle](../frontend/src/views/ConsultaDetalle.vue) |
| Alta | El detalle reemplaza toda la consulta con la respuesta de atención o de actualización de estado. Esas acciones del backend guardan el estado sin cargar `Afiliado` y `Profesional`, de modo que los datos relacionados pueden quedar en blanco. | Recargar el detalle después de guardar o actualizar solo los campos devueltos que correspondan a la operación. Verificar que se mantengan nombre, DNI, profesional y especialidad. [Detalle](../frontend/src/views/ConsultaDetalle.vue), [respuestas de la API](../backend/Controllers/ConsultasController.cs) |
| Media | El alta permite enviar afiliado, profesional y fecha vacíos. Los selectores vacíos se convierten en `0` y la fecha vacía se envía como cadena. El formulario también muestra la misma alerta genérica para un afiliado bloqueado y un turno ocupado. | Validar los tres campos antes del envío y mostrar el mensaje devuelto por la API cuando exista. Verificar que un formulario incompleto no haga el `POST` y que los rechazos válidos tengan motivos distinguibles. [Formulario de alta](../frontend/src/views/ConsultaNueva.vue) |
| Media | Si el detalle devuelve 404 o falla, sigue mostrando «Cargando…». En las listas, la carga inicial y el error dejan el mismo mensaje que una lista vacía. | Mostrar estados explícitos de carga, error y respuesta vacía. Probar un ID inexistente y simular falta de conexión para comprobar que la pantalla informe lo ocurrido. [Detalle](../frontend/src/views/ConsultaDetalle.vue), [lista de consultas](../frontend/src/views/ConsultasList.vue), [lista de afiliados](../frontend/src/views/AfiliadosList.vue) |

## Supuestos propuestos para el cupo

| Punto | Criterio propuesto y motivo |
|---|---|
| Período | Mes y año calendario según la fecha del turno (`FechaHora`), en hora de Argentina como supuesto coherente con las sedes y la interfaz. Con `datetime-local`, la API recibe una fecha sin offset. Antes de cambiar su representación, comprobar cómo interpretar los registros de SQLite cerca de medianoche y de los cambios de período. |
| Alcance | Cupo por afiliado, compartido entre profesionales y sedes. La especialidad sale del profesional asociado. El conjunto inicial usa `Nutrición` como texto. Verificar variantes presentes en datos existentes antes de decidir si hace falta normalizarlo. |
| Estados | `Pendiente` y `Confirmado` reservan cupo. `Atendido` e `Inasistencia` lo consumen bajo el supuesto de que se asignó y mantuvo el horario. `Cancelado` libera cupo si la cancelación es válida. El enunciado deja abierta esta decisión. |
| Saldo | Cada mes admite hasta un turno, incluso si hubo meses sin uso. El año siguiente dispone de su propio límite de seis. |
| Historial | Los turnos existentes cuentan según los mismos criterios si conservan afiliado. La eliminación actual de afiliados desasocia sus consultas. Que un afiliado recreado recupere su historial requeriría una decisión de identidad y un cambio de datos aparte. |

## Casos de aceptación para la implementación

| Escenario | Resultado esperado |
|---|---|
| Primera consulta presencial de nutrición en un mes, con saldo anual y sin otros impedimentos | Se crea en `Pendiente`. |
| Segunda del mismo mes, con otro profesional o sede | Se rechaza por límite mensual. |
| Cinco consultas que cuentan en el año y el mes elegido está libre | Se admite la sexta. |
| Seis consultas que cuentan en el año y el mes elegido está libre | Se rechaza por límite anual. |
| Diciembre y enero, o un turno futuro agendado con anticipación | Cada consulta se asigna al mes y año de su fecha de turno. |
| Mes anterior sin uso y segundo turno en el mes elegido | Se rechaza el segundo. El saldo mensual anterior vence. |
| Nutrición virtual o presencial de otra especialidad | Queda fuera del cálculo y conserva sus validaciones habituales. |
| Turno cancelado con anticipación válida | Permite volver a usar ese lugar si queda saldo anual. |
| Turno pendiente, confirmado, atendido o marcado como inasistencia | Cuenta de acuerdo con el supuesto de estados. |
| Dos solicitudes simultáneas que compiten por el mismo mes o el último lugar del año | Solo se guarda una dentro del cupo. |
| Afiliado bloqueado o profesional ocupado a la misma hora | Se conserva el rechazo existente. |

## Alcance propuesto y orden

Primero recuperar la compilación y establecer una verificación de base. Después implementar el cupo y las transiciones que afectan su cálculo. Completar la visualización del resultado y verificar el flujo desde la API y Vue con una base de prueba. Antes de proponer cambios de esquema, revisar la compatibilidad con bases ya creadas porque el arranque actual usa `EnsureCreated`. [Arranque del backend](../backend/Program.cs)

Dejar para una revisión aparte el rediseño del catálogo de especialidades, la eliminación o recuperación de afiliados y los cambios generales de infraestructura. Esos temas exceden la regla solicitada y pueden requerir decisiones sobre datos o compatibilidad. La carpeta recibida no tiene un repositorio Git inicializado. La preparación de repositorio y rama queda pendiente si se elige esa modalidad de entrega.
