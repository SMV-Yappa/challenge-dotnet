# Cambios implementados

## Verificación del backend

`dotnet build ConsultasPlan.sln --no-restore`, ejecutado desde `backend`, finalizó con cero errores y cero advertencias. Arranqué el backend compilado con una base SQLite temporal generada por la aplicación. El documento de Swagger respondió HTTP 200. Las verificaciones de esta etapa se concentraron en los dos flujos corregidos.

Después de esa verificación se agregaron comentarios junto a las dos correcciones para explicar su motivo y propósito. La comprobación de esos comentarios fue por lectura del código.

## 1. Guardar el nombre completo al editar un afiliado

**Estado.** Verificado.

- **Qué cambió.** Al editar un afiliado, el controlador ahora copia `NombreCompleto` desde la solicitud. Antes hacía referencia a la propiedad `Nombre`, que el modelo no define, y la API no compilaba.
- **Motivo funcional.** El operador puede actualizar el nombre completo de un afiliado usando el campo `nombreCompleto` que ya recibe la API.
- **Motivo técnico.** La asignación usa la propiedad existente de `Afiliado`. Es una corrección localizada en `Update`, sin migración de SQLite ni cambios en el contrato. [Controlador](../backend/Controllers/AfiliadosController.cs), [modelo](../backend/Models/Afiliado.cs)
- **Evidencia.** `PUT /afiliados/{id}` respondió HTTP 200. Un `GET /afiliados/{id}` posterior devolvió el nombre actualizado que quedó guardado.
- **Supuestos y alcance.** Se conservó el modelo de edición que usa la API. Las demás validaciones de afiliados quedan fuera de este cambio.

## 2. Recuperar la comprobación del año al registrar una atención

**Estado.** Verificado.

- **Qué cambió.** El controlador de consultas importa `ConsultasPlan.Helpers` para poder llamar al método `IsInCurrentYear()` al registrar una atención.
- **Motivo funcional.** La acción conserva la regla existente que permite registrar atenciones para turnos del año en curso y rechaza turnos de otros años.
- **Motivo técnico.** C# resuelve el método de extensión desde su espacio de nombres. Importarlo permite reutilizar la comparación que ya existe en `DateTimeExtensions`, con el cambio acotado al controlador. [Controlador](../backend/Controllers/ConsultasController.cs), [extensión](../backend/Helpers/DateTimeExtensions.cs)
- **Evidencia.** `POST /consultas/{id}/atencion` devolvió HTTP 200 y estado `Atendido` para un turno del año en curso. Para un turno del año anterior devolvió HTTP 400 con el mensaje esperado, y una lectura posterior confirmó que seguía en `Pendiente`.
- **Supuestos y alcance.** La regla utiliza el año local del servidor, como en la implementación existente. La revisión de las demás transiciones y la política de cupo quedan pendientes.

## 3. Preparar las pruebas de integración del backend

**Estado.** Archivos de pruebas implementados y revisados estáticamente. Compilación y ejecución pendientes de autorización.

- **Qué cambió.** Se agregó un proyecto de pruebas que cubre los endpoints de afiliados, consultas, profesionales y sedes. También comprueba que Swagger esté disponible.
- **Motivo funcional.** Los casos permiten verificar flujos completos, como agendar, rechazar un turno, modificar su estado y volver a consultarlo para comprobar qué quedó guardado.
- **Motivo técnico.** Las solicitudes pasan por el backend real con una base SQLite en memoria por caso. Así se comprueban el enrutamiento, la serialización y la persistencia sin usar la base de trabajo. Las dependencias de pruebas están declaradas en su propio proyecto.
- **Evidencia.** La revisión estática contrastó los casos con las rutas, la lógica de los controladores y el modelo de datos. La tabla de cobertura y los comandos están en la [guía de pruebas](../tests/README.md).
- **Supuestos y alcance.** Los casos de cupo mensual y anual, cancelación a menos de 24 horas y transición genérica a inasistencia se pueden ejecutar con el filtro `ReglaPendiente`. El código actual indica que deberían fallar. Las demás reglas propuestas del cupo conservan sus casos de aceptación en el análisis.

## 4. Mostrar «Ver» como botón azul en el listado de consultas

**Estado.** Implementado.

- **Qué cambió.** La acción «Ver» se muestra como un botón azul en cada fila del listado de consultas.
- **Motivo funcional.** El operador puede identificar el acceso al detalle junto a la acción «Cancelar».
- **Motivo técnico.** El botón reutiliza el estilo global de la aplicación y navega con Vue Router a la ruta de detalle existente. [Listado de consultas](../frontend/src/views/ConsultasList.vue), [estilo global](../frontend/src/App.vue)
- **Evidencia.** Revisé en el código que el botón usa el identificador de la fila y que su ruta coincide con la configuración del router. La verificación visual queda pendiente.
- **Supuestos y alcance.** El cambio se limita a la acción «Ver» en el listado.

## 5. Alinear las acciones del listado de consultas

**Estado.** Implementado.

- **Qué cambió.** «Ver» y «Cancelar» comparten una fila con el mismo tamaño y una separación uniforme.
- **Motivo funcional.** La columna de acciones presenta ambos controles alineados en cada consulta.
- **Motivo técnico.** Una cuadrícula de dos columnas iguales dentro de la celda controla el tamaño y la separación. Los botones reutilizan los estilos azul y rojo de la aplicación. [Listado de consultas](../frontend/src/views/ConsultasList.vue)
- **Evidencia.** Verifiqué por lectura del código que ambos botones comparten la cuadrícula y conservan su acción. La comprobación visual queda pendiente.
- **Supuestos y alcance.** El ajuste se aplica a la columna de acciones del listado.

## 6. Validar las transiciones de estado de una consulta

**Estado.** Implementado y revisado estáticamente. Compilación, pruebas y comprobación en navegador pendientes.

- **Qué cambió.** `Pendiente` puede pasar a `Confirmado`, `Cancelado`, `Atendido` o `Inasistencia`. `Confirmado` admite los tres resultados finales. Una consulta final conserva su estado y repetir su cancelación devuelve HTTP 200 cuando ya está `Cancelado`.
- **Motivo funcional.** El operador puede registrar el resultado aunque falte la confirmación administrativa. Las validaciones preservan el resultado de los turnos cerrados y la pantalla explica las operaciones rechazadas.
- **Motivo técnico.** El modelo del backend concentra los destinos y límites de fecha en `ReglasEstadoConsulta`. Las cuatro rutas comparten el flujo de validación. EF usa el estado original para detectar escrituras concurrentes sin agregar una columna. El campo calculado `estadosDisponibles` alimenta Vue, que conserva los datos del afiliado y del profesional al actualizar el estado. [Reglas](../backend/Models/ReglasEstadoConsulta.cs), [controlador](../backend/Controllers/ConsultasController.cs), [contexto](../backend/Data/AppDbContext.cs), [detalle](../frontend/src/views/ConsultaDetalle.vue), [listado](../frontend/src/views/ConsultasList.vue)
- **Evidencia.** Se revisaron rutas, respuestas y consumo en Vue, y se actualizaron las pruebas de integración con los límites de fecha, el reintento de cancelación, los estados finales y los destinos devueltos. [Pruebas](../tests/ConsultasPlan.Tests/TransicionesConsultaTests.cs)
- **Supuestos y alcance.** El reloj local del backend sigue definiendo la hora y el año. Vue habilita acciones según el estado, mientras la API comprueba el horario al recibirlas. Se conserva la ruta de cancelación existente por compatibilidad. El cupo de nutrición queda pendiente.

## 7. Servir el ícono de la pestaña

**Estado.** Implementado.

- **Qué cambió.** Se agregó un favicon con un calendario azul, declarado en la página principal.
- **Motivo funcional.** La pestaña identifica la aplicación de consultas y el navegador puede obtener su ícono.
- **Motivo técnico.** Vite sirve el archivo desde `public`. El enlace del HTML usa la ruta base configurada para que el navegador solicite el recurso publicado. [Página principal](../frontend/index.html), [favicon](../frontend/public/favicon.ico)
- **Evidencia.** Se verificó el formato ICO y su referencia en el HTML. La solicitud a `localhost:5173` agotó el tiempo de espera desde esta sesión, por lo que queda pendiente confirmar la respuesta HTTP.
- **Supuestos y alcance.** El ícono se usa en todas las vistas, que comparten la misma página principal.

## 8. Registrar un motivo al cancelar una consulta

**Estado.** Implementado. Compilación, pruebas de integración y verificación en el navegador pendientes.

- **Qué cambió.** «Cancelar» abre un modal con «Cancela Paciente», «Cancela Médico» y «Otros» desde el listado y el detalle. Elegir `Cancelado` en el selector abre el mismo modal. Tras confirmar, el detalle muestra el motivo guardado.
- **Motivo funcional.** El operador puede registrar quién originó la cancelación. El motivo original de la consulta se conserva y volver desde el modal deja el turno tal como estaba.
- **Motivo técnico.** `POST /consultas/{id}/cancelacion` reemplaza la ruta anterior de lectura y recibe el motivo en el cuerpo. La API valida la opción y guarda el estado y el motivo juntos, también desde el cambio genérico. Al iniciar, el backend agrega una columna nullable en SQLite si la base ya existía. [Modal](../frontend/src/components/CancelarConsultaModal.vue), [controlador](../backend/Controllers/ConsultasController.cs), [actualización de esquema](../backend/Data/EsquemaConsultas.cs)
- **Evidencia.** Se ejecutó el SQL de actualización dos veces sobre una copia en memoria de la base existente. Conservó las 21 consultas y el archivo original quedó intacto. Se agregaron pruebas de integración para las tres opciones, la validación, los reintentos y el cambio genérico. [Pruebas de motivos](../tests/ConsultasPlan.Tests/MotivosCancelacionTests.cs), [prueba de esquema](../tests/ConsultasPlan.Tests/EsquemaConsultasTests.cs)
- **Supuestos y alcance.** «Otros» es una opción del catálogo. Un reintento conserva el motivo original y las consultas ya canceladas antes del cambio quedan con «Sin motivo registrado». Se mantienen las reglas de estado y las 24 horas de anticipación.

## 9. Seleccionar turnos en bloques de 30 minutos

**Estado.** Implementado y revisado estáticamente. Compilación, pruebas de integración y comprobación en navegador pendientes.

- **Qué cambió.** Nueva consulta ofrece una agenda semanal después de elegir profesional. Muestra días de lunes a viernes desde la fecha actual y bloques de 30 minutos entre las 09:00 y las 18:00. Los bloques ocupados o que ya pasaron quedan grises y deshabilitados.
- **Motivo funcional.** El operador puede ver qué horarios están libres antes de confirmar. Si el bloque se ocupa o vence mientras carga el turno, el formulario muestra el motivo y refresca la agenda sin perder los demás datos.
- **Motivo técnico.** Vue consulta `GET /consultas/disponibilidad` y usa las fechas ofrecidas por el servidor. `POST /consultas` aplica la misma jornada y verifica la ocupación en una transacción SQLite antes de guardar. El intervalo incluye su inicio y excluye el final para asignar consultas existentes fuera de grilla a un solo bloque. [Agenda en Vue](../frontend/src/components/AgendaConsulta.vue), [reglas de agenda](../backend/Models/AgendaConsultas.cs), [controlador](../backend/Controllers/ConsultasController.cs)
- **Evidencia.** Se agregaron casos con reloj fijo para la ventana semanal, el corte del día, las consultas canceladas, la ocupación por profesional y los rechazos de altas fuera de grilla. [Pruebas de agenda](../tests/ConsultasPlan.Tests/AgendaConsultasTests.cs)
- **Supuestos y alcance.** Las 18:00 son el cierre y el último bloque es 17:30–18:00. La fecha y la hora siguen el reloj local del servidor. Los días hábiles se definen como lunes a viernes. Las dos modalidades comparten la agenda del profesional y el histórico se conserva.

## 10. Buscar, ordenar y reorganizar el listado de consultas

**Estado.** Implementado. La lógica se verificó de forma aislada en Node.js. La comprobación visual en navegador queda pendiente.

- **Qué cambió.** El listado usa una tabla en pantallas amplias y fichas en pantallas chicas. Permite buscar por afiliado y profesional, combinar filtros por número, especialidad, rango de fechas, modalidad, estado y motivo, ordenar en ambas direcciones y mover las columnas con flechas o arrastrándolas desde el panel de orden.
- **Motivo funcional.** El operador puede localizar un turno y priorizar las columnas que necesita. Puede alternar entre turnos más nuevos y más viejos, conservar el contexto al cancelar y reintentar una carga que falló.
- **Motivo técnico.** Vue deriva las filas visibles de la lista que ya devuelve la API y comparte la definición de columnas entre los controles y las celdas. Así los filtros reaccionan a una cancelación sin repetir la consulta. La tabla y las fichas usan la misma estructura y conservan las acciones del listado. [Componente](../frontend/src/components/ConsultasTabla.vue), [filtros y ordenamiento](../frontend/src/consultasListado.js), [vista](../frontend/src/views/ConsultasList.vue)
- **Evidencia.** Con datos de ejemplo se verificaron la combinación de filtros, la búsqueda sin tildes, los límites de fecha inclusivos, ambos sentidos del orden, el manejo de datos ausentes, la reubicación de columnas y la actualización de los resultados tras cambiar un estado. La comprobación no requirió compilar la aplicación.
- **Supuestos y alcance.** El orden inicial muestra primero las fechas de turno más nuevas. Los filtros operan sobre las consultas cargadas en memoria y los ajustes se mantienen mientras la vista está abierta.

## 11. Ajustar el ancho del listado a la pantalla

**Estado.** Implementado. El CSS se verificó en Edge con datos de ejemplo y la comprobación dentro de la aplicación queda pendiente.

- **Qué cambió.** El listado aprovecha más ancho en escritorio. «Modalidad», los estados y las horas se mantienen enteros en una línea. El formato de hora es de 24 horas y las filas pasan a fichas cuando el listado se estrecha.
- **Motivo funcional.** El operador puede leer valores como «Presencial» y «Cancelado» completos en pantallas 16:9 y 4:3, incluso después de mover las columnas.
- **Motivo técnico.** Los estilos reservan espacio por identificador de columna. La vista compacta y las fichas se activan según el ancho real del contenedor. [Componente del listado](../frontend/src/components/ConsultasTabla.vue), [ancho de la vista](../frontend/src/App.vue), [formato de hora](../frontend/src/consultasListado.js)
- **Evidencia.** Medí los estilos con un listado de ejemplo en Edge a 1920×1080, 1280×720, 1148×864, 1024×768, 960×720, 800×600 y 390×844. En esas muestras las etiquetas y los valores revisados quedaron en una sola línea, sin desplazamiento horizontal. También verifiqué la hora de 24 horas de forma aislada en Node.js. No se compiló la aplicación.
- **Supuestos y alcance.** El cambio de formato depende del ancho útil, que puede variar por el zoom, los márgenes y la barra de desplazamiento.

## 12. Elegir la especialidad antes del profesional

**Estado.** Implementado y verificado de forma aislada con datos de ejemplo. La comprobación en navegador queda pendiente.

- **Qué cambió.** Nueva consulta habilita «Especialidad» después del afiliado y luego muestra los profesionales de la especialidad elegida. Cambiar un paso limpia sus selecciones dependientes y la agenda vuelve a cargar cuando se elige otro profesional.
- **Motivo funcional.** El operador puede buscar por especialidad antes de elegir a quién asignar el turno. El formulario evita conservar horarios que correspondían a otro profesional.
- **Motivo técnico.** Vue obtiene las especialidades mediante el catálogo de profesionales y filtra localmente. La especialidad funciona como criterio de selección y la API sigue recibiendo el ID del profesional. [Formulario de alta](../frontend/src/views/ConsultaNueva.vue)
- **Evidencia.** Con datos de ejemplo se verificaron las especialidades sin duplicados, el filtrado, el bloqueo del alta para un profesional de otra especialidad, la limpieza de los pasos dependientes y los datos enviados al guardar. No se compiló la aplicación.
- **Supuestos y alcance.** Se muestran las especialidades que tienen profesionales en el catálogo actual.

## 13. Evitar turnos simultáneos y aplicar el cupo mensual de Nutrición

**Estado.** Implementado. La lógica de Vue se verificó de forma aislada. Compilación, pruebas de integración y comprobación en navegador pendientes.

- **Qué cambió.** La agenda grisa los bloques en los que el afiliado ya tiene un turno vigente, aunque sea con otro profesional. Si se intenta agendar otro turno presencial de Nutrición dentro del mismo mes, el formulario muestra el rechazo de la API.
- **Motivo funcional.** Evita asignar dos turnos simultáneos a la misma persona y aplica el máximo de un turno presencial de Nutrición por mes calendario. Una cancelación libera tanto el bloque como el cupo que ocupaba.
- **Motivo técnico.** La API cruza la agenda del profesional y del afiliado en una sola consulta. Al confirmar, la misma transacción comprueba el bloque y el historial mensual antes de guardar. Vue recibe el motivo de indisponibilidad y conserva los datos del alta al mostrar el error. [Controlador](../backend/Controllers/ConsultasController.cs), [agenda](../frontend/src/components/AgendaConsulta.vue), [formulario](../frontend/src/views/ConsultaNueva.vue)
- **Evidencia.** Se verificaron de forma aislada la selección de un bloque libre, el bloqueo de un turno del afiliado, la recarga al cambiar de afiliado y los mensajes de rechazo. Las pruebas de integración preparadas cubren profesionales distintos, cancelaciones, estados, modalidad, especialidad y límites de mes y año calendario. [Pruebas de agenda](../tests/ConsultasPlan.Tests/AgendaConsultasTests.cs), [pruebas de cupo mensual](../tests/ConsultasPlan.Tests/CupoMensualTests.cs)
- **Supuestos y alcance.** El cupo se calcula por fecha del turno, atraviesa todas las sedes y profesionales de la especialidad `Nutrición` del catálogo y cuenta todos los estados salvo `Cancelado`. El límite anual queda pendiente.

## 14. Bloquear el alta si la API no confirmó la agenda del afiliado

**Estado.** Implementado. Se verificó el comportamiento de Vue de forma aislada. Compilar y verificar el backend en ejecución sigue pendiente.

- **Qué cambió.** La API incluye el identificador del afiliado que se usó al calcular la disponibilidad. Vue habilita los horarios únicamente cuando la respuesta confirma el afiliado elegido.
- **Motivo funcional.** Un backend anterior podía mostrar un bloque libre al revisar solo la agenda del profesional. El formulario ahora muestra un error y evita seguir con esa disponibilidad incompleta.
- **Motivo técnico.** El identificador de la respuesta comprueba que la API reconoce el filtro. Si falta o difiere de la selección, Vue descarta la respuesta y limpia el horario. [Agenda](../frontend/src/components/AgendaConsulta.vue), [endpoint](../backend/Controllers/ConsultasController.cs), [prueba de integración](../tests/ConsultasPlan.Tests/AgendaConsultasTests.cs)
- **Evidencia.** Una lectura de SQLite confirmó que los turnos #24 y #25 coinciden en afiliado, fecha y hora. La DLL compilada local era anterior y solo contenía la validación de ocupación por profesional. En Node.js se verificó que la agenda bloquee una respuesta sin afiliado o con un afiliado distinto y acepte la respuesta correcta.
- **Supuestos y alcance.** La comprobación fue de solo lectura y no modificó los turnos existentes. La versión compilada no se actualizó durante esta intervención.

## 15. Orden inicial por número de consulta

- **Qué cambió.** Al abrir el listado, la columna «N.º» se ordena de menor a mayor.
- **Motivo funcional.** El operador ve las consultas en el orden de su numeración al entrar.
- **Motivo técnico.** El componente inicializa el orden con `id` ascendente y reutiliza el comparador numérico. [Listado de consultas](../frontend/src/components/ConsultasTabla.vue)
- **Evidencia.** Una comprobación aislada en Node.js verificó que los números `10`, `2` y `1` se muestran como `1`, `2`, `10`. La verificación visual queda pendiente.
- **Supuestos y alcance.** «N.º» corresponde al identificador de la consulta. El operador puede elegir otro orden después de abrir el listado.

## 16. Registrar recordatorios y avisos de cancelación simulados

**Estado.** Implementado. Se verificaron el SQL en una copia en memoria y la lógica de la página en Node.js. Compilación, pruebas de integración y comprobación en navegador pendientes.

- **Qué cambió.** El backend registra un recordatorio el día anterior al turno con especialidad, motivo, profesional, horario y vínculo de cancelación. Si cancela el afiliado, genera una confirmación. Si cancela el médico, genera un aviso que identifica quién canceló. La [bandeja simulada](http://localhost:5000/notificaciones-mock) está disponible en desarrollo desde el equipo local.
- **Motivo funcional.** El afiliado puede revisar los datos del turno, elegir un motivo y confirmar su cancelación desde el enlace. La bandeja permite revisar los mensajes sin entregar correos a personas reales.
- **Motivo técnico.** Un proceso en segundo plano consulta los turnos del día siguiente. Una restricción única en SQLite evita repetir un tipo de aviso para la misma consulta. La confirmación de cancelación se guarda en la misma transacción que el estado. El vínculo usa ASP.NET Core Data Protection para autorizar un turno y un afiliado concretos. [Registro simulado](../backend/Services/CorreoMockService.cs), [vínculos](../backend/Services/EnlacesCancelacion.cs), [página de cancelación](../frontend/src/views/CancelarTurnoPublico.vue)
- **Evidencia.** Se comprobó que la actualización de SQLite puede repetirse y conserva el historial, y que un intento de guardar dos avisos del mismo tipo para el mismo turno se rechaza. En Vue se verificaron el motivo obligatorio, la confirmación y el mensaje de plazo vencido. Se prepararon pruebas de integración para los tres avisos y el enlace. [Pruebas](../tests/ConsultasPlan.Tests/CorreoMockTests.cs)
- **Supuestos y alcance.** El backend debe ejecutarse durante el día anterior para registrar el recordatorio. Solo se recuerdan turnos pendientes o confirmados con correo registrado. Los enlaces conservan el plazo de 24 horas. Desde el enlace el afiliado puede elegir «Cancela Paciente» u «Otros». «Otros» desde la pantalla interna no genera aviso porque el motivo no identifica quién canceló. La bandeja muestra los últimos 100 mensajes.

## 17. Entregar notificaciones por SMTP con modo testing

**Estado.** Implementado. Se verificaron la configuración local y la actualización de SQLite de forma aislada. Compilación, pruebas de integración y entrega real pendientes.

- **Qué cambió.** `testing` dirige los tres avisos a la casilla de pruebas definida en `backend/.env`. `produccion` utiliza el correo registrado del afiliado. La bandeja local muestra el estado y el destino efectivo de las entregas.
- **Motivo funcional.** Permite recibir los avisos de prueba en una sola casilla y cambiar a entrega real sin mezclar los destinatarios de los dos modos.
- **Motivo técnico.** Se conserva SQLite como cola. Cada aviso se reclama antes de contactar a SMTP y se procesa únicamente en su modo. Se pueden reintentar fallas de conexión previas a transmitir el correo. Los avisos históricos quedan como simulados y las credenciales se cargan desde un archivo excluido de Git. [Configuración](../backend/Services/CorreoSalidaOpciones.cs), [cola](../backend/Services/EntregaCorreosService.cs), [transporte SMTP](../backend/Services/TransporteCorreoSmtp.cs), [instrucciones](../README.md#notificaciones-por-correo)
- **Evidencia.** Se comprobaron los valores del `.env` sin exponer credenciales, la actualización repetible de una bandeja anterior y la separación de las colas en SQLite. Se prepararon pruebas para ambos modos y para errores de entrega con un transporte falso. [Pruebas](../tests/ConsultasPlan.Tests/EntregaCorreosTests.cs)
- **Supuestos y alcance.** La conexión queda pendiente de los datos de un proveedor SMTP. Si el proceso se interrumpe durante una entrega, el aviso queda en `Enviando` para evitar un reenvío automático de resultado incierto.

## 18. Permitir cancelaciones tardías y aplicar advertencias al afiliado

**Estado.** Implementado. Se verificaron la migración y la lógica de Vue de forma aislada. Compilación, pruebas de integración y comprobación en navegador pendientes.

- **Qué cambió.** Un turno pendiente o confirmado se puede cancelar antes de su hora de inicio. Cancelar con menos de 24 horas por parte del afiliado suma una advertencia. La tercera impide nuevas reservas por un mes calendario. El listado de afiliados muestra el contador y el vencimiento si hay un bloqueo temporal.
- **Motivo funcional.** Permite liberar un horario incluso el mismo día. El afiliado recibe información sobre la advertencia antes de confirmar desde el enlace y, si se aplica un bloqueo, ve cuándo podrá volver a reservar.
- **Motivo técnico.** La API guarda la cancelación, la advertencia y el aviso en una transacción. Las reservas leen el bloqueo dentro de su propia transacción para evitar altas simultáneas con la tercera advertencia. Las nuevas columnas mantienen los bloqueos manuales por separado. El correo y la página pública reflejan la nueva regla. [Regla de bloqueos](../backend/Models/ReglasBloqueoAfiliado.cs), [controlador de consultas](../backend/Controllers/ConsultasController.cs), [migración](../backend/Data/EsquemaConsultas.cs), [página del afiliado](../frontend/src/views/CancelarTurnoPublico.vue)
- **Evidencia.** Sobre una copia en memoria de SQLite se comprobó que la actualización puede repetirse y conserva los turnos y bloqueos existentes. En Node.js se verificó el flujo de confirmación y la presentación del vencimiento. Se prepararon pruebas de integración para las 24 horas exactas, los cambios de estado, el reintento, el umbral de tres y el desbloqueo. [Pruebas de advertencias](../tests/ConsultasPlan.Tests/AdvertenciasCancelacionTests.cs)
- **Supuestos y alcance.** «Cancela Paciente» y cualquier motivo válido desde el enlace se atribuyen al afiliado. Las cancelaciones médicas y «Otros» desde el sistema interno no suman. Las cancelaciones adicionales durante el bloqueo agregan advertencias sin extender el vencimiento. Al vencer el mes comienza un ciclo nuevo y los bloqueos manuales conservan su vigencia.

## 19. Personalizar el correo de cancelación según quién canceló y cuándo

**Estado.** Implementado y revisado estáticamente. Compilación y ejecución de pruebas pendientes.

- **Qué cambió.** Cada cancelación confirmada genera un aviso con el profesional y la fecha y hora del turno. Si se registró una advertencia, el mismo correo explica que múltiples cancelaciones con menos de 24 horas pueden limitar las nuevas reservas. Si canceló el médico, el correo incluye un pedido de disculpas.
- **Motivo funcional.** El afiliado puede identificar el turno cancelado y entender si la operación le generó una advertencia o fue una decisión del profesional.
- **Motivo técnico.** La plantilla recibe el resultado de la operación que registró la advertencia. El aviso sigue guardándose en la transacción de cancelación y el proceso de entrega reutiliza la configuración existente. [Plantillas de correo](../backend/Services/CorreoMockService.cs), [cancelación](../backend/Controllers/ConsultasController.cs)
- **Evidencia.** Se revisó la conexión entre la advertencia y la plantilla. Se ajustaron los casos de integración para la confirmación, las disculpas, la advertencia, las 24 horas exactas y el reintento sin duplicados. [Pruebas de correo](../tests/ConsultasPlan.Tests/CorreoMockTests.cs), [pruebas de advertencias](../tests/ConsultasPlan.Tests/AdvertenciasCancelacionTests.cs)
- **Supuestos y alcance.** Con 24 horas o más se envía la confirmación sin texto de advertencia. «Otros» desde el sistema también recibe una confirmación general, sin atribuir la cancelación ni sumar una advertencia.

## 20. Limitar Nutrición presencial a seis turnos en el año solicitado

**Estado.** Implementado. Se verificó el filtro equivalente en SQLite aislado. Compilación y pruebas de integración pendientes.

- **Qué cambió.** El alta rechaza otro turno presencial de Nutrición cuando el afiliado tiene seis consultas que cuentan en el año calendario del turno solicitado. El mensaje indica ese año.
- **Motivo funcional.** Aplica el límite anual del challenge y permite solicitar un turno en el siguiente año aunque el anterior esté completo. Una cancelación devuelve un lugar a su año y mes.
- **Motivo técnico.** La API reutiliza los filtros del cupo mensual para contar las consultas del año seleccionado. Ambas validaciones se ejecutan dentro de la transacción de alta. [Reglas de alta](../backend/Controllers/ConsultasController.cs)
- **Evidencia.** Se comprobó el filtro equivalente con datos de ejemplo en SQLite. Se agregaron casos de integración para la sexta y séptima reserva, el cambio de año, las cancelaciones y las exclusiones. [Pruebas del límite anual](../tests/ConsultasPlan.Tests/CupoAnualTests.cs)
- **Supuestos y alcance.** Cuentan los turnos de todos los profesionales de Nutrición en estado distinto de `Cancelado`. Cuando se alcanzan los dos topes, la API devuelve primero el mensaje mensual.

## 21. Saltar a un mes y año desde la agenda de turnos

**Estado.** Implementado. La navegación se verificó con respuestas simuladas en Node.js. La comprobación dentro de la aplicación queda pendiente.

- **Qué cambió.** La agenda muestra el mes y año del día activo. Los selectores permiten abrir directamente un mes futuro y las flechas conservan la navegación semanal.
- **Motivo funcional.** Permite buscar turnos lejanos sin recorrer todas las semanas intermedias.
- **Motivo técnico.** Vue calcula el primer día hábil del período a partir de la fecha informada por la API y consulta esa semana por el endpoint existente. Al cambiar de día, los selectores se sincronizan con el período que se está viendo. [Agenda de consultas](../frontend/src/components/AgendaConsulta.vue)
- **Evidencia.** En Node.js se verificaron el salto a la primera fecha hábil, el cruce de mes, la exclusión de meses anteriores y el indicador de período.
- **Supuestos y alcance.** Si el mes es el actual, se abre desde el primer día hábil que queda. Los horarios siguen sujetos a la disponibilidad y a los cupos al confirmar.

## 22. Mostrar el cupo mensual de Nutrición en la agenda

**Estado.** Implementado. Se verificó la selección de horarios con respuestas simuladas. Compilación y pruebas de integración pendientes.

- **Qué cambió.** Para Nutrición presencial, la agenda muestra el motivo y deshabilita los horarios si el afiliado ya tiene un turno sin cancelar en ese mes.
- **Motivo funcional.** El afiliado conoce el límite antes de elegir un horario. Un turno cancelado libera el cupo, aunque se haya agendado con otro profesional.
- **Motivo técnico.** La agenda recibe la modalidad elegida y aplica el mismo filtro mensual que el alta. Cada día consulta el cupo de su mes. El alta vuelve a validar el cupo y Vue recarga la disponibilidad si cambió en otra sesión. [Agenda en Vue](../frontend/src/components/AgendaConsulta.vue), [API de consultas](../backend/Controllers/ConsultasController.cs)
- **Evidencia.** Se comprobó en Node.js que los bloques quedan deshabilitados con el aviso de cupo y que cambiar a modalidad virtual carga la disponibilidad correspondiente. Se agregó un caso de integración para una semana entre dos meses y la liberación por cancelación. [Prueba de agenda](../tests/ConsultasPlan.Tests/AgendaConsultasTests.cs)
- **Supuestos y alcance.** La agenda anticipa el límite mensual y las reservas siguen sujetas al límite anual al confirmar.

## 23. Buscar afiliados, especialidades y profesionales al agendar

**Estado.** Implementado. Se verificó la lógica en Node.js con datos de ejemplo. La comprobación en navegador queda pendiente.

- **Qué cambió.** Los tres selectores de Nueva consulta permiten escribir para reducir la lista y elegir un resultado con el mouse o el teclado. En afiliados también se puede buscar por DNI.
- **Motivo funcional.** Encontrar una opción no requiere recorrer un catálogo largo. La selección de especialidad sigue acotando los profesionales disponibles.
- **Motivo técnico.** Un componente compartido normaliza las tildes y muestra hasta 50 coincidencias mientras busca en todo el catálogo cargado. Separa el texto del identificador seleccionado para impedir que un nombre sin confirmar se envíe al backend. [Selector buscable](../frontend/src/components/SelectorBuscable.vue), [formulario](../frontend/src/views/ConsultaNueva.vue)
- **Evidencia.** Se comprobó la búsqueda sin tildes, la selección por teclado, el filtro por DNI, el límite de resultados visibles y la limpieza del profesional y el horario al cambiar la especialidad.
- **Supuestos y alcance.** La búsqueda filtra los catálogos que el formulario ya carga. La API y el flujo de disponibilidad conservan el contrato existente.

## 24. Compactar los selectores con búsqueda

- **Qué cambió.** Los campos de búsqueda tienen la misma altura de referencia que el selector de mes y el menú muestra hasta seis filas completas antes de desplazarse.
- **Motivo funcional.** El desplegable ocupa menos espacio y tapa menos campos del formulario durante la búsqueda.
- **Motivo técnico.** Se ajustaron la altura, el espaciado y el límite visible en el componente que comparten afiliado, especialidad y profesional. [Selector buscable](../frontend/src/components/SelectorBuscable.vue)
- **Evidencia.** Edge confirmó, con datos de ejemplo, un campo de 34 px, filas de 28 px y una lista desplazable de 168 px. No se compiló la aplicación.
- **Supuestos y alcance.** El cambio es visual y aplica a los tres campos con búsqueda.

## 25. Configurar el horario de almuerzo por profesional

**Estado.** Implementado. Se verificaron la interfaz con una API simulada y el cambio de esquema sobre una copia en memoria. Quedan pendientes la compilación y las pruebas de integración.

- **Qué cambió.** El menú incluye la sección Profesionales. Cada ficha permite guardar, cambiar o quitar el horario de almuerzo. Si el profesional elige las 12:00, la agenda deshabilita los bloques de 12:00 y 12:30 y los identifica como Almuerzo.
- **Motivo funcional.** El profesional puede reservar una hora para almorzar y los afiliados ven qué horarios pueden elegir. Los turnos ya agendados se mantienen.
- **Motivo técnico.** SQLite guarda un inicio opcional en el catálogo. La API publica los rangos calculados con la grilla y comparte la regla entre la disponibilidad y el alta. La validación del alta lee la configuración dentro de su transacción y devuelve un código que hace recargar la agenda cuando la disponibilidad cambió. [Profesionales en Vue](../frontend/src/views/ProfesionalesList.vue), [API de profesionales](../backend/Controllers/ProfesionalesController.cs), [reglas de agenda](../backend/Models/AgendaConsultas.cs), [API de consultas](../backend/Controllers/ConsultasController.cs).
- **Evidencia.** Node.js verificó la estructura de los componentes y la carga, el guardado y el retiro del horario con una API simulada. Se aplicó el SQL sobre una copia de la base en memoria y se verificó que el segundo arranque conserve los profesionales y los turnos. Se agregaron pruebas de integración para el bloqueo, la liberación y el rechazo de horarios fuera de la grilla. [Pruebas de agenda](../tests/ConsultasPlan.Tests/AgendaConsultasTests.cs).
- **Supuestos y alcance.** Es un horario fijo de lunes a viernes, con posibles inicios de 09:00 a 17:00. Se administra desde el menú compartido con el mismo acceso que las otras secciones internas del proyecto.
