// La misma normalización permite buscar nombres con tildes tanto en el listado como en el formulario.
export function normalizarTexto(valor) {
  return String(valor ?? '').normalize('NFD').replace(/\p{Diacritic}/gu, '').toLocaleLowerCase('es-AR')
}
