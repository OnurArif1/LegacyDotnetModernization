import type { Order, OrderListItem, PagedResult, Product, ProductListItem, User } from './types'

interface ProblemDetails {
  title?: string
  detail?: string
  errors?: Record<string, string[]>
}

export class ApiError extends Error {
  constructor(
    readonly status: number,
    message: string,
    /** Validation messages by camelCase field name. */
    readonly fieldErrors: Record<string, string> = {},
  ) {
    super(message)
  }
}

let csrfToken: string | null = null
let onSessionExpired = () => {}

export function setSessionExpiredHandler(handler: () => void) {
  onSessionExpired = handler
}

async function send(method: string, path: string, body?: unknown, signal?: AbortSignal): Promise<Response> {
  const headers: Record<string, string> = { Accept: 'application/json' }
  if (method !== 'GET') {
    csrfToken ??= (await get<{ token: string }>('/auth/csrf')).token
    headers['X-CSRF-TOKEN'] = csrfToken
  }
  if (body !== undefined) {
    headers['Content-Type'] = 'application/json'
  }

  try {
    return await fetch(`/api${path}`, {
      method,
      headers,
      signal,
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch (error) {
    if (signal?.aborted) throw error
    throw new ApiError(0, 'The server cannot be reached. Check your connection and try again.')
  }
}

async function readProblem(response: Response): Promise<ProblemDetails> {
  try {
    return await response.json()
  } catch {
    return {}
  }
}

function toApiError(status: number, problem: ProblemDetails): ApiError {
  const fieldErrors: Record<string, string> = {}
  for (const [field, messages] of Object.entries(problem.errors ?? {})) {
    fieldErrors[field.charAt(0).toLowerCase() + field.slice(1)] = messages.join(' ')
  }
  const fallback =
    status >= 500 ? 'Something went wrong on the server. Please try again.' : (problem.title ?? 'The request failed.')
  return new ApiError(status, problem.detail ?? fallback, fieldErrors)
}

async function request<T>(method: string, path: string, body?: unknown, signal?: AbortSignal): Promise<T> {
  let response = await send(method, path, body, signal)
  let problem = response.ok ? {} : await readProblem(response)

  // The token belongs to one user, so it goes stale when someone signs in or out in another tab.
  if (response.status === 400 && problem.title === 'Invalid CSRF token') {
    csrfToken = null
    response = await send(method, path, body, signal)
    problem = response.ok ? {} : await readProblem(response)
  }

  if (!response.ok) {
    if (response.status === 401 && !path.startsWith('/auth/')) {
      onSessionExpired()
    }
    throw toApiError(response.status, problem)
  }
  return response.status === 204 ? (undefined as T) : await response.json()
}

function get<T>(path: string, signal?: AbortSignal) {
  return request<T>('GET', path, undefined, signal)
}

export interface ProductInput {
  sku: string
  name: string
  category: string
  unitPrice: number | ''
  stockQuantity: number | ''
}

export const api = {
  getCurrentUser: () => get<User>('/auth/me'),
  async login(userName: string, password: string) {
    const user = await request<User>('POST', '/auth/login', { userName, password })
    csrfToken = null
    return user
  },
  async logout() {
    await request<void>('POST', '/auth/logout')
    csrfToken = null
  },

  getProducts: (search: string, page: number, signal?: AbortSignal, pageSize = 20) =>
    get<PagedResult<ProductListItem>>(`/products?${new URLSearchParams({ search, page: `${page}`, pageSize: `${pageSize}` })}`, signal),
  getProduct: (id: number, signal?: AbortSignal) => get<Product>(`/products/${id}`, signal),
  createProduct: (input: ProductInput) => request<Product>('POST', '/products', input),
  updateProduct: (id: number, input: ProductInput, rowVersion: string) =>
    request<Product>('PUT', `/products/${id}`, { ...input, rowVersion }),

  getOrders: (page: number, signal?: AbortSignal) => get<PagedResult<OrderListItem>>(`/orders?page=${page}`, signal),
  getOrder: (id: number, signal?: AbortSignal) => get<Order>(`/orders/${id}`, signal),
  createOrder: (customerName: string, lines: { productId: number; quantity: number | '' }[]) =>
    request<Order>('POST', '/orders', { customerName, lines }),
  cancelOrder: (id: number) => request<Order>('POST', `/orders/${id}/cancel`),
}
