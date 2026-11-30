<template>
  <!-- El ancho adicional deja espacio para comparar días y horarios sin apretar el formulario. -->
  <div class="card" style="max-width: 680px">
    <h2>Nueva consulta</h2>
    <form @submit.prevent="guardar">
      <!-- El orden de los selectores guía el alta y evita reutilizar un profesional de otra especialidad. -->
      <div class="form-group">
        <label id="consulta-afiliado-etiqueta" for="consulta-afiliado">Afiliado</label>
        <SelectorBuscable id="consulta-afiliado" v-model="form.afiliadoId" :opciones="opcionesAfiliados"
          placeholder="Buscá por nombre o DNI" :deshabilitado="guardando" @change="cambiarAfiliado" />
      </div>
      <div class="form-group">
        <label id="consulta-especialidad-etiqueta" for="consulta-especialidad">Especialidad</label>
        <SelectorBuscable id="consulta-especialidad" v-model="form.especialidad" :opciones="opcionesEspecialidades"
          :placeholder="form.afiliadoId ? 'Buscá una especialidad' : 'Seleccioná un afiliado primero'"
          :deshabilitado="guardando || !form.afiliadoId" @change="cambiarEspecialidad" />
      </div>
      <div class="form-group">
        <label id="consulta-profesional-etiqueta" for="consulta-profesional">Profesional</label>
        <SelectorBuscable id="consulta-profesional" v-model="form.profesionalId" :opciones="opcionesProfesionales"
          :placeholder="form.especialidad ? 'Buscá un profesional' : 'Seleccioná una especialidad primero'"
          :deshabilitado="guardando || !form.especialidad" @change="limpiarHorario" />
      </div>
      <div class="form-group">
        <label>Modalidad</label>
        <select v-model="form.modalidad">
          <option value="Presencial">Presencial</option>
          <option value="Virtual">Virtual</option>
        </select>
      </div>
      <!-- La agenda valida la ocupación y el cupo según los datos seleccionados en el formulario. -->
      <AgendaConsulta ref="agenda" v-model="form.fechaHora" :profesional-id="form.profesionalId"
        :afiliado-id="form.afiliadoId" :modalidad="form.modalidad" />
      <div class="form-group">
        <label>Motivo</label>
        <input type="text" v-model="form.motivo" placeholder="Motivo de la consulta" />
      </div>
      <p v-if="errorAlta" role="alert" style="margin-bottom: 12px">{{ errorAlta }}</p>
      <button type="submit" :disabled="!puedeGuardar">Confirmar consulta</button>
    </form>
  </div>
</template>

<script>
import { consultasApi, afiliadosApi, profesionalesApi } from '../services/api'
import AgendaConsulta from '../components/AgendaConsulta.vue'
import SelectorBuscable from '../components/SelectorBuscable.vue'

export default {
  name: 'ConsultaNueva',
  components: { AgendaConsulta, SelectorBuscable },
  data() {
    return {
      form: {
        afiliadoId: '',
        // La especialidad filtra el catálogo en pantalla y el alta se guarda con el profesional elegido.
        especialidad: '',
        profesionalId: '',
        modalidad: 'Presencial',
        fechaHora: '',
        motivo: ''
      },
      afiliados: [],
      profesionales: [],
      // Evita duplicar el envío y permite mostrar el rechazo sin perder el resto del formulario.
      guardando: false,
      errorAlta: ''
    }
  },
  computed: {
    // Cada opción mantiene el valor del catálogo separado de la etiqueta que se busca y se muestra.
    opcionesAfiliados() {
      return this.afiliados.map(afiliado => ({ valor: afiliado.id, etiqueta: `${afiliado.nombreCompleto} — DNI ${afiliado.dni}` }))
    },
    opcionesEspecialidades() {
      return this.especialidades.map(especialidad => ({ valor: especialidad, etiqueta: especialidad }))
    },
    opcionesProfesionales() {
      return this.profesionalesDeEspecialidad.map(profesional => ({ valor: profesional.id, etiqueta: profesional.nombreCompleto }))
    },
    // Deriva las opciones del catálogo existente para mostrar solo especialidades con profesionales.
    especialidades() {
      const nombres = new Set(this.profesionales.map(profesional => profesional.especialidad).filter(Boolean))
      return [...nombres].sort((a, b) => a.localeCompare(b, 'es-AR'))
    },
    profesionalesDeEspecialidad() {
      if (!this.form.afiliadoId || !this.form.especialidad) return []
      return this.profesionales.filter(profesional => profesional.especialidad === this.form.especialidad)
    },
    puedeGuardar() {
      return !this.guardando && Boolean(this.form.fechaHora) &&
        this.profesionalesDeEspecialidad.some(profesional => profesional.id === this.form.profesionalId)
    }
  },
  async mounted() {
    try {
      const [aRes, pRes] = await Promise.all([afiliadosApi.getAll(), profesionalesApi.getAll()])
      this.afiliados = aRes.data
      this.profesionales = pRes.data
    } catch {
      alert('Error al procesar la solicitud')
    }
  },
  methods: {
    // Cambiar un paso limpia sus selecciones dependientes, incluida la reserva de horario de la agenda.
    cambiarAfiliado() {
      this.form.especialidad = ''
      this.cambiarEspecialidad()
    },
    cambiarEspecialidad() {
      this.form.profesionalId = ''
      this.limpiarHorario()
    },
    limpiarHorario() {
      this.form.fechaHora = ''
      this.errorAlta = ''
    },
    async guardar() {
      // Un horario vencido u ocupado obliga a elegir otro conservando afiliado y motivo.
      if (!this.puedeGuardar) return
      this.guardando = true
      this.errorAlta = ''
      try {
        await consultasApi.create({
          afiliadoId: Number(this.form.afiliadoId),
          profesionalId: Number(this.form.profesionalId),
          modalidad: this.form.modalidad,
          fechaHora: this.form.fechaHora,
          motivo: this.form.motivo
        })
        this.$router.push('/consultas')
      } catch (error) {
        const detalle = error.response?.data
        this.errorAlta = detalle?.mensaje ?? 'No se pudo agendar la consulta.'
        // Refresca una agenda que quedó vieja si se ocupó el horario o el cupo mensual en otra sesión.
        if (['bloque_no_disponible', 'cupo_mensual_nutricion'].includes(detalle?.codigo)) this.$refs.agenda?.recargar()
      } finally {
        this.guardando = false
      }
    }
  }
}
</script>
