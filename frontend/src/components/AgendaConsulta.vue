<template>
  <!-- Cada bloque refleja también el calendario del afiliado para evitar turnos simultáneos. -->
  <fieldset class="agenda">
    <legend>Fecha y hora</legend>
    <p v-if="!seleccionAgenda" class="ayuda">Seleccioná un afiliado y un profesional para consultar los horarios.</p>
    <template v-else>
      <!-- El salto abre la primera semana hábil del mes con la misma disponibilidad que los botones semanales. -->
      <div v-if="relojBase && fechaElegida" class="selector-periodo">
        <label>Mes
          <select v-model="mesDestino" :disabled="cargando">
            <option v-for="mes in meses" :key="mes.numero" :value="mes.numero"
              :disabled="anioDestino === anioMinimo && mes.numero < mesMinimo">{{ mes.nombre }}</option>
          </select>
        </label>
        <label class="selector-anio">Año
          <input v-model.number="anioDestino" type="number" inputmode="numeric" :min="anioMinimo" :max="anioMaximo"
            :disabled="cargando" @change="ajustarMesDestino" @keydown.enter.prevent="irAlPeriodo" />
        </label>
        <button type="button" :disabled="cargando || !puedeIrAlPeriodo" @click="irAlPeriodo">Ir al mes</button>
      </div>
      <div class="semanas">
        <button type="button" :disabled="cargando || !semanaAnterior" @click="cargar(semanaAnterior)">← Anterior</button>
        <button type="button" :disabled="cargando || !semanaSiguiente" @click="cargar(semanaSiguiente)">Siguiente →</button>
      </div>
      <p v-if="diaActivo" class="periodo-visible" role="status">{{ periodoVisible }}</p>
      <p v-if="cargando" class="ayuda" role="status">Cargando disponibilidad…</p>
      <div v-else-if="error" class="ayuda">
        <p role="alert">{{ error }}</p>
        <button type="button" @click="recargar">Reintentar</button>
      </div>
      <template v-else-if="diaActivo">
        <div class="dias" role="group" aria-label="Días de la semana">
          <button v-for="dia in dias" :key="dia.fecha" type="button" class="opcion"
            :aria-pressed="dia.fecha === fechaElegida" @click="elegirDia(dia.fecha)">
            {{ fechaCorta(dia.fecha) }}
          </button>
        </div>
        <!-- Un solo aviso explica que todos los bloques del día quedan deshabilitados por el cupo mensual. -->
        <p v-if="diaActivo.mensajeCupoMensual" class="aviso-cupo" role="status">{{ diaActivo.mensajeCupoMensual }}</p>
        <div class="horarios" role="group" :aria-label="`Horarios del ${fechaCorta(fechaElegida)}`">
          <!-- Identifica los bloques reservados para almorzar incluso si el día también está sin cupo. -->
          <button v-for="bloque in diaActivo.bloques" :key="bloque.inicio" type="button" class="opcion horario"
            :disabled="!estaDisponible(bloque)" :aria-pressed="bloque.inicio === modelValue"
            @click="elegirBloque(bloque)">
            {{ bloque.hora }}
            <small v-if="!estaDisponible(bloque) && (bloque.bloqueadoPorAlmuerzo || !diaActivo.mensajeCupoMensual)">{{ motivoNoDisponible(bloque) }}</small>
          </button>
        </div>
      </template>
    </template>
  </fieldset>
</template>

<script>
import { consultasApi } from '../services/api'

const formatoFecha = new Intl.DateTimeFormat('es-AR', { weekday: 'short', day: 'numeric', month: 'short', timeZone: 'UTC' })
// Usa fechas civiles para que el calendario mantenga el mes aunque el navegador esté en otro huso horario.
const formatoPeriodo = new Intl.DateTimeFormat('es-AR', { month: 'long', year: 'numeric', timeZone: 'UTC' })
const nombresMes = new Intl.DateTimeFormat('es-AR', { month: 'long', timeZone: 'UTC' })
const meses = Array.from({ length: 12 }, (_, indice) => ({
  numero: indice + 1,
  nombre: nombresMes.format(new Date(Date.UTC(2024, indice, 1)))
}))

function primerDiaHabilDesde(fecha) {
  const dia = new Date(`${fecha}T12:00:00Z`)
  if (dia.getUTCDay() === 6) dia.setUTCDate(dia.getUTCDate() + 2)
  else if (dia.getUTCDay() === 0) dia.setUTCDate(dia.getUTCDate() + 1)
  return dia.toISOString().slice(0, 10)
}

export default {
  props: {
    profesionalId: { type: [Number, String], required: true },
    // La agenda necesita el afiliado para consultar sus turnos aunque correspondan a otro profesional.
    afiliadoId: { type: [Number, String], required: true },
    // La modalidad distingue una reserva presencial de una virtual al consultar el cupo.
    modalidad: { type: String, required: true },
    modelValue: { type: String, required: true }
  },
  emits: ['update:modelValue'],
  data() {
    // La fecha activa y la solicitud vigente permiten descartar selecciones que quedaron desactualizadas.
    return {
      dias: [], fechaElegida: '', semanaAnterior: null, semanaSiguiente: null, semanaPedida: null,
      solicitud: null, cargando: false, error: '', relojBase: 0, inicioReloj: 0, ahora: 0, reloj: null,
      meses, anioDestino: null, mesDestino: null, anioMaximo: 9999
    }
  },
  computed: {
    // Una clave común permite refrescar una sola vez cuando cambian ambos selectores.
    seleccionAgenda() {
      return this.profesionalId && this.afiliadoId ? `${this.profesionalId}:${this.afiliadoId}` : ''
    },
    diaActivo() {
      return this.dias.find(dia => dia.fecha === this.fechaElegida)
    },
    // La primera fecha elegible la marca el reloj de la API, incluidos los fines de semana.
    primeraFechaHabil() {
      return this.relojBase ? primerDiaHabilDesde(new Date(this.ahora).toISOString().slice(0, 10)) : ''
    },
    anioMinimo() {
      return Number(this.primeraFechaHabil.slice(0, 4))
    },
    mesMinimo() {
      return Number(this.primeraFechaHabil.slice(5, 7))
    },
    periodoVisible() {
      return this.diaActivo ? formatoPeriodo.format(new Date(`${this.diaActivo.fecha}T12:00:00Z`)) : ''
    },
    puedeIrAlPeriodo() {
      return Number.isInteger(this.anioDestino) && this.anioDestino >= this.anioMinimo && this.anioDestino <= this.anioMaximo &&
        this.mesDestino >= (this.anioDestino === this.anioMinimo ? this.mesMinimo : 1) && this.mesDestino <= meses.length
    }
  },
  watch: {
    // Al cambiar la combinación se descartan los bloques que correspondían a la agenda anterior.
    seleccionAgenda: {
      immediate: true,
      handler() {
        this.fechaElegida = ''
        this.semanaAnterior = null
        this.semanaSiguiente = null
        this.cargar()
      }
    },
    // Cambiar la modalidad reevalúa el cupo y conserva la semana consultada.
    modalidad() {
      this.recargar()
    }
  },
  mounted() {
    // El reloj local de la agenda invalida los horarios de hoy aunque la pantalla permanezca abierta.
    this.reloj = setInterval(this.actualizarReloj, 1000)
  },
  beforeUnmount() {
    clearInterval(this.reloj)
    this.solicitud?.abort()
  },
  methods: {
    // El texto del bloque distingue el almuerzo y los turnos existentes sin depender solo del color.
    motivoNoDisponible(bloque) {
      if (bloque.bloqueadoPorAlmuerzo) return 'Almuerzo'
      if (bloque.ocupadoPorAfiliado) return 'Afiliado con turno'
      return bloque.ocupado ? 'Ocupado' : 'Horario pasado'
    },
    fechaCorta(fecha) {
      return formatoFecha.format(new Date(`${fecha}T12:00:00Z`))
    },
    // Ambas fechas se interpretan en la misma escala para conservar la hora civil enviada por el servidor.
    estaDisponible(bloque, ahora = this.ahora) {
      return bloque.disponible && Date.parse(`${bloque.inicio}Z`) >= ahora
    },
    actualizarReloj() {
      if (!this.relojBase) return
      const diaAnterior = new Date(this.ahora).toISOString().slice(0, 10)
      this.ahora = this.relojBase + performance.now() - this.inicioReloj
      // Al cambiar de día se vuelve a consultar para retirar las fechas vencidas del selector.
      if (!this.cargando && diaAnterior !== new Date(this.ahora).toISOString().slice(0, 10)) this.recargar()
      const seleccionado = this.diaActivo?.bloques.find(bloque => bloque.inicio === this.modelValue)
      if (seleccionado && !this.estaDisponible(seleccionado)) this.$emit('update:modelValue', '')
    },
    elegirDia(fecha) {
      this.fechaElegida = fecha
      this.sincronizarPeriodo()
      this.$emit('update:modelValue', '')
    },
    // Mantiene los selectores en el período del día activo al navegar por semanas o elegir un día.
    sincronizarPeriodo() {
      const [anio, mes] = this.fechaElegida.split('-').map(Number)
      this.anioDestino = anio
      this.mesDestino = mes
    },
    ajustarMesDestino() {
      if (this.anioDestino === this.anioMinimo && this.mesDestino < this.mesMinimo) this.mesDestino = this.mesMinimo
    },
    irAlPeriodo() {
      if (this.cargando || !this.puedeIrAlPeriodo) return
      const inicioMes = `${this.anioDestino}-${String(this.mesDestino).padStart(2, '0')}-01`
      this.fechaElegida = primerDiaHabilDesde(inicioMes < this.primeraFechaHabil ? this.primeraFechaHabil : inicioMes)
      return this.cargar(this.fechaElegida)
    },
    elegirBloque(bloque) {
      this.actualizarReloj()
      if (!this.cargando && this.estaDisponible(bloque)) this.$emit('update:modelValue', bloque.inicio)
    },
    // Cancela la carga anterior para que una respuesta lenta no muestre horarios de otra selección.
    async cargar(semana = null) {
      this.solicitud?.abort()
      this.$emit('update:modelValue', '')
      this.dias = []
      this.error = ''
      this.cargando = false
      this.semanaPedida = semana
      if (!this.seleccionAgenda) return

      const solicitud = new AbortController()
      this.solicitud = solicitud
      this.cargando = true
      try {
        const { data } = await consultasApi.disponibilidad(this.profesionalId, this.afiliadoId, semana, this.modalidad, solicitud.signal)
        if (solicitud.signal.aborted) return
        // Una API anterior puede omitir el cupo. Solo habilita horarios calculados con la selección completa.
        if (data?.afiliadoId !== Number(this.afiliadoId) || data?.modalidad !== this.modalidad) {
          this.error = 'La API de consultas no confirmó la disponibilidad para el afiliado y la modalidad. Actualizá el backend y reintentá.'
          return
        }
        this.relojBase = Date.parse(`${data.horaActual}Z`)
        this.inicioReloj = performance.now()
        this.ahora = this.relojBase
        this.dias = data.dias
        this.semanaAnterior = data.semanaAnterior
        this.semanaSiguiente = data.semanaSiguiente
        if (!this.dias.some(dia => dia.fecha === this.fechaElegida)) {
          this.fechaElegida = this.dias.find(dia => dia.bloques.some(bloque => bloque.disponible))?.fecha ?? this.dias[0]?.fecha ?? ''
        }
        if (this.fechaElegida) this.sincronizarPeriodo()
      } catch (error) {
        if (!solicitud.signal.aborted) {
          this.error = error.response?.data?.mensaje ?? 'No se pudieron cargar los horarios.'
        }
      } finally {
        if (!solicitud.signal.aborted) this.cargando = false
      }
    },
    recargar() {
      return this.cargar(this.semanaPedida)
    }
  }
}
</script>

<style scoped>
/* Las celdas activas y grises distinguen la selección y los horarios ocupados o vencidos. */
.agenda { min-width: 0; border: 0; margin-bottom: 20px; }
legend { margin-bottom: 8px; color: #555; font-size: 13px; font-weight: 600; }
.ayuda { font-size: 14px; color: #4b5563; }
.ayuda button { margin-top: 8px; }
/* Destaca el motivo en el calendario sin repetirlo en cada bloque deshabilitado. */
.aviso-cupo { margin-bottom: 10px; font-size: 14px; color: #674515; }
.selector-periodo { display: flex; flex-wrap: wrap; align-items: end; gap: 8px; margin-bottom: 12px; }
.selector-periodo label { display: grid; gap: 4px; flex: 1 1 120px; color: #555; font-size: 13px; font-weight: 600; }
.selector-periodo .selector-anio { flex: 0 1 90px; }
.selector-periodo select, .selector-periodo input { width: 100%; min-height: 34px; padding: 4px 7px; border: 1px solid #cbd5e1; border-radius: 6px; font: inherit; }
.selector-periodo select, .periodo-visible { text-transform: capitalize; }
.selector-periodo button { min-height: 34px; }
.periodo-visible { margin-bottom: 8px; font-size: 14px; font-weight: 600; }
.semanas { display: flex; justify-content: space-between; gap: 8px; margin-bottom: 12px; }
.dias, .horarios { display: grid; gap: 8px; }
.dias { grid-template-columns: repeat(auto-fit, minmax(86px, 1fr)); margin-bottom: 12px; }
.horarios { grid-template-columns: repeat(auto-fit, minmax(82px, 1fr)); }
.opcion { min-height: 38px; padding: 6px; border: 1px solid #d4e2f7; background: #eef5ff; color: #154b94; }
.opcion:hover:not(:disabled) { background: #dceaff; }
.opcion[aria-pressed='true']:not(:disabled) { background: #1a73e8; color: white; }
.opcion:disabled { border-color: #dce0e5; background: #e5e7eb; color: #4b5563; }
.horario { min-height: 46px; }
.horario small { display: block; margin-top: 2px; font-size: 10px; }
</style>
