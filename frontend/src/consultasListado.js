import { normalizarTexto } from './busquedaTexto'

// Comparte la definición de columnas para que los controles y las celdas usen los mismos campos.
export const columnasConsultas = [
  { id: 'id', etiqueta: 'N.º', leer: consulta => consulta.id },
  { id: 'afiliado', etiqueta: 'Afiliado', leer: consulta => consulta.afiliado?.nombreCompleto },
  { id: 'profesional', etiqueta: 'Profesional', leer: consulta => consulta.profesional?.nombreCompleto },
  { id: 'especialidad', etiqueta: 'Especialidad', leer: consulta => consulta.profesional?.especialidad },
  { id: 'fechaHora', etiqueta: 'Fecha y hora', leer: consulta => consulta.fechaHora },
  { id: 'modalidad', etiqueta: 'Modalidad', leer: consulta => consulta.modalidad },
  { id: 'estado', etiqueta: 'Estado', leer: consulta => consulta.estado },
  { id: 'motivo', etiqueta: 'Motivo', leer: consulta => consulta.motivo },
  { id: 'acciones', etiqueta: 'Acciones' }
]

const comparador = new Intl.Collator('es-AR', { numeric: true, sensitivity: 'base' })
// La hora de 24 horas evita que el sufijo de a. m. o p. m. quede en otra línea.
const formatoFecha = new Intl.DateTimeFormat('es-AR', { dateStyle: 'short', timeStyle: 'short', hourCycle: 'h23' })
const formatoDia = new Intl.DateTimeFormat('en-CA', { year: 'numeric', month: '2-digit', day: '2-digit' })

// Las fechas del filtro usan el mismo día local que la fecha mostrada, incluso si la API envía un offset.
function fechaCalendario(valor) {
  const fecha = new Date(valor)
  if (!valor || Number.isNaN(fecha.getTime())) return ''
  const partes = Object.fromEntries(formatoDia.formatToParts(fecha).map(({ type, value }) => [type, value]))
  return `${partes.year}-${partes.month}-${partes.day}`
}

export function mostrarFechaConsulta(valor) {
  const fecha = new Date(valor)
  return valor && !Number.isNaN(fecha.getTime()) ? formatoFecha.format(fecha) : '—'
}

export function filtrosConsultasVacios() {
  return { id: '', afiliado: '', profesional: '', especialidad: '', desde: '', hasta: '', modalidad: '', estado: '', motivo: '' }
}

// Las palabras de una búsqueda pueden escribirse en cualquier orden y sin tildes.
function coincideTexto(valor, criterio) {
  const consulta = normalizarTexto(criterio).trim()
  if (!consulta) return true
  const contenido = normalizarTexto(valor)
  return consulta.split(/\s+/).every(palabra => contenido.includes(palabra))
}

function coincideFecha(fechaHora, { desde, hasta }) {
  if (!desde && !hasta) return true
  const dia = fechaCalendario(fechaHora)
  return Boolean(dia) && (!desde || dia >= desde) && (!hasta || dia <= hasta)
}

// Los filtros se pueden combinar. La lista del servidor queda intacta para restablecerlos y actualizar una fila.
export function filtrarConsultas(consultas, filtros) {
  return consultas.filter(consulta =>
    (filtros.id === '' || consulta.id === Number(filtros.id)) &&
    coincideTexto(consulta.afiliado?.nombreCompleto, filtros.afiliado) &&
    coincideTexto(consulta.profesional?.nombreCompleto, filtros.profesional) &&
    (!filtros.especialidad || consulta.profesional?.especialidad === filtros.especialidad) &&
    coincideFecha(consulta.fechaHora, filtros) &&
    (!filtros.modalidad || consulta.modalidad === filtros.modalidad) &&
    (!filtros.estado || consulta.estado === filtros.estado) &&
    coincideTexto(consulta.motivo, filtros.motivo)
  )
}

// Las fechas se ordenan por instante y los nombres con reglas locales. Los datos ausentes quedan al final.
export function ordenarConsultas(consultas, columna, direccion) {
  const factor = direccion === 'asc' ? 1 : -1
  const leer = columna.id === 'fechaHora' ? consulta => Date.parse(columna.leer(consulta)) : columna.leer
  return [...consultas].sort((primera, segunda) => {
    const a = leer(primera)
    const b = leer(segunda)
    const faltaA = a == null || a === '' || Number.isNaN(a)
    const faltaB = b == null || b === '' || Number.isNaN(b)
    if (faltaA !== faltaB) return faltaA ? 1 : -1
    if (faltaA) return primera.id - segunda.id
    const diferencia = typeof a === 'number' && typeof b === 'number' ? a - b : comparador.compare(a, b)
    return diferencia * factor || primera.id - segunda.id
  })
}

// Conserva la opción activa aunque el último turno con ese valor cambie de estado durante la operación.
export function opcionesDeConsulta(consultas, columna, seleccion) {
  const valores = new Set(consultas.map(columna.leer).filter(Boolean))
  if (seleccion) valores.add(seleccion)
  return [...valores].sort(comparador.compare)
}

