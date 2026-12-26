import { AxiosError, AxiosHeaders, type InternalAxiosRequestConfig } from 'axios'
import { describe, expect, it } from 'vitest'
import { toApiError } from './apiClient'

const config = { headers: new AxiosHeaders() } as InternalAxiosRequestConfig
const failure = (status: number, data: unknown) =>
  new AxiosError('x', undefined, config, undefined, { status, data, statusText: '', headers: {}, config })

describe('toApiError', () => {
  it('reads ProblemDetails', async () => {
    const error = await toApiError(failure(409, { title: 'T', detail: 'Đang được dùng', code: 'DEVICE_IN_USE' }))
    expect(error).toMatchObject({ status: 409, code: 'DEVICE_IN_USE', message: 'Đang được dùng' })
  })

  it('maps PascalCase field errors to form fields', async () => {
    const error = await toApiError(failure(400, { detail: 'Chung', code: 'VALIDATION_ERROR', errors: { DeviceName: ['Bắt buộc'] } }))
    expect(error.fieldErrors).toEqual({ deviceName: ['Bắt buộc'] })
    expect(error.message).toBe('Bắt buộc')
  })

  it('reads the error body of a file download', async () => {
    const error = await toApiError(failure(503, new Blob([JSON.stringify({ detail: 'DB lỗi', code: 'DATABASE_UNAVAILABLE' })])))
    expect(error).toMatchObject({ code: 'DATABASE_UNAVAILABLE', message: 'DB lỗi' })
  })

  it('explains network failures and unknown bodies', async () => {
    expect((await toApiError(new AxiosError('x', 'ERR_NETWORK'))).code).toBe('NETWORK_ERROR')
    expect((await toApiError(new AxiosError('x', 'ECONNABORTED'))).code).toBe('TIMEOUT')
    expect((await toApiError(failure(502, '<html>'))).message).toBe('Máy chủ không xử lý được yêu cầu.')
  })
})
