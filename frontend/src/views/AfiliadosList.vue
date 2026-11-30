<template>
  <div>
    <h2>Afiliados</h2>
    <table v-if="afiliados.length">
      <thead>
        <tr>
          <th>#</th>
          <th>Nombre</th>
          <th>DNI</th>
          <th>Email</th>
          <th>Teléfono</th>
          <th>Plan</th>
          <th>Consultas usadas</th>
          <!-- Permite ver cuántas advertencias acumula el afiliado en su ciclo actual. -->
          <th>Advertencias</th>
          <th>Bloqueado</th>
          <th>Acciones</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="a in afiliados" :key="a.id">
          <td>{{ a.id }}</td>
          <td>{{ a.nombreCompleto }}</td>
          <td>{{ a.dni }}</td>
          <td>{{ a.email }}</td>
          <td>{{ a.telefono }}</td>
          <td>{{ a.plan }}</td>
          <td>{{ a.consultasUsadas }}</td>
          <td>{{ a.advertenciasCancelacion ?? 0 }}</td>
          <td>
            <!-- Los bloqueos anteriores siguen siendo manuales y el automático muestra su vencimiento. -->
            <span v-if="a.bloqueado" style="color: #d32f2f; font-weight: 600">Sí</span>
            <span v-else-if="a.bloqueadoHastaUtc" style="color: #d32f2f; font-weight: 600">
              Hasta {{ mostrarFechaConsulta(a.bloqueadoHastaUtc) }}
            </span>
            <span v-else style="color: #388e3c">No</span>
          </td>
          <td>
            <button class="btn-danger" @click="eliminar(a.id)">Eliminar</button>
          </td>
        </tr>
      </tbody>
    </table>
    <p v-else>No hay afiliados registrados.</p>
  </div>
</template>

<script>
import { afiliadosApi } from '../services/api'
import { mostrarFechaConsulta } from '../consultasListado'

export default {
  name: 'AfiliadosList',
  data() {
    return {
      afiliados: []
    }
  },
  async mounted() {
    try {
      const res = await afiliadosApi.getAll()
      this.afiliados = res.data
    } catch {
      alert('Error al procesar la solicitud')
    }
  },
  methods: {
    // Usa el formato de los turnos para que el vencimiento se lea con la misma fecha y hora.
    mostrarFechaConsulta,
    async eliminar(id) {
      try {
        await afiliadosApi.delete(id)
        this.afiliados = this.afiliados.filter(a => a.id !== id)
      } catch {
        alert('Error al procesar la solicitud')
      }
    }
  }
}
</script>
