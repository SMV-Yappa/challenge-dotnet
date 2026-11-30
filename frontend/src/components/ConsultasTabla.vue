<template>
  <!-- El ancho real del listado determina cuándo se muestran la tabla y las fichas. -->
  <section class="listado-consultas" aria-label="Listado de consultas">
    <!-- Las búsquedas principales y la dirección del orden quedan siempre a mano. -->
    <div class="herramientas">
      <div class="campos">
        <label>Buscar por afiliado
          <input v-model="filtros.afiliado" type="search" placeholder="Nombre o apellido" />
        </label>
        <label>Buscar por profesional
          <input v-model="filtros.profesional" type="search" placeholder="Nombre o apellido" />
        </label>
        <label>Ordenar por
          <select :value="orden" @change="cambiarOrden($event.target.value)">
            <option v-for="columna in ordenables" :key="columna.id" :value="columna.id">{{ columna.etiqueta }}</option>
          </select>
        </label>
        <label>Dirección
          <select v-model="direccion">
            <option value="desc">{{ orden === 'fechaHora' ? 'Más nuevos primero' : 'Descendente' }}</option>
            <option value="asc">{{ orden === 'fechaHora' ? 'Más viejos primero' : 'Ascendente' }}</option>
          </select>
        </label>
      </div>

      <details>
        <summary>Filtros por columna</summary>
        <div class="panel campos">
          <label>N.º de consulta
            <input v-model="filtros.id" type="number" min="1" />
          </label>
          <label>Especialidad
            <select v-model="filtros.especialidad">
              <option value="">Todas</option>
              <option v-for="valor in opciones.especialidad" :key="valor">{{ valor }}</option>
            </select>
          </label>
          <label>Fecha desde
            <input v-model="filtros.desde" type="date" :max="filtros.hasta || undefined" />
          </label>
          <label>Fecha hasta
            <input v-model="filtros.hasta" type="date" :min="filtros.desde || undefined" />
          </label>
          <label>Modalidad
            <select v-model="filtros.modalidad">
              <option value="">Todas</option>
              <option v-for="valor in opciones.modalidad" :key="valor">{{ valor }}</option>
            </select>
          </label>
          <label>Estado
            <select v-model="filtros.estado">
              <option value="">Todos</option>
              <option v-for="valor in opciones.estado" :key="valor">{{ valor }}</option>
            </select>
          </label>
          <label>Motivo
            <input v-model="filtros.motivo" type="search" />
          </label>
        </div>
      </details>

      <!-- Las flechas permiten reordenar sin arrastrar, también con teclado o en un teléfono. -->
      <details>
        <summary>Orden de columnas</summary>
        <div class="panel">
          <ol class="columnas">
            <li v-for="(columna, indice) in columnas" :key="columna.id" draggable="true"
              :class="{ arrastrando: arrastrando === columna.id }" @dragstart="arrancarArrastre($event, columna.id)"
              @dragend="arrastrando = ''" @dragover.prevent @drop.prevent="soltarColumna(columna.id)">
              <span>{{ columna.etiqueta }}</span>
              <span class="flechas">
                <button type="button" class="boton-suave" :disabled="indice === 0"
                  :aria-label="`Subir ${columna.etiqueta}`" @click="moverColumna(columna.id, indice - 1)">↑</button>
                <button type="button" class="boton-suave" :disabled="indice === columnas.length - 1"
                  :aria-label="`Bajar ${columna.etiqueta}`" @click="moverColumna(columna.id, indice + 1)">↓</button>
              </span>
            </li>
          </ol>
          <button type="button" class="boton-suave" @click="restablecerColumnas">Restablecer columnas</button>
          <span class="solo-lectores" role="status">{{ anuncioColumnas }}</span>
        </div>
      </details>
    </div>

    <div class="resultados">
      <p role="status">{{ filas.length }} {{ filas.length === 1 ? 'resultado' : 'resultados' }}</p>
      <button v-if="hayFiltros" type="button" class="boton-suave" @click="limpiarFiltros">Limpiar filtros</button>
    </div>

    <!-- Las clases siguen el identificador de columna para preservar sus anchos cuando se reordenan. -->
    <div v-if="filas.length" class="tabla-contenedor">
      <table class="consultas-tabla" role="table" aria-label="Consultas">
        <thead role="rowgroup">
          <tr role="row">
            <th v-for="columna in columnas" :key="columna.id" scope="col" role="columnheader" :class="`celda-${columna.id}`"
              :aria-sort="orden === columna.id ? (direccion === 'asc' ? 'ascending' : 'descending') : null">
              <button v-if="columna.leer" type="button" class="orden-cabecera" @click="alternarOrden(columna.id)">
                {{ columna.etiqueta }}
                <span v-if="orden === columna.id" aria-hidden="true">{{ direccion === 'asc' ? '↑' : '↓' }}</span>
              </button>
              <span v-else>{{ columna.etiqueta }}</span>
            </th>
          </tr>
        </thead>
        <tbody role="rowgroup">
          <tr v-for="consulta in filas" :key="consulta.id" role="row">
            <td v-for="columna in columnas" :key="columna.id" role="cell" :class="`celda-${columna.id}`">
              <span class="etiqueta-movil">{{ columna.etiqueta }}</span>
              <slot v-if="columna.id === 'acciones'" name="acciones" :consulta="consulta" />
              <span v-else-if="columna.id === 'estado'" :class="['badge', `badge-${consulta.estado?.toLowerCase()}`]">
                {{ consulta.estado || '—' }}
              </span>
              <span v-else>{{ columna.id === 'fechaHora' ? mostrarFechaConsulta(consulta.fechaHora) : (columna.leer(consulta) || '—') }}</span>
            </td>
          </tr>
        </tbody>
      </table>
    </div>
    <p v-else class="sin-resultados">
      {{ consultas.length ? 'No hay consultas que coincidan con los filtros.' : 'No hay consultas registradas.' }}
    </p>
  </section>
</template>

<script>
import {
  columnasConsultas, filtrarConsultas, filtrosConsultasVacios, mostrarFechaConsulta, opcionesDeConsulta, ordenarConsultas
} from '../consultasListado'

const columnasPorId = Object.fromEntries(columnasConsultas.map(columna => [columna.id, columna]))
const ordenPredeterminado = columnasConsultas.map(columna => columna.id)

export default {
  props: { consultas: { type: Array, required: true } },
  data() {
    // El orden inicial sigue el número de consulta para mostrar los registros de menor a mayor.
    return {
      filtros: filtrosConsultasVacios(), orden: 'id', direccion: 'asc',
      ordenColumnas: [...ordenPredeterminado], arrastrando: '', anuncioColumnas: ''
    }
  },
  computed: {
    // La tabla deriva sus filas de la lista recibida para reflejar cambios de estado al instante.
    columnas() {
      return this.ordenColumnas.map(id => columnasPorId[id])
    },
    ordenables() {
      return this.columnas.filter(columna => columna.leer)
    },
    filas() {
      return ordenarConsultas(filtrarConsultas(this.consultas, this.filtros), columnasPorId[this.orden], this.direccion)
    },
    opciones() {
      return Object.fromEntries(['especialidad', 'modalidad', 'estado'].map(id => [
        id, opcionesDeConsulta(this.consultas, columnasPorId[id], this.filtros[id])
      ]))
    },
    hayFiltros() {
      return Object.values(this.filtros).some(valor => String(valor).trim() !== '')
    }
  },
  methods: {
    mostrarFechaConsulta,
    limpiarFiltros() {
      this.filtros = filtrosConsultasVacios()
    },
    // Los encabezados y el selector modifican el mismo orden para mantener los controles sincronizados.
    cambiarOrden(id) {
      this.orden = id
      this.direccion = id === 'fechaHora' ? 'desc' : 'asc'
    },
    alternarOrden(id) {
      if (this.orden !== id) this.cambiarOrden(id)
      else this.direccion = this.direccion === 'asc' ? 'desc' : 'asc'
    },
    // Arrastrar y usar las flechas cambian la misma lista y anuncian la posición resultante.
    moverColumna(id, destino) {
      const origen = this.ordenColumnas.indexOf(id)
      if (origen < 0 || destino < 0 || destino >= this.ordenColumnas.length || origen === destino) return
      this.ordenColumnas.splice(origen, 1)
      this.ordenColumnas.splice(destino, 0, id)
      this.anuncioColumnas = `${columnasPorId[id].etiqueta}, posición ${destino + 1}.`
    },
    arrancarArrastre(evento, id) {
      this.arrastrando = id
      evento.dataTransfer.effectAllowed = 'move'
      evento.dataTransfer.setData('text/plain', columnasPorId[id].etiqueta)
    },
    soltarColumna(destino) {
      this.moverColumna(this.arrastrando, this.ordenColumnas.indexOf(destino))
      this.arrastrando = ''
    },
    restablecerColumnas() {
      this.ordenColumnas = [...ordenPredeterminado]
      this.anuncioColumnas = 'Orden de columnas restablecido.'
    }
  }
}
</script>

<style scoped>
/* Los controles se acomodan al ancho disponible antes de que la tabla pase a fichas. */
.listado-consultas { container: consultas / inline-size; }
.herramientas { padding: 16px; background: #fff; border: 1px solid #dbe3ec; border-radius: 10px; }
.campos { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 170px), 1fr)); gap: 12px; }
.campos label { min-width: 0; display: grid; gap: 5px; font-size: 13px; font-weight: 600; color: #39475b; }
.campos input, .campos select {
  width: 100%; min-width: 0; height: 38px; padding: 6px 8px; font: inherit; font-weight: 400;
  border: 1px solid #bac7d6; border-radius: 6px; background: #fff; color: #202d3c;
}
details { margin-top: 10px; border-top: 1px solid #e2e9f2; }
summary { padding-top: 10px; font-size: 14px; font-weight: 600; color: #214d83; cursor: pointer; }
.panel { padding-top: 12px; }
.columnas { list-style: none; display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 190px), 1fr)); gap: 8px; margin-bottom: 10px; }
.columnas li {
  min-width: 0; display: flex; align-items: center; justify-content: space-between; gap: 6px;
  padding: 6px 8px; border: 1px solid #dbe3ec; border-radius: 6px; font-size: 13px; cursor: grab;
}
.columnas li.arrastrando { opacity: .55; }
.flechas { display: flex; gap: 4px; }
.flechas button { padding-inline: 8px; }
.boton-suave:not(:disabled) { background: #eaf2fc; color: #174677; }
.boton-suave:hover:not(:disabled) { background: #dbeafc; }
.solo-lectores { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
.resultados { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 8px; min-height: 46px; font-size: 14px; }
.sin-resultados { padding: 16px; background: #fff; border-radius: 8px; }

/* Los campos cortos reservan el ancho de palabra completa y los textos largos pueden ocupar varias líneas. */
.tabla-contenedor { overflow-x: auto; }
.consultas-tabla th, .consultas-tabla td { padding: 10px; overflow-wrap: break-word; vertical-align: middle; }
.consultas-tabla :is(.celda-id, .celda-fechaHora, .celda-modalidad, .celda-estado, .celda-acciones) {
  width: 1%;
  white-space: nowrap;
}
.consultas-tabla td.celda-motivo { min-width: 8rem; overflow-wrap: anywhere; }
.orden-cabecera {
  display: inline-flex; align-items: center; gap: 4px; padding: 0;
  background: transparent; color: inherit; font: inherit; font-weight: 600; text-align: left;
}
.orden-cabecera:hover { background: transparent; color: #174677; text-decoration: underline; }
.etiqueta-movil { display: none; }
.badge { display: inline-block; width: fit-content; padding: 3px 9px; border-radius: 12px; font-size: 12px; font-weight: 600; white-space: nowrap; }
.badge-pendiente { background: #fff3cd; color: #856404; }
.badge-confirmado { background: #d4edda; color: #155724; }
.badge-cancelado { background: #f8d7da; color: #721c24; }
.badge-atendido { background: #d1ecf1; color: #0c5460; }
.badge-inasistencia { background: #e2e3e5; color: #383d41; }

/* Reduce el espacio entre columnas en escritorio compacto para conservar la tabla en 4:3. */
@container consultas (max-width: 1020px) {
  .consultas-tabla th, .consultas-tabla td { padding-inline: 7px; }
  .consultas-tabla td.celda-motivo { min-width: 7rem; }
}

/* Al estrecharse el listado, las fichas conservan etiquetas legibles sin exigir scroll lateral. */
@container consultas (max-width: 900px) {
  .consultas-tabla { display: block; background: transparent; box-shadow: none; overflow: visible; }
  .consultas-tabla thead { display: none; }
  .consultas-tabla tbody { display: grid; gap: 10px; }
  .consultas-tabla tr { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px; padding: 14px; background: #fff; border: 1px solid #dbe3ec; border-radius: 8px; }
  .consultas-tabla td { display: grid; align-content: start; min-width: 0; gap: 4px; padding: 0; border: 0; }
  .consultas-tabla :is(.celda-id, .celda-fechaHora, .celda-modalidad, .celda-estado, .celda-acciones) { width: auto; }
  .consultas-tabla td.celda-motivo { min-width: 0; }
  .etiqueta-movil { display: block; color: #4b5563; font-size: 12px; font-weight: 600; }
}

@container consultas (max-width: 440px) {
  .consultas-tabla tr { grid-template-columns: minmax(0, 1fr); }
}
</style>
