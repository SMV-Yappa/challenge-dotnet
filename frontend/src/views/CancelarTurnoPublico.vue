<template>
  <!-- La vista verifica primero el enlace y muestra el turno antes de ofrecer la confirmación. -->
  <section class="card cancelacion-publica">
    <h2>Cancelar turno</h2>
    <p v-if="cargando" role="status">Verificando el enlace…</p>
    <template v-else>
      <dl v-if="turno" class="datos-turno">
        <div><dt>Especialidad</dt><dd>{{ turno.especialidad }}</dd></div>
        <div><dt>Profesional</dt><dd>{{ turno.profesional }}</dd></div>
        <div><dt>Fecha y hora</dt><dd>{{ fechaTurno }}</dd></div>
      </dl>
      <p v-if="cancelado" class="confirmacion" role="status">El turno está cancelado.</p>
      <!-- El resultado distingue una advertencia de la fecha de fin de un bloqueo aplicado por la API. -->
      <p v-if="advertenciaRegistrada" class="aviso" role="status">
        Se registró una advertencia por cancelar con menos de 24 horas de anticipación.
        <span v-if="finBloqueo">No podés agendar nuevos turnos hasta el {{ finBloqueo }}.</span>
      </p>
      <p v-if="error" class="error" role="alert">{{ error }}</p>
      <form v-if="turno?.puedeCancelar && !cancelado" @submit.prevent="confirmar">
        <p v-if="turno.sumaAdvertencia" class="aviso">{{ mensajeAdvertenciaCancelacion }}</p>
        <div class="form-group">
          <label for="motivo-cancelacion-publica">Motivo de cancelación</label>
          <select id="motivo-cancelacion-publica" v-model="motivo" :disabled="guardando" required>
            <option value="" disabled>Elegí el motivo</option>
            <option v-for="(etiqueta, valor) in motivos" :key="valor" :value="valor">{{ etiqueta }}</option>
          </select>
        </div>
        <button class="btn-danger" type="submit" :disabled="!motivo || guardando">Confirmar cancelación</button>
      </form>
    </template>
  </section>
</template>

<script>
import { mensajeAdvertenciaCancelacion, motivosCancelacion } from '../motivosCancelacion'
import { consultasApi } from '../services/api'

const formatoFecha = new Intl.DateTimeFormat('es-AR', { dateStyle: 'full', timeStyle: 'short', hourCycle: 'h23' })

export default {
  data() {
    // La vista del afiliado ofrece los motivos que la API autoriza para este enlace.
    const { CancelaPaciente, Otros } = motivosCancelacion
    return {
      turno: null, motivo: '', motivos: { CancelaPaciente, Otros }, mensajeAdvertenciaCancelacion,
      cargando: true, guardando: false, cancelado: false, error: '', advertenciaRegistrada: false, finBloqueo: ''
    }
  },
  computed: {
    fechaTurno() {
      return this.turno ? formatoFecha.format(new Date(this.turno.fechaHora)) : ''
    }
  },
  watch: {
    // Si se abre otro enlace, la información anterior deja de ser válida para la nueva selección.
    '$route.params.token': { immediate: true, handler: 'cargar' }
  },
  methods: {
    async cargar(token) {
      this.cargando = true
      this.turno = null
      this.motivo = ''
      this.cancelado = false
      this.advertenciaRegistrada = false
      this.finBloqueo = ''
      this.guardando = false
      this.error = ''
      try {
        const { data } = await consultasApi.verificarCancelacionPublica(token)
        if (token !== this.$route.params.token) return
        this.turno = data
        this.cancelado = data.estado === 'Cancelado'
        this.error = data.mensaje ?? ''
      } catch (error) {
        if (token === this.$route.params.token) this.error = error.response?.data?.mensaje ?? 'No se pudo verificar el enlace.'
      } finally {
        if (token === this.$route.params.token) this.cargando = false
      }
    },
    // Presenta la sanción solo si la API confirma que se guardó con la cancelación.
    async confirmar() {
      if (!this.turno?.puedeCancelar || !this.motivo || this.guardando || this.cancelado) return
      const token = this.$route.params.token
      this.guardando = true
      this.error = ''
      try {
        const { data } = await consultasApi.cancelarDesdeEnlace(token, this.motivo)
        if (token !== this.$route.params.token) return
        this.cancelado = true
        this.advertenciaRegistrada = data.advertenciaRegistrada
        this.finBloqueo = data.bloqueadoHastaUtc ? formatoFecha.format(new Date(data.bloqueadoHastaUtc)) : ''
      } catch (error) {
        if (token === this.$route.params.token) this.error = error.response?.data?.mensaje ?? 'No se pudo cancelar el turno.'
      } finally {
        if (token === this.$route.params.token) this.guardando = false
      }
    }
  }
}
</script>

<style scoped>
/* Mantiene legibles el resumen y la confirmación que se abren desde un correo en el teléfono. */
.cancelacion-publica { width: min(100%, 520px); margin: 24px auto; }
.datos-turno { display: grid; gap: 12px; padding: 14px 16px; margin-bottom: 20px; background: #f0f4f8; border-radius: 8px; }
.datos-turno dt { margin-bottom: 3px; font-weight: 600; color: #39475b; }
.datos-turno dd { overflow-wrap: anywhere; }
.confirmacion { color: #11604b; font-weight: 600; }
.error { color: #b91c1c; margin-bottom: 12px; }
/* Mantiene visible el aviso cerca de la acción o de su confirmación. */
.aviso { color: #674515; margin-block: 8px 14px; }
</style>
