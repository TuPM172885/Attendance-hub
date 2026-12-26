import axios, { AxiosError } from 'axios'

/** ProblemDetails (or a network failure) in one shape the screens can show directly. */
export class ApiError extends Error {
  readonly status: number
  readonly code: string
  /** Field name in camelCase -> messages. */
  readonly fieldErrors: Record<string, string[]>

  constructor(message: string, status: number, code: string, fieldErrors: Record<string, string[]> = {}) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.fieldErrors = fieldErrors
  }
}

interface ProblemDetails {
  title?: string
  detail?: string
  code?: string
  errors?: Record<string, string[]>
}

const camelCase = (name: string) => name.charAt(0).toLowerCase() + name.slice(1)

export async function toApiError(error: unknown): Promise<ApiError> {
  if (error instanceof ApiError) return error
  if (!(error instanceof AxiosError)) return new ApiError('Đã xảy ra lỗi không mong muốn.', 0, 'UNKNOWN')
  if (!error.response) {
    return error.code === AxiosError.ECONNABORTED
      ? new ApiError('Máy chủ phản hồi quá lâu. Vui lòng thử lại.', 0, 'TIMEOUT')
      : new ApiError('Không kết nối được máy chủ API. Kiểm tra backend đang chạy.', 0, 'NETWORK_ERROR')
  }

  let problem: ProblemDetails | undefined = error.response.data
  // File downloads ask for a blob, so their error body arrives as a blob too.
  if (error.response.data instanceof Blob) {
    try { problem = JSON.parse(await error.response.data.text()) } catch { problem = undefined }
  }
  const fieldErrors = Object.fromEntries(Object.entries(problem?.errors ?? {}).map(([field, messages]) => [camelCase(field), messages]))
  const firstFieldError = Object.values(fieldErrors)[0]?.[0]
  return new ApiError(
    firstFieldError || problem?.detail || problem?.title || 'Máy chủ không xử lý được yêu cầu.',
    error.response.status,
    problem?.code ?? 'UNKNOWN',
    fieldErrors,
  )
}

export const apiClient = axios.create({
  baseURL: import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5000/api',
  timeout: 60_000,
})

apiClient.interceptors.response.use(undefined, async (error) => Promise.reject(await toApiError(error)))

export const get = async <T>(url: string, params?: object, signal?: AbortSignal) =>
  (await apiClient.get<T>(url, { params, signal })).data

export async function downloadFile(url: string, fileName: string, params?: object) {
  const { data } = await apiClient.get<Blob>(url, { params, responseType: 'blob' })
  const href = URL.createObjectURL(data)
  const anchor = document.createElement('a')
  anchor.href = href
  anchor.download = fileName
  anchor.click()
  setTimeout(() => URL.revokeObjectURL(href), 1000)
}
