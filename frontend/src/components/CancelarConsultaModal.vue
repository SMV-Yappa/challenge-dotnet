<template>
  <!-- El diálogo nativo contiene el foco mientras el operador elige el motivo. -->
  <dialog ref="dialogo" aria-labelledby="titulo-cancelacion" @cancel.prevent="cerrar">
    <form @submit.prevent="confirmar">
      <h2 id="titulo-cancelacion">Cancelar consulta</h2>
      <fieldset :disabled="guardando">
        <legend>Elegí el motivo de cancelación</legend>
        <label v-for="(etiqueta, valor) in motivos" :key="valor">
          <input v-model="motivo" type="radio" name="motivo-cancelacion" :value="valor" required />
          {{ etiqueta }}
        </label>
      </fieldset>
      <!-- La política se informa para el motivo que puede generar una advertencia. -->
      <p v-if="motivo === 'CancelaPaciente'" class="aviso">{{ mensajeAdvertenciaCancelacion }}</p>
      <p v-if="error" class="error" role="alert">{{ error }}</p>
      <div class="acciones">
        <button type="button" class="secundario" :disabled="guardando" @click="cerrar">Volver</button>
        <button type="submit" class="btn-danger" :disabled="!motivo || guardando">Confirmar cancelación</button>
      </div>
    </form>
  </dialog>
</template>

<script>
import { mensajeAdvertenciaCancelacion, motivosCancelacion } from '../motivosCancelacion'
import { consultasApi } from '../services/api'

export default {
  props: {
    consultaId: { type: Number, required: true }
  },
  emits: ['cerrar', 'cancelada'],
  data() {
    // Cada apertura exige una elección nueva para evitar reutilizar el motivo de otro turno.
    return { motivos: motivosCancelacion, mensajeAdvertenciaCancelacion, motivo: '', guardando: false, error: '' }
  },
  mounted() {
    this.$refs.dialogo.showModal()
  },
  methods: {
    // Se mantiene el diálogo abierto durante el envío para informar el resultado en el mismo lugar.
    cerrar() {
      if (this.guardando) return
      this.$refs.dialogo.close()
      this.$emit('cerrar')
    },
    async confirmar() {
      if (!this.motivo || this.guardando) return
      this.guardando = true
      this.error = ''
      try {
        const { data } = await consultasApi.cancelar(this.consultaId, this.motivo)
        this.$refs.dialogo.close()
        this.$emit('cancelada', data)
      } catch (error) {
        this.error = error.response?.data?.mensaje ?? 'No se pudo cancelar la consulta.'
      } finally {
        this.guardando = false
      }
    }
  }
}
</script>

<style scoped>
/* Mantiene el diálogo centrado y legible también en pantallas angostas. */
dialog {
  width: min(420px, calc(100% - 32px));
  max-height: calc(100% - 32px);
  margin: auto;
  padding: 24px;
  border: 0;
  border-radius: 12px;
  color: inherit;
  box-shadow: 0 14px 40px rgb(0 0 0 / 20%);
}
dialog::backdrop { background: rgb(15 23 42 / 45%); }
fieldset { display: grid; gap: 12px; border: 0; }
legend { margin-bottom: 12px; font-weight: 600; }
label { display: flex; align-items: center; gap: 8px; cursor: pointer; }
.acciones { display: flex; justify-content: flex-end; flex-wrap: wrap; gap: 8px; margin-top: 24px; }
.secundario:not(:disabled) { background: #e5e7eb; color: #333; }
/* Separa la política de los errores para que el usuario pueda leerla antes de confirmar. */
.aviso { margin-top: 16px; color: #674515; }
.error { margin-top: 16px; color: #b91c1c; }
</style>
