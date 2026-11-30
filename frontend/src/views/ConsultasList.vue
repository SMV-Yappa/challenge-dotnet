<template>
  <div>
    <h2>Consultas</h2>
    <!-- La carga y el error se muestran aparte para que una falla de red no parezca una búsqueda vacía. -->
    <p v-if="cargando" role="status">Cargando consultas…</p>
    <div v-else-if="error" class="estado-listado">
      <p role="alert">{{ error }}</p>
      <button type="button" @click="cargarConsultas">Reintentar</button>
    </div>
    <ConsultasTabla v-else :consultas="consultas">
      <!-- La vista conserva las acciones para usar el mismo detalle y modal con cualquier orden de columnas. -->
      <template #acciones="{ consulta }">
        <div class="consulta-acciones">
          <button type="button" @click="$router.push(`/consultas/${consulta.id}`)">Ver</button>
          <button type="button" class="btn-danger"
            :disabled="!consulta.estadosDisponibles?.includes('Cancelado')"
            @click="consultaACancelar = consulta">Cancelar</button>
        </div>
      </template>
    </ConsultasTabla>
    <!-- La selección se pide antes de enviar la cancelación de la fila activa. -->
    <CancelarConsultaModal v-if="consultaACancelar" :consulta-id="consultaACancelar.id"
      @cerrar="consultaACancelar = null" @cancelada="registrarCancelacion" />
  </div>
</template>

<script>
import { consultasApi } from '../services/api'
import CancelarConsultaModal from '../components/CancelarConsultaModal.vue'
import ConsultasTabla from '../components/ConsultasTabla.vue'

export default {
  name: 'ConsultasList',
  components: { CancelarConsultaModal, ConsultasTabla },
  data() {
    return {
      consultas: [],
      cargando: true,
      error: '',
      // Conserva la fila que abrió el modal para actualizarla al confirmar.
      consultaACancelar: null
    }
  },
  mounted() {
    this.cargarConsultas()
  },
  methods: {
    // Centraliza la carga inicial y el reintento, dejando el filtrado al componente del listado.
    async cargarConsultas() {
      this.cargando = true
      this.error = ''
      try {
        const { data } = await consultasApi.getAll()
        this.consultas = data
      } catch {
        this.error = 'No se pudieron cargar las consultas.'
      } finally {
        this.cargando = false
      }
    },
    // Actualiza la fila con el resultado confirmado sin reemplazar los datos vinculados.
    registrarCancelacion(data) {
      this.consultaACancelar.estado = data.estado
      this.consultaACancelar.estadosDisponibles = data.estadosDisponibles
      this.consultaACancelar.motivoCancelacion = data.motivoCancelacion
      this.consultaACancelar = null
    }
  }
}
</script>

<style scoped>
/* Las columnas iguales y la separación fija mantienen simétricos los botones. */
.consulta-acciones {
  display: inline-grid;
  width: max-content;
  grid-template-columns: repeat(2, 1fr);
  gap: 8px;
}

/* El botón de reintento queda junto al error para recuperar la lista desde la misma vista. */
.estado-listado { display: grid; justify-items: start; gap: 10px; }
</style>
