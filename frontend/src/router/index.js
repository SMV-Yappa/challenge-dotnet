import { createRouter, createWebHashHistory } from 'vue-router'
import ConsultasList from '../views/ConsultasList.vue'
import ConsultaNueva from '../views/ConsultaNueva.vue'
import ConsultaDetalle from '../views/ConsultaDetalle.vue'
import AfiliadosList from '../views/AfiliadosList.vue'
import CancelarTurnoPublico from '../views/CancelarTurnoPublico.vue'
// Separa la configuración de los profesionales del formulario que usa sus agendas.
import ProfesionalesList from '../views/ProfesionalesList.vue'

const routes = [
  // El enlace del correo abre una sola consulta en una vista centrada en el afiliado.
  { path: '/cancelar-turno/:token', component: CancelarTurnoPublico, meta: { vistaAfiliado: true } },
  { path: '/',                  redirect: '/consultas'      },
  { path: '/consultas',         component: ConsultasList    },
  { path: '/consultas/nuevo',   component: ConsultaNueva    },
  { path: '/consultas/:id',     component: ConsultaDetalle  },
  { path: '/afiliados',         component: AfiliadosList    },
  // La sección administra el horario de almuerzo de cada profesional del catálogo.
  { path: '/profesionales',     component: ProfesionalesList }
]

const router = createRouter({
  history: createWebHashHistory(),
  routes
})

export default router
