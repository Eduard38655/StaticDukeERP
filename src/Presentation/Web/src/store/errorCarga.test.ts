import { describe, expect, it } from 'vitest'
import { ErrorApi } from '@/lib/http'
import { errorCarga, errorParaAviso } from './errorCarga'

describe('errorParaAviso', () => {
  const causa = new ErrorApi('El servidor tardó demasiado.', 503, { traceId: '0HN:1' })

  it('devuelve la causa (con traceId) mientras el texto sigue siendo el de la carga', () => {
    expect(errorParaAviso('No se pudieron cargar los clientes', errorCarga('No se pudieron cargar los clientes', causa))).toBe(causa)
  })

  it('devuelve solo el texto si otra acción cambió el error', () => {
    expect(errorParaAviso('No se pudo eliminar el cliente', errorCarga('No se pudieron cargar los clientes', causa))).toBe('No se pudo eliminar el cliente')
  })

  it('no devuelve nada sin error, aunque quede una causa vieja', () => {
    expect(errorParaAviso(null, errorCarga('No se pudieron cargar los clientes', causa))).toBeNull()
  })

  it('sin causa guardada devuelve el texto', () => {
    expect(errorParaAviso('Falló', null)).toBe('Falló')
  })
})
