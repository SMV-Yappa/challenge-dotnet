<template>
  <div>
    <router-link to="/consultas" style="font-size:14px; color:#1a73e8">← Volver a consultas</router-link>
    <div v-if="consulta" class="card" style="margin-top: 20px; max-width: 560px">
      <h2>Consulta #{{ consulta.id }}</h2>
      <div class="detail-row"><span class="label">Afiliado</span><span>{{ consulta.afiliado?.nombreCompleto }}</span></div>
      <div class="detail-row"><span class="label">DNI</span><span>{{ consulta.afiliado?.dni }}</span></div>
      <div class="detail-row"><span class="label">Profesional</span><span>{{ consulta.profesional?.nombreCompleto }}</span></div>
      <div class="detail-row"><span class="label">Especialidad</span><span>{{ consulta.profesional?.especialidad }}</span></div>
      <div class="detail-row"><span class="label">Fecha y hora</span><span>{{ formatFecha(consulta.fechaHora) }}</span></div>
      <div class="detail-row"><span class="label">Modalidad</span><span>{{ consulta.modalidad }}</span></div>
      <div class="detail-row"><span class="label">Estado</span><span>{{ consulta.estado }}</span></div>
      <div class="detail-row"><span class="label">Motivo</span><span>{{ consulta.motivo }}</span></div>
      <!-- Muestra el motivo de cancelación por separado para conservar el motivo original del turno. -->
      <div v-if="consulta.estado === 'Cancelado'" class="detail-row">
        <span class="label">Motivo de cancelación</span><span>{{ etiquetaCancelacion }}</span>
      </div>

      <!-- La API indica los destinos por estado para ofrecer solo transiciones válidas en el detalle. -->
      <div v-if="estadosDisponibles.length" style="margin-top: 24px">
        <div class="form-group">
          <label>Cambiar estado</label>
          <select v-model="nuevoEstado" :disabled="guardandoEstado">
            <option disabled value="">Seleccioná un estado</option>
            <option v-for="estado in estadosDisponibles" :key="estado" :value="estado">{{ estado }}</option>
          </select>
        </div>
        <button :disabled="!nuevoEstado || guardandoEstado" @click="cambiarEstado" style="margin-bottom: 16px">Actualizar estado</button>
      </div>

      <div style="display: flex; gap: 10px">
        <button :disabled="guardandoEstado || !estadosDisponibles.includes('Atendido')" @click="registrarAtencion">Registrar atención</button>
        <button class="btn-danger" :disabled="guardandoEstado || !estadosDisponibles.includes('Cancelado')" @click="abrirCancelacion">Cancelar consulta</button>
        <button :disabled="guardandoEstado || !estadosDisponibles.includes('Inasistencia')" @click="marcarInasistencia">Marcar inasistencia</button>
      </div>
      <p v-if="errorEstado" role="alert">{{ errorEstado }}</p>
      <!-- El botón y el selector comparten el mismo formulario para exigir el motivo en ambos casos. -->
      <CancelarConsultaModal v-if="mostrarCancelacion" :consulta-id="consulta.id"
        @cerrar="mostrarCancelacion = false" @cancelada="registrarCancelacion" />
    </div>
    <p v-else>Cargando...</p>
  </div>
</template>

<script>
import { consultasApi } from '../services/api'
import { motivosCancelacion } from '../motivosCancelacion'
import CancelarConsultaModal from '../components/CancelarConsultaModal.vue'

export default {
  name: 'ConsultaDetalle',
  components: { CancelarConsultaModal },
  data() {
    return {
      consulta: null,
      // El selector arranca vacío y el guardado bloquea las acciones para evitar solicitudes simultáneas.
      nuevoEstado: '',
      guardandoEstado: false,
      errorEstado: '',
      mostrarCancelacion: false
    }
  },
  computed: {
    // Las acciones comparten los destinos que calculó el backend para el estado actual.
    estadosDisponibles() {
      return this.consulta?.estadosDisponibles ?? []
    },
    // Las cancelaciones anteriores al modal pueden no tener un motivo guardado.
    etiquetaCancelacion() {
      return motivosCancelacion[this.consulta?.motivoCancelacion] ?? 'Sin motivo registrado'
    }
  },
  async mounted() {
    try {
      const res = await consultasApi.getById(this.$route.params.id)
      this.consulta = res.data
    } catch {
      alert('Error al procesar la solicitud')
    }
  },
  methods: {
    formatFecha(fecha) {
      return new Date(fecha).toLocaleString('es-AR')
    },
    // Centraliza el resultado para mostrar el motivo de rechazo y conservar los datos del detalle.
    async aplicarCambio(solicitud) {
      this.guardandoEstado = true
      this.errorEstado = ''
      try {
        const { data } = await solicitud()
        this.actualizarConsulta(data)
      } catch (error) {
        this.errorEstado = error.response?.data?.mensaje ?? 'No se pudo actualizar el estado de la consulta.'
      } finally {
        this.guardandoEstado = false
      }
    },
    cambiarEstado() {
      // Elegir Cancelado en el selector también debe abrir el modal antes de modificar el turno.
      if (this.nuevoEstado === 'Cancelado') return this.abrirCancelacion()
      return this.aplicarCambio(() => consultasApi.actualizarEstado(this.consulta.id, { estado: this.nuevoEstado }))
    },
    registrarAtencion() {
      return this.aplicarCambio(() => consultasApi.registrarAtencion(this.consulta.id))
    },
    // Las dos entradas a la cancelación comparten la actualización del detalle y el motivo persistido.
    abrirCancelacion() {
      this.errorEstado = ''
      this.mostrarCancelacion = true
    },
    registrarCancelacion(data) {
      this.actualizarConsulta(data)
      this.mostrarCancelacion = false
    },
    actualizarConsulta(data) {
      this.consulta.estado = data.estado
      this.consulta.estadosDisponibles = data.estadosDisponibles
      this.consulta.motivoCancelacion = data.motivoCancelacion
      this.nuevoEstado = ''
    },
    marcarInasistencia() {
      return this.aplicarCambio(() => consultasApi.marcarInasistencia(this.consulta.id))
    }
  }
}
</script>

<style scoped>
.detail-row {
  display: flex;
  padding: 10px 0;
  border-bottom: 1px solid #f0f0f0;
  font-size: 14px;
}
.label {
  width: 130px;
  font-weight: 600;
  color: #666;
  flex-shrink: 0;
}
</style>
