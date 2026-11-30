<template>
  <section aria-labelledby="titulo-profesionales">
    <h2 id="titulo-profesionales">Profesionales</h2>
    <p id="ayuda-almuerzo" class="ayuda">El horario de almuerzo bloquea dos turnos de 30 minutos de lunes a viernes. Los turnos ya agendados se mantienen.</p>

    <!-- El estado de carga y el reintento impiden editar cuando falta el catálogo o sus opciones. -->
    <p v-if="cargando" role="status">Cargando profesionales…</p>
    <div v-else-if="errorCarga">
      <p class="error" role="alert">{{ errorCarga }}</p>
      <button type="button" @click="cargar">Reintentar</button>
    </div>
    <p v-else-if="!profesionales.length">No hay profesionales cargados.</p>
    <ul v-else class="profesionales">
      <li v-for="profesional in profesionales" :key="profesional.id" class="card">
        <!-- Cada fila guarda su propio horario para que editar un profesional no afecte a los demás. -->
        <form class="profesional" @submit.prevent="guardar(profesional)">
          <div>
            <h3 :id="`profesional-${profesional.id}`">{{ profesional.nombreCompleto }}</h3>
            <p class="especialidad">{{ profesional.especialidad }}</p>
          </div>
          <div class="form-group horario">
            <label :id="`etiqueta-almuerzo-${profesional.id}`" :for="`almuerzo-${profesional.id}`">Horario de almuerzo</label>
            <select :id="`almuerzo-${profesional.id}`" v-model="profesional.horarioElegido" :disabled="profesional.guardando"
              :aria-labelledby="`etiqueta-almuerzo-${profesional.id} profesional-${profesional.id}`" aria-describedby="ayuda-almuerzo"
              @change="profesional.mensaje = ''; profesional.error = ''">
              <option :value="null">Sin horario de almuerzo</option>
              <option v-for="horario in horarios" :key="horario.inicio" :value="horario.inicio">
                {{ horario.inicio.slice(0, 5) }} a {{ horario.fin.slice(0, 5) }}
              </option>
            </select>
          </div>
          <button type="submit" :disabled="profesional.guardando || profesional.horarioElegido === profesional.inicioAlmuerzo">
            {{ profesional.guardando ? 'Guardando…' : 'Guardar' }}
          </button>
          <p v-if="profesional.error" class="respuesta error" role="alert">{{ profesional.error }}</p>
          <p v-if="profesional.mensaje" class="respuesta" role="status">{{ profesional.mensaje }}</p>
        </form>
      </li>
    </ul>
  </section>
</template>

<script>
import { profesionalesApi } from '../services/api'

export default {
  data() {
    return { profesionales: [], horarios: [], cargando: true, errorCarga: '' }
  },
  mounted() {
    this.cargar()
  },
  methods: {
    // Carga las opciones del servidor para que el selector respete la grilla que usa la agenda.
    async cargar() {
      this.cargando = true
      this.errorCarga = ''
      try {
        const [{ data: profesionales }, { data: horarios }] = await Promise.all([
          profesionalesApi.getAll(),
          profesionalesApi.horariosAlmuerzo()
        ])
        this.horarios = horarios
        this.profesionales = profesionales.map(profesional => ({
          ...profesional,
          horarioElegido: profesional.inicioAlmuerzo,
          guardando: false,
          error: '',
          mensaje: ''
        }))
      } catch {
        this.errorCarga = 'No se pudieron cargar los profesionales y sus horarios de almuerzo.'
      } finally {
        this.cargando = false
      }
    },
    // Confirma el valor guardado con la respuesta de la API y conserva la edición si falla.
    async guardar(profesional) {
      if (profesional.guardando || profesional.horarioElegido === profesional.inicioAlmuerzo) return
      profesional.guardando = true
      profesional.error = ''
      profesional.mensaje = ''
      try {
        const { data } = await profesionalesApi.actualizarAlmuerzo(profesional.id, profesional.horarioElegido)
        profesional.inicioAlmuerzo = data.inicioAlmuerzo
        profesional.horarioElegido = data.inicioAlmuerzo
        profesional.mensaje = data.inicioAlmuerzo === null ? 'Horario de almuerzo quitado.' : 'Horario de almuerzo guardado.'
      } catch (error) {
        profesional.error = error.response?.data?.mensaje ?? 'No se pudo guardar el horario de almuerzo.'
      } finally {
        profesional.guardando = false
      }
    }
  }
}
</script>

<style scoped>
/* Las filas pasan a varias líneas para mantener visibles el selector y el botón en pantallas angostas. */
.ayuda { margin-bottom: 16px; color: #4b5563; }
.profesionales { display: grid; gap: 10px; list-style: none; padding: 0; }
.profesionales .card { padding: 16px; }
.profesional { display: flex; flex-wrap: wrap; align-items: end; gap: 8px 16px; }
.profesional > div:first-child { flex: 1 1 220px; }
.profesional h3 { margin: 0; font-size: 16px; }
.especialidad { margin: 4px 0 0; color: #4b5563; font-size: 14px; }
.horario { flex: 1 1 190px; max-width: 250px; margin: 0; }
.horario select, .profesional button { min-height: 36px; }
.horario select { padding: 6px 9px; }
.respuesta { flex-basis: 100%; margin: 0; font-size: 14px; color: #1f6b3f; }
.error { color: #a12a25; }
</style>
