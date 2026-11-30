import axios from 'axios'

// Los enlaces de correos fuera del equipo necesitan acceder a la API publicada desde el navegador del afiliado.
const BASE_URL = (import.meta.env.VITE_API_URL || 'http://localhost:5000').replace(/\/+$/, '')

export const consultasApi = {
  getAll:             ()          => axios.get(`${BASE_URL}/consultas`),
  getById:            (id)        => axios.get(`${BASE_URL}/consultas/${id}`),
  // Incluye la modalidad para que la agenda pueda aplicar el cupo solo cuando corresponde.
  disponibilidad:     (profesionalId, afiliadoId, semana, modalidad, signal) => axios.get(`${BASE_URL}/consultas/disponibilidad`, {
    params: { profesionalId, afiliadoId, semana, modalidad }, signal
  }),
  create:             (data)      => axios.post(`${BASE_URL}/consultas`, data),
  // Envía la opción elegida junto con la operación que registra la cancelación.
  cancelar:           (id, motivoCancelacion) => axios.post(`${BASE_URL}/consultas/${id}/cancelacion`, { motivoCancelacion }),
  // La página del afiliado envía el token en el cuerpo para evitar que quede en la URL de la API.
  verificarCancelacionPublica: token => axios.post(`${BASE_URL}/consultas/cancelacion-publica/verificar`, { token }),
  cancelarDesdeEnlace: (token, motivoCancelacion) => axios.post(`${BASE_URL}/consultas/cancelacion-publica`, { token, motivoCancelacion }),
  marcarInasistencia: (id)        => axios.post(`${BASE_URL}/consultas/${id}/inasistencia`),
  registrarAtencion:  (id)        => axios.post(`${BASE_URL}/consultas/${id}/atencion`),
  actualizarEstado:   (id, data)  => axios.put(`${BASE_URL}/consultas/${id}/estado`, data)
}

export const afiliadosApi = {
  getAll:  ()          => axios.get(`${BASE_URL}/afiliados`),
  getById: (id)        => axios.get(`${BASE_URL}/afiliados/${id}`),
  create:  (data)      => axios.post(`${BASE_URL}/afiliados`, data),
  update:  (id, data)  => axios.put(`${BASE_URL}/afiliados/${id}`, data),
  delete:  (id)        => axios.delete(`${BASE_URL}/afiliados/${id}`)
}

export const profesionalesApi = {
  getAll: () => axios.get(`${BASE_URL}/profesionales`),
  // La API ofrece los rangos válidos y recibe null para liberar el almuerzo de un profesional.
  horariosAlmuerzo: () => axios.get(`${BASE_URL}/profesionales/horarios-almuerzo`),
  actualizarAlmuerzo: (id, inicioAlmuerzo) => axios.put(`${BASE_URL}/profesionales/${id}/almuerzo`, { inicioAlmuerzo })
}

export const sedesApi = {
  getAll: () => axios.get(`${BASE_URL}/sedes`)
}
