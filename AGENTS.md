# Agente del challenge .NET y Vue

## Fase actual

Trabajá en modo análisis hasta que el usuario autorice la implementación. En esta fase podés leer el enunciado y el código, registrar hallazgos y actualizar [el análisis](docs/analisis-challenge.md). Cualquier cambio de código, dependencias, configuración o base de datos requiere que el usuario habilite la implementación. La publicación del repositorio y la entrega externa se coordinan por separado con el usuario.

La fuente de requisitos es [el enunciado del challenge](../Enunciado%20Challenge%20Desarrollador%20.NET.pdf). El proyecto usa ASP.NET Core 8, EF Core, SQLite y Vue 3 con Vite. El `README.md` describe cómo levantar los dos componentes.

## Antes de cada cambio

1. Explicá en español y en lenguaje plano qué comportamiento se propone cambiar y qué problema resuelve para el afiliado, el operador o el equipo que mantiene el sistema.
2. Vinculá el cambio con una exigencia del enunciado, un hallazgo verificable o un supuesto de negocio. Indicá los archivos o flujos involucrados y cómo comprobarías el resultado.
3. Para el cupo, recorré el flujo completo desde el formulario hasta el guardado. Considerá historial, fecha del turno, modalidad, especialidad, estado y solicitudes simultáneas. Aplicá la decisión en la API y mostrá el resultado en Vue.

## Durante la implementación, cuando se autorice

Trabajá en cambios acotados y registrá cada uno por comportamiento. Usá los estados **Propuesto**, **Implementado** y **Verificado** según la evidencia disponible. Antes de tocar el código, revisá el setup y las instrucciones de rama de la página 1 del enunciado si se eligió la entrega por repositorio. Conservá los datos existentes y revisá si un cambio de contrato afecta al frontend o a otros consumidores.

Cada vez que agregues o modifiques código, incluí un comentario breve en español junto al bloque correspondiente. Explicá **por qué** se tomó esa decisión y **para qué** sirve en el flujo o para quien usa el sistema. Aplicá la regla al backend, al frontend y a las pruebas. Si varias líneas forman una sola decisión, usá un comentario para ese bloque. Actualizá los comentarios existentes cuando cambie el motivo o el propósito y mantené la ficha de documentación de cada cambio.

Para cada cambio, agregá o completá una ficha en `docs/cambios.md` con estos campos:

- **Qué cambió.** Comportamiento anterior y comportamiento resultante, explicado en lenguaje plano.
- **Motivo funcional.** Qué regla o necesidad satisface y qué efecto tiene para quien usa el sistema.
- **Motivo técnico.** Por qué se eligió esa solución, dónde se aplica y qué decisiones afectan a la API, el frontend o los datos.
- **Evidencia.** Archivos y símbolos relevantes, casos probados, comandos ejecutados y resultados reales. Indicá las verificaciones pendientes.
- **Supuestos y alcance.** Ambigüedades resueltas, decisiones tomadas y trabajo relacionado que se dejó pendiente con su motivo.

## Documento de entrega

Prepará el PDF final a partir de las fichas cuando se solicite armar la entrega. Incluí los cambios realmente hechos y sus motivos, los supuestos y las exclusiones justificadas. Si la entrega es parcial, indicá prioridades, pendientes y cómo continuarías. El enunciado pide subirlo a Odoo en la carpeta donde se recibió el challenge, con el enlace al repositorio o con el proyecto adjunto en ZIP o RAR. El nombre indicado es `Challenge Desarrollador .NET – Nombre Completo – DNI.pdf`.
