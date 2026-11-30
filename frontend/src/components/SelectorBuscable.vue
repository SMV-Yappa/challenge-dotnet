<template>
  <!-- El texto busca opciones. Solo elegir una opción cambia el valor que se guarda. -->
  <div class="selector-buscable" @focusout="alSalir">
    <input :id="id" type="text" role="combobox" autocomplete="off" aria-autocomplete="list"
      :value="texto" :placeholder="placeholder" :disabled="deshabilitado" :aria-expanded="abierto"
      :aria-controls="abierto ? listaId : null" :aria-activedescendant="opcionActivaId"
      @focus="abrir" @click="abrir" @input="escribir($event.target.value)"
      @keydown.down.prevent="mover(1)" @keydown.up.prevent="mover(-1)"
      @keydown.enter="confirmarConTeclado" @keydown.esc="escapar" />
    <span class="indicador" aria-hidden="true">▾</span>

    <div v-if="abierto" class="panel-opciones">
      <ul :id="listaId" ref="lista" role="listbox" :aria-labelledby="id + '-etiqueta'">
        <li v-for="(opcion, indice) in opcionesVisibles" :id="idOpcion(indice)" :key="opcion.valor"
          role="option" :aria-selected="opcion.valor === modelValue" :class="{ activa: indice === indiceActivo }"
          @mousedown.prevent @click="seleccionar(opcion)">
          {{ opcion.etiqueta }}
        </li>
      </ul>
      <p v-if="!coincidencias.length" role="status">No hay coincidencias.</p>
      <p v-else-if="coincidencias.length > opcionesVisibles.length" role="status">
        Mostrando {{ opcionesVisibles.length }} de {{ coincidencias.length }}. Escribí para acotar la lista.
      </p>
    </div>
  </div>
</template>

<script>
import { normalizarTexto } from '../busquedaTexto'

// Acota el DOM sin quitar opciones de la búsqueda cuando el catálogo es grande.
const LIMITE_VISIBLE = 50

export default {
  props: {
    id: { type: String, required: true },
    opciones: { type: Array, required: true },
    modelValue: { type: [Number, String], required: true },
    placeholder: { type: String, required: true },
    deshabilitado: { type: Boolean, default: false }
  },
  emits: ['update:modelValue', 'change'],
  data() {
    // Separa el texto de búsqueda y el foco de la opción confirmada por el formulario.
    return { texto: '', abierto: false, indiceActivo: -1 }
  },
  computed: {
    etiquetaSeleccionada() {
      return this.opciones.find(opcion => opcion.valor === this.modelValue)?.etiqueta ?? ''
    },
    // Indexa al cambiar el catálogo para no volver a normalizar todos los nombres por cada tecla.
    opcionesIndexadas() {
      return this.opciones.map(opcion => ({ ...opcion, textoNormalizado: normalizarTexto(opcion.etiqueta) }))
    },
    coincidencias() {
      const consulta = this.modelValue === '' ? normalizarTexto(this.texto).trim() : ''
      if (!consulta) return this.opcionesIndexadas
      const palabras = consulta.split(/\s+/)
      return this.opcionesIndexadas.filter(opcion => palabras.every(palabra => opcion.textoNormalizado.includes(palabra)))
    },
    opcionesVisibles() {
      return this.coincidencias.slice(0, LIMITE_VISIBLE)
    },
    listaId() {
      return `${this.id}-lista`
    },
    opcionActivaId() {
      return this.abierto && this.opcionesVisibles[this.indiceActivo] ? this.idOpcion(this.indiceActivo) : null
    }
  },
  watch: {
    // Si un paso anterior se limpia, el control cerrado pierde la etiqueta de la selección anterior.
    etiquetaSeleccionada: {
      immediate: true,
      handler(etiqueta) {
        if (!this.abierto || etiqueta) this.texto = etiqueta
      }
    },
    deshabilitado(deshabilitado) {
      if (deshabilitado) this.cerrar()
    }
  },
  methods: {
    idOpcion(indice) {
      return `${this.listaId}-${indice}`
    },
    abrir() {
      if (!this.deshabilitado) this.abierto = true
    },
    cerrar() {
      this.abierto = false
      this.indiceActivo = -1
      this.texto = this.etiquetaSeleccionada
    },
    alSalir(evento) {
      if (!evento.currentTarget.contains(evento.relatedTarget)) this.cerrar()
    },
    // Editar una selección invalida el valor anterior y sus pasos dependientes hasta confirmar una nueva opción.
    escribir(texto) {
      this.abrir()
      this.texto = texto
      this.indiceActivo = texto.trim() ? 0 : -1
      if (this.modelValue !== '' && texto !== this.etiquetaSeleccionada) this.cambiarValor('')
    },
    cambiarValor(valor) {
      if (valor === this.modelValue) return
      this.$emit('update:modelValue', valor)
      this.$emit('change')
    },
    seleccionar(opcion) {
      this.abierto = false
      this.indiceActivo = -1
      this.texto = opcion.etiqueta
      this.cambiarValor(opcion.valor)
    },
    // Las flechas marcan la opción activa y Enter confirma sin enviar el formulario de alta.
    mover(paso) {
      this.abrir()
      const ultima = this.opcionesVisibles.length - 1
      if (ultima < 0) return
      this.indiceActivo = this.indiceActivo < 0 && paso < 0 ? ultima : Math.max(0, Math.min(ultima, this.indiceActivo + paso))
      this.$nextTick(() => this.$refs.lista?.children[this.indiceActivo]?.scrollIntoView({ block: 'nearest' }))
    },
    confirmarConTeclado(evento) {
      if (!this.abierto || evento.isComposing) return
      evento.preventDefault()
      const activa = this.opcionesVisibles[this.indiceActivo]
      if (activa) this.seleccionar(activa)
    },
    escapar(evento) {
      if (!this.abierto) return
      evento.preventDefault()
      this.cerrar()
    }
  }
}
</script>

<style scoped>
/* Aplica la altura del selector de mes y limita el desplegable para que no cubra de más el formulario. */
.selector-buscable { position: relative; }
.selector-buscable input { min-height: 34px; padding: 4px 27px 4px 9px; line-height: 20px; }
.indicador { position: absolute; top: 50%; right: 12px; transform: translateY(-50%); color: #52637a; pointer-events: none; }
.panel-opciones { position: absolute; top: calc(100% + 4px); inset-inline: 0; z-index: 5; background: #fff; border: 1px solid #bfcbdb; border-radius: 7px; box-shadow: 0 6px 16px rgb(15 23 42 / 14%); }
.panel-opciones ul { max-height: 168px; overflow-y: auto; list-style: none; }
.panel-opciones li { min-height: 28px; padding: 5px 9px; color: #26354a; font-size: 13px; line-height: 18px; cursor: pointer; overflow-wrap: anywhere; }
.panel-opciones li:hover, .panel-opciones li.activa { background: #eaf2fc; color: #174677; }
.panel-opciones li[aria-selected='true'] { font-weight: 600; }
.panel-opciones p { padding: 5px 9px; color: #4b5563; font-size: 12px; }
</style>
